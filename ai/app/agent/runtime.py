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
from app.providers.llm.base import LLMProvider
from app.providers.llm.factory import get_llm
from app.providers.llm.mock import MockLLMProvider

GRAPH_VERSION = "v1"
store: PostgresStore | None = None


@asynccontextmanager
async def lifespan(_app):
    global store
    if os.getenv("AGENT_RUNTIME", "legacy") not in ("legacy", "langgraph"):
        raise ValueError("invalid AGENT_RUNTIME")
    dsn = os.getenv("AGENT_CHECKPOINT_DSN")
    if os.getenv("AGENT_RUNTIME") != "langgraph" or not dsn:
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
    graph = build_graph(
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
        except (TimeoutError, AnalysisError) as error:
            if isinstance(error, AnalysisError) and error.code not in (
                "ANALYSIS_SLICE_EXHAUSTED",
                "ANALYSIS_UPSTREAM",
            ):
                raise
            timed_out = isinstance(error, TimeoutError) or error.code == "ANALYSIS_SLICE_EXHAUSTED"
            # A slice deadline consumes its reservation. Other retriable failures refund unused time.
            elapsed = owner.reserved_ms if timed_out else owner.elapsed()
            row = await owner.snapshot()
            exhausted = next((k for k in ("models", "providers") if row[k] >= budget.LIMITS[k]), None)
            if row["consumed_ms"] - owner.reserved_ms + elapsed < budget.TOTAL_MS and not exhausted:
                await owner.finish(None, elapsed)
                raise AnalysisError("ANALYSIS_SLICE_EXHAUSTED" if timed_out else "ANALYSIS_UPSTREAM") from None
            reason = exhausted.upper() + "_BUDGET_EXHAUSTED" if exhausted else "TIME_BUDGET_EXHAUSTED"
            snapshot = await graph.aget_state(cfg)
            state = {**(snapshot.values or state), **hold(reason)}
    row = await owner.snapshot()
    result = response(req, state, llm.info, owner.resumed, GRAPH_VERSION, row["events"], row["version_restarted"])
    await owner.finish(result.model_dump(mode="json"), owner.elapsed() if elapsed is None else elapsed)
    return result


async def run_analysis(req: AnalyzeRequest, llm: LLMProvider | None = None) -> AnalyzeResponse:
    request_deadline = time.monotonic() + 120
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
    try:
        async with store.owner(req.analysis_id, req.input_fingerprint, GRAPH_VERSION) as owner:
            monitor = asyncio.create_task(_watch_lock(owner))
            execution = asyncio.create_task(_execute(req, llm, owner, request_deadline))
            try:
                done, _ = await asyncio.wait([monitor, execution], return_when=asyncio.FIRST_COMPLETED)
                if monitor in done:
                    await monitor
                return await execution
            finally:
                for task in (monitor, execution):
                    task.cancel()
                await asyncio.gather(monitor, execution, return_exceptions=True)
    except (psycopg.Error, PoolTimeout):
        raise AnalysisError("ANALYSIS_STORAGE") from None
