"""PostgreSQL-backed analysis entry point. The workflow owns retries and approval."""

import asyncio
import os
import re
import time
from contextlib import asynccontextmanager

import psycopg
from psycopg_pool import PoolTimeout

from app.agent import budget
from app.agent.checkpoints import PostgresStore
from app.agent.fingerprint import input_fingerprint
from app.agent.graph import STATE_LIMIT, build_graph, hold, initial_state, response, size
from app.agent.loop import AnalyzeRequest, AnalyzeResponse
from app.errors import AnalysisError
from app.providers.llm.base import LLMProvider, LLMError
from app.agent.budget import BudgetExhausted
from app.providers.llm.factory import get_llm
from app.providers.llm.mock import MockLLMProvider

GRAPH_VERSION = "v1"
REQUEST_TIMEOUT_S = 120.0
# Keep a bounded window for writing a retry decision, then cancelling an unresponsive DB operation.
SETTLEMENT_S = 0.5
CANCELLATION_S = 0.5
_cleaning_up: set[asyncio.Task] = set()
store: PostgresStore | None = None


@asynccontextmanager
async def lifespan(_app):
    global store
    if os.getenv("AGENT_RUNTIME", "legacy") not in ("legacy", "langgraph", "deepagents"):
        raise ValueError("invalid AGENT_RUNTIME")
    dsn = os.getenv("AGENT_CHECKPOINT_DSN")
    if os.getenv("AGENT_RUNTIME") not in ("langgraph", "deepagents") or not dsn:
        yield
        return
    current = PostgresStore(dsn)
    await current.pool.open()
    store = current
    try:
        yield
    finally:
        store = None
        await current.pool.close()


async def _watch_lock(owner):
    while True:
        await asyncio.sleep(0.2)
        try:
            async with asyncio.timeout(2):
                await owner.lock.execute("SELECT 1")
        except (psycopg.Error, TimeoutError):
            raise AnalysisError("ANALYSIS_LOCK_LOST") from None


async def _execute(req, llm, owner, request_deadline):
    state = initial_state()
    cfg = {"configurable": {"thread_id": owner.thread_id}, "recursion_limit": 48}
    deep = os.getenv("AGENT_RUNTIME") == "deepagents"
    version = "deepagents-v1" if deep else GRAPH_VERSION
    if deep:
        cfg["recursion_limit"] = 120
    if deep:
        from app.agent.deep_graph import build_deep_graph
    builder = build_deep_graph if deep else build_graph
    graph = builder(
        req, llm, owner, min(request_deadline, owner.started + owner.reserved_ms / 1000), owner.saver
    )
    if owner.cached is not None and not owner.expired:
        await owner.snapshot()
        return AnalyzeResponse.model_validate(owner.cached)
    snapshot = await graph.aget_state(cfg)
    if snapshot.values:
        state = snapshot.values
    deadline = min(request_deadline, owner.started + owner.reserved_ms / 1000)
    elapsed = None
    if owner.expired:
        state = {**state, **hold("ANALYSIS_EXPIRED")}
    elif not owner.reserved_ms:
        state = {**state, **hold("TIME_BUDGET_EXHAUSTED")}
    elif size(req.model_dump(mode="json")) > STATE_LIMIT:
        state = {**state, **hold("CONTEXT_BUDGET_EXCEEDED")}
    elif not snapshot.values or snapshot.next:
        try:
            async with asyncio.timeout_at(deadline):
                state = await graph.ainvoke(None if snapshot.values else state, cfg, durability="sync")
        except (TimeoutError, AnalysisError, BudgetExhausted, LLMError, ValueError) as error:
            if isinstance(error, ValueError):
                if str(error) != "EVIDENCE_CONFLICT":
                    raise
                error = AnalysisError("EVIDENCE_CONFLICT")
            if isinstance(error, BudgetExhausted):
                error = AnalysisError(str(error))
            elif isinstance(error, LLMError):
                error = AnalysisError("ANALYSIS_SLICE_EXHAUSTED" if error.code == "LLM_TIMEOUT" else "ANALYSIS_UPSTREAM")
            terminal = isinstance(error, AnalysisError) and (
                error.code in ("CONTEXT_BUDGET_EXCEEDED", "UNSAFE_SOURCE_DATA", "INVALID_MODEL_OUTPUT", "UNKNOWN_TOOL", "EVIDENCE_CONFLICT")
                or error.code.endswith("_BUDGET_EXHAUSTED")
            )
            if terminal:
                snapshot = await graph.aget_state(cfg)
                state = {**(snapshot.values or state), **hold(error.code)}
            else:
                if isinstance(error, AnalysisError) and error.code not in ("ANALYSIS_SLICE_EXHAUSTED", "ANALYSIS_UPSTREAM"):
                    raise error
                timed_out = isinstance(error, TimeoutError) or error.code == "ANALYSIS_SLICE_EXHAUSTED"
                expired_slice = timed_out and time.monotonic() >= deadline
                elapsed = owner.reserved_ms if expired_slice else owner.elapsed()
                row = await owner.snapshot()
                exhausted = next((k for k in ("models", "providers") if row[k] >= budget.LIMITS[k]), None)
                if row["consumed_ms"] - owner.reserved_ms + elapsed < budget.TOTAL_MS and not exhausted:
                    await owner.finish(None, elapsed)
                    raise AnalysisError("ANALYSIS_SLICE_EXHAUSTED" if timed_out else "ANALYSIS_UPSTREAM") from None
                reason = exhausted.upper() + "_BUDGET_EXHAUSTED" if exhausted else "TIME_BUDGET_EXHAUSTED"
                snapshot = await graph.aget_state(cfg)
                state = {**(snapshot.values or state), **hold(reason)}

    row = await owner.snapshot()
    result = response(req, state, llm.info, owner.resumed, version, row["events"], row["version_restarted"])
    await owner.finish(result.model_dump(mode="json"), owner.elapsed() if elapsed is None else elapsed)
    return result


async def _owned_analysis(current_store, req, llm, request_deadline):
    try:
        async with current_store.owner(req.analysis_id, req.input_fingerprint, "deepagents-v1" if os.getenv("AGENT_RUNTIME") == "deepagents" else GRAPH_VERSION) as owner:
            monitor = asyncio.create_task(_watch_lock(owner))
            execution = asyncio.create_task(_execute(req, llm, owner, request_deadline))
            try:
                done, _ = await asyncio.wait([monitor, execution], return_when=asyncio.FIRST_COMPLETED)
                if monitor in done:
                    await monitor
                return await execution
            except asyncio.CancelledError:
                # Fence any late graph write even if a driver takes longer than the HTTP deadline to cancel.
                await owner.lock.close()
                raise
            finally:
                for task in (monitor, execution):
                    task.cancel()
                await asyncio.gather(monitor, execution, return_exceptions=True)
    except (psycopg.Error, PoolTimeout):
        raise AnalysisError("ANALYSIS_STORAGE") from None


def _discard_cancelled(task):
    _cleaning_up.discard(task)
    if not task.cancelled():
        task.exception()


async def run_analysis(req: AnalyzeRequest, llm: LLMProvider | None = None) -> AnalyzeResponse:
    request_deadline = time.monotonic() + REQUEST_TIMEOUT_S
    llm = llm or get_llm()
    if isinstance(llm, MockLLMProvider):
        from app.agent.loop import analyze

        return await analyze(req, llm)
    if not (
        req.analysis_id
        and re.fullmatch(r"[A-Za-z0-9_-]{1,128}", req.analysis_id)
        and req.input_fingerprint
        and req.graph_version
    ):
        raise AnalysisError("ANALYSIS_ID_REQUIRED", 409)
    if input_fingerprint(req) != req.input_fingerprint:
        raise AnalysisError("ANALYSIS_INPUT_MISMATCH", 409)
    if store is None:
        raise AnalysisError("ANALYSIS_STORAGE")
    cleanup = min(CANCELLATION_S, REQUEST_TIMEOUT_S / 10)
    settlement = min(SETTLEMENT_S, REQUEST_TIMEOUT_S / 10)
    work_deadline = request_deadline - cleanup
    execution = asyncio.create_task(_owned_analysis(store, req, llm, work_deadline - settlement))
    try:
        # Includes advisory lock acquisition, state recovery, ledger settlement and result commit.
        async with asyncio.timeout_at(work_deadline):
            return await asyncio.shield(execution)
    except TimeoutError:
        raise AnalysisError("ANALYSIS_SLICE_EXHAUSTED") from None
    finally:
        if not execution.done():
            execution.cancel()
            # A DB driver can wait on cancellation I/O. The request stops waiting at its absolute deadline.
            _cleaning_up.add(execution)
            execution.add_done_callback(_discard_cancelled)
            remaining = min(cleanup, request_deadline - time.monotonic())
            if remaining > 0:
                await asyncio.wait([execution], timeout=remaining)
