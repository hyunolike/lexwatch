"""Integration tests only use the operator-provided disposable test database."""

import asyncio
import json
import os
import sys
from uuid import uuid4

import httpx
import psycopg
import pytest

from app.agent.fingerprint import input_fingerprint
from app.agent.loop import analyze
from app.providers.llm.base import LLMError
from test_agent import Scripted, final, law_api, req, tc


@pytest.fixture
async def store(monkeypatch):
    dsn = os.getenv("AGENT_TEST_DSN")
    if not dsn:
        if os.getenv("CI"):
            pytest.fail("AGENT_TEST_DSN required in CI")
        pytest.skip("set AGENT_TEST_DSN to a disposable PostgreSQL database")
    from app.agent.admin import initialize
    from app.agent import runtime

    monkeypatch.setenv("AGENT_CHECKPOINT_DSN", dsn)
    monkeypatch.setenv("AGENT_RUNTIME", "langgraph")
    await initialize(dsn)
    async with runtime.lifespan(None):
        yield runtime.store


def identified(evidence=()):
    r = req(evidence)
    return r.model_copy(
        update=dict(analysis_id=str(uuid4()), input_fingerprint=input_fingerprint(r), graph_version="v1")
    )


async def test_same_id_busy_input_change_and_stale_owner_fence(store):
    from app.errors import AnalysisError
    from langgraph.checkpoint.base import empty_checkpoint

    r = identified()
    async with store.owner(r.analysis_id, r.input_fingerprint, "v1") as old:
        await old.reserve("models")
        with pytest.raises(AnalysisError, match="ANALYSIS_BUSY"):
            async with store.owner(r.analysis_id, r.input_fingerprint, "v1"):
                pytest.fail("overlapping owner")
        async with await psycopg.AsyncConnection.connect(os.environ["AGENT_TEST_DSN"], autocommit=True) as killer:
            await killer.execute("SELECT pg_terminate_backend(%s)", (old.pid,))
        async with store.owner(r.analysis_id, r.input_fingerprint, "v1") as new:
            assert new.generation > old.generation
            c = empty_checkpoint()
            cfg = {"configurable": {"thread_id": old.thread_id, "checkpoint_ns": "", "checkpoint_id": c["id"]}}
            for op in [
                lambda: old.reserve("models"),
                lambda: old.saver.aput(cfg, c, {}, {}),
                lambda: old.saver.aput_writes(cfg, [("x", "stale")], "old"),
                lambda: old.finish({"late": True}, 0),
            ]:
                with pytest.raises(AnalysisError, match="ANALYSIS_LOCK_LOST"):
                    await op()
            assert (await new.snapshot())["models"] == 1
            assert await new.saver.aget_tuple(cfg) is None
    with pytest.raises(AnalysisError, match="ANALYSIS_INPUT_MISMATCH"):
        async with store.owner(r.analysis_id, "a" * 64, "v1"):
            pass


async def test_rollout_starts_new_namespace_preserves_all_budget_counters(store):
    from app.agent.budget import BudgetExhausted

    r = identified()
    async with store.owner(r.analysis_id, r.input_fingerprint, "v1") as first:
        await first.reserve("repairs")
        for _ in range(6):
            await first.reserve("models")
        old_thread = first.thread_id
    async with store.owner(r.analysis_id, r.input_fingerprint, "v2") as second:
        assert old_thread != second.thread_id
        assert await second.saver.aget_tuple({"configurable": {"thread_id": second.thread_id}}) is None
        for k in ("repairs", "models"):
            with pytest.raises(BudgetExhausted):
                await second.reserve(k)
        assert (await second.snapshot())["consumed_ms"] == 240000


async def test_resume_completed_tool_and_decision_and_replay_result(store, monkeypatch):
    from app.agent import loop
    from app.errors import AnalysisError

    r = identified()
    monkeypatch.setattr(loop, "get_law_api", law_api)
    first = Scripted(
        tc("get_article", law_id="001872", article_no="50"), LLMError("private-error", code="LLM_UPSTREAM")
    )
    with pytest.raises(AnalysisError, match="ANALYSIS_UPSTREAM"):
        await analyze(r, first)
    reply = Scripted({"memo": [], "open_questions": ["보류"]})
    result = await analyze(r, reply)
    assert result.analysis.resumed and len(result.tool_calls) == 1 and len(result.new_evidence) == 1
    assert reply.calls == 1
    assert await analyze(r, Scripted()) == result
    async with store.owner(r.analysis_id, r.input_fingerprint, result.analysis.graph_version) as audit:
        row = await audit.snapshot()
        assert (row["tools"], row["http"], row["models"]) == (1, 1, 3)


async def test_physical_retries_and_failover_match_durable_usage(store):
    from app.providers.llm.failover import FailoverLLM, reset_cooldowns
    from app.providers.llm.nim import NvidiaNimProvider, GroqProvider

    reset_cooldowns()
    sends = []

    async def handle(request):
        sends.append(request.url.host)
        body = json.loads(request.content)
        assert not (body.get("tools") and body.get("response_format"))
        if request.url.host == "first.test":
            return httpx.Response(429, text="sensitive failure body")
        return httpx.Response(
            200,
            json={
                "choices": [{"message": {"content": json.dumps({"memo": [], "open_questions": ["보류"]})}}],
                "usage": {"total_tokens": 12},
            },
        )

    opts = dict(transport=httpx.MockTransport(handle), sleep=lambda _: asyncio.sleep(0))
    first = NvidiaNimProvider("fake-key", "https://first.test", "test", max_retries=1, **opts)
    backup = GroqProvider("fake-key", max_retries=0, **opts)
    r = identified()
    result = await analyze(r, FailoverLLM([first, backup]))
    assert sends == ["first.test", "first.test", "api.groq.com"]
    assert [u.total_tokens for u in result.analysis.usage] == [None, None, 12]
    assert [u.outcome for u in result.analysis.usage] == ["http_429", "http_429", "http_200"]
    async with store.owner(r.analysis_id, r.input_fingerprint, result.analysis.graph_version) as audit:
        row = await audit.snapshot()
        assert row["providers"] == 3 and row["models"] == 1
        assert "sensitive failure body" not in str(row) and "fake-key" not in str(row)


async def test_storage_unavailable_never_falls_back(monkeypatch):
    from app.agent import runtime
    from app.errors import AnalysisError

    monkeypatch.setenv("AGENT_RUNTIME", "langgraph")
    monkeypatch.setattr(runtime, "store", None)
    with pytest.raises(AnalysisError, match="ANALYSIS_STORAGE"):
        await analyze(identified(), Scripted())


async def test_child_process_killed_after_tool_new_process_does_not_repeat_it(store):
    child = """
import asyncio, json, os, sys
sys.path.insert(0, "tests")
from test_agent import Scripted, law_api, tc
from app.agent.loop import AnalyzeRequest, analyze
from app.agent import runtime, loop

class ChildModel(Scripted):
    async def chat(self, messages, **kwargs):
        if sys.argv[1] == "resume":
            return await super().chat(messages, **kwargs)
        if self.calls == 1:
            print("tool checkpoint saved", flush=True)
            await asyncio.Event().wait()
        return await super().chat(messages, **kwargs)

async def main():
    req=AnalyzeRequest.model_validate_json(sys.argv[2])
    def api():
        impl=law_api()
        if sys.argv[1] == "resume":
            async def forbidden(*args):
                raise AssertionError("completed tool was executed again")
            impl.law_articles=forbidden
        return impl
    loop.get_law_api=api
    llm=ChildModel(tc("get_article",law_id="001872",article_no="50")) if sys.argv[1]=="first" else ChildModel({"memo":[],"open_questions":["보류"]})
    async with runtime.lifespan(None):
        result=await analyze(req,llm)
    print(result.model_dump_json(),flush=True)
asyncio.run(main())
"""
    r = identified()

    async def spawn(mode):
        from pathlib import Path

        return await asyncio.create_subprocess_exec(
            sys.executable,
            "-c",
            child,
            mode,
            r.model_dump_json(),
            cwd=Path(__file__).resolve().parents[1],
            stdout=asyncio.subprocess.PIPE,
            stderr=asyncio.subprocess.PIPE,
        )

    first = await spawn("first")
    try:
        marker = await asyncio.wait_for(first.stdout.readline(), 20)
        assert marker.strip() == b"tool checkpoint saved", (await first.stderr.read()).decode()
    finally:
        if first.returncode is None:
            first.kill()
        await first.wait()
    second = await spawn("resume")
    raw, err = await asyncio.wait_for(second.communicate(), 20)
    assert second.returncode == 0, err.decode()
    result = json.loads(raw)
    assert result["analysis"]["resumed"] and len(result["tool_calls"]) == 1 and len(result["new_evidence"]) == 1
    async with store.owner(r.analysis_id, r.input_fingerprint, "v1") as audit:
        row = await audit.snapshot()
        assert (row["tools"], row["http"], row["models"]) == (1, 1, 3)
        assert row["consumed_ms"] >= 120000


async def test_slice_then_terminal_time_hold_without_real_wait(store, monkeypatch):
    from app.agent import budget
    from app.errors import AnalysisError

    monkeypatch.setattr(budget, "SLICE_MS", 250)
    monkeypatch.setattr(budget, "TOTAL_MS", 500)

    class WaitingModel(Scripted):
        async def chat(self, *args, **kwargs):
            await asyncio.sleep(60)

    r = identified()
    with pytest.raises(AnalysisError, match="ANALYSIS_SLICE_EXHAUSTED"):
        await analyze(r, WaitingModel())
    result = await analyze(r, WaitingModel())
    assert not result.memo and result.analysis.termination_reason == "TIME_BUDGET_EXHAUSTED"
    assert await analyze(r, Scripted()) == result


async def test_terminated_lock_session_cancels_active_model(store):
    from app.errors import AnalysisError

    started, cancelled = asyncio.Event(), asyncio.Event()

    class WaitingModel(Scripted):
        async def chat(self, *args, **kwargs):
            started.set()
            try:
                await asyncio.sleep(60)
            finally:
                cancelled.set()

    r = identified()
    run = asyncio.create_task(analyze(r, WaitingModel()))
    try:
        await asyncio.wait_for(started.wait(), 4)
        async with await psycopg.AsyncConnection.connect(os.environ["AGENT_TEST_DSN"], autocommit=True) as killer:
            cur = await killer.execute(
                """
                SELECT pg_terminate_backend(pid) FROM pg_locks WHERE locktype='advisory'
                AND classid=(hashtextextended(%s,0) >> 32)::int::oid
                AND objid=hashtextextended(%s,0)::bit(32)::int::oid AND objsubid=1
                """,
                (r.analysis_id, r.analysis_id),
            )
            assert await cur.fetchone() == (True,)
        with pytest.raises(AnalysisError, match="ANALYSIS_LOCK_LOST"):
            await asyncio.wait_for(run, 3)
        assert cancelled.is_set()
    finally:
        run.cancel()
        await asyncio.gather(run, return_exceptions=True)


async def test_server_rollout_ignores_previous_checkpoint_and_keeps_repair(store, monkeypatch):
    from app.agent import runtime
    from app.errors import AnalysisError
    from test_agent_graph import article

    source = article()
    r = identified([source])
    with pytest.raises(AnalysisError, match="ANALYSIS_UPSTREAM"):
        await analyze(r, Scripted(final(["wrong"]), LLMError("before repair result", code="LLM_UPSTREAM")))
    monkeypatch.setattr(runtime, "GRAPH_VERSION", "v2")
    r2 = await analyze(r, Scripted(final(["wrong-again"])))
    assert r2.analysis.version_restarted
    assert r2.analysis.graph_version == "v2" and r2.analysis.termination_reason == "REPAIRS_BUDGET_EXHAUSTED"
    async with store.owner(r.analysis_id, r.input_fingerprint, "v2") as audit:
        row = await audit.snapshot()
        assert (row["models"], row["repairs"]) == (3, 1)


async def test_failed_source_query_still_costs_http_slot(store, monkeypatch):
    from app.agent import loop

    monkeypatch.setattr(loop, "get_law_api", lambda: law_api({"law"}))
    r = identified()
    result = await analyze(
        r, Scripted(tc("get_article", law_id="001872", article_no="50"), {"memo": [], "open_questions": ["실패"]})
    )
    assert result.tool_calls[0].result_summary.startswith("오류") and not result.new_evidence
    async with store.owner(r.analysis_id, r.input_fingerprint, "v1") as audit:
        row = await audit.snapshot()
        assert (row["tools"], row["http"]) == (1, 1)


async def test_pending_checkpoint_blobs_are_written_under_the_ledger_row_lock(store, monkeypatch):
    import threading
    from langgraph.checkpoint.base import empty_checkpoint

    r = identified()
    async with store.owner(r.analysis_id, r.input_fingerprint, "v1") as owner:
        encoding = threading.Event()
        release = threading.Event()
        dump = owner.saver._dump_blobs

        def pause_before_insert(*args):
            encoding.set()
            assert release.wait(5)
            return dump(*args)

        monkeypatch.setattr(owner.saver, "_dump_blobs", pause_before_insert)
        checkpoint = empty_checkpoint()
        checkpoint["channel_values"] = {"acquired": [{"id": "public-source"}]}
        checkpoint["channel_versions"] = {"acquired": "1"}
        cfg = {"configurable": {"thread_id": owner.thread_id, "checkpoint_ns": ""}}
        save = asyncio.create_task(owner.saver.aput(cfg, checkpoint, {}, {"acquired": "1"}))
        try:
            assert await asyncio.to_thread(encoding.wait, 3)
            async with await psycopg.AsyncConnection.connect(os.environ["AGENT_TEST_DSN"]) as external:
                with pytest.raises(psycopg.errors.LockNotAvailable):
                    await external.execute(
                        "SELECT 1 FROM agent_runtime.analyses WHERE analysis_id=%s FOR UPDATE NOWAIT",
                        (r.analysis_id,),
                    )
        finally:
            release.set()
            updated = await save
        restored = await owner.saver.aget_tuple(updated)
        assert restored.checkpoint["channel_values"]["acquired"] == [{"id": "public-source"}]


async def test_configured_unreachable_db_returns_safe_503(monkeypatch):
    from app.agent import runtime
    from app.errors import AnalysisError

    monkeypatch.setenv("AGENT_RUNTIME", "langgraph")
    monkeypatch.setenv("AGENT_CHECKPOINT_DSN", "postgresql://127.0.0.1:1/lexwatch_agent_test?connect_timeout=1")
    async with runtime.lifespan(None):
        with pytest.raises(AnalysisError) as error:
            await analyze(identified(), Scripted())
    assert error.value.status == 503 and str(error.value) == "ANALYSIS_STORAGE"


async def test_expiration_prune_preserves_other_analyses(store):
    from app.agent.admin import prune

    r, other = identified(), identified()
    candidate = {"memo": [], "open_questions": ["근거 부족"]}
    for item in (r, other):
        await analyze(item, Scripted(candidate))
    dsn = os.environ["AGENT_TEST_DSN"]
    async with await psycopg.AsyncConnection.connect(dsn, autocommit=True) as db:
        await db.execute(
            "UPDATE agent_runtime.analyses SET created_at=now()-interval '2 days' WHERE analysis_id=%s",
            (r.analysis_id,),
        )
        expired = await analyze(r, Scripted())
        assert expired.analysis.termination_reason == "ANALYSIS_EXPIRED"
        await prune(dsn)
        assert await (
            await db.execute("SELECT 1 FROM agent_runtime.analyses WHERE analysis_id=%s", (r.analysis_id,))
        ).fetchone()
        await db.execute(
            "UPDATE agent_runtime.analyses SET created_at=now()-interval '8 days' WHERE analysis_id=%s",
            (r.analysis_id,),
        )
        await prune(dsn)
        for table in ("analyses", "checkpoints", "checkpoint_blobs", "checkpoint_writes"):
            condition = "analysis_id=%s" if table == "analyses" else "split_part(thread_id,':',2)=%s"
            query = psycopg.sql.SQL("SELECT count(*) FROM agent_runtime.{} WHERE " + condition).format(
                psycopg.sql.Identifier(table)
            )
            assert await (await db.execute(query, (r.analysis_id,))).fetchone() == (0,)
            assert (await (await db.execute(query, (other.analysis_id,))).fetchone())[0] > 0


async def test_exhausted_source_and_provider_slots_cannot_be_reissued_after_resume(store):
    from app.agent.budget import BudgetExhausted
    from app.agent.models import UsageEvent

    r = identified()
    caps = {"tools": 8, "http": 12, "providers": 12}
    async with store.owner(r.analysis_id, r.input_fingerprint, "v1") as first:
        for kind, cap in caps.items():
            event = (
                UsageEvent(provider="groq", node="decide", outcome="unknown", resumed=False)
                if kind == "providers"
                else None
            )
            for _ in range(cap):
                await first.reserve(kind, event)
    async with store.owner(r.analysis_id, r.input_fingerprint, "v2") as resumed:
        for kind, cap in caps.items():
            with pytest.raises(BudgetExhausted):
                await resumed.reserve(kind)
            assert (await resumed.snapshot())[kind] == cap


async def test_lock_loss_mid_checkpoint_rolls_back_before_next_generation(store, monkeypatch):
    import threading
    from app.errors import AnalysisError
    from langgraph.checkpoint.base import empty_checkpoint

    r = identified()
    async with store.owner(r.analysis_id, r.input_fingerprint, "v1") as owner:
        writing, release = threading.Event(), threading.Event()
        dump = owner.saver._dump_blobs

        def suspend(*args):
            writing.set()
            assert release.wait(5)
            return dump(*args)

        monkeypatch.setattr(owner.saver, "_dump_blobs", suspend)
        c = empty_checkpoint()
        c["channel_values"] = {"acquired": [{"id": "stale-source"}]}
        c["channel_versions"] = {"acquired": "1"}
        cfg = {"configurable": {"thread_id": owner.thread_id, "checkpoint_ns": ""}}
        old_write = asyncio.create_task(owner.saver.aput(cfg, c, {}, c["channel_versions"]))
        try:
            assert await asyncio.to_thread(writing.wait, 3)
            async with await psycopg.AsyncConnection.connect(
                os.environ["AGENT_TEST_DSN"], autocommit=True
            ) as killer:
                await killer.execute("SELECT pg_terminate_backend(%s)", (owner.pid,))
        finally:
            release.set()
        with pytest.raises(AnalysisError, match="ANALYSIS_LOCK_LOST"):
            await old_write
    async with store.owner(r.analysis_id, r.input_fingerprint, "v1") as new:
        assert await new.saver.aget_tuple(cfg) is None


async def test_request_deadline_also_bounds_blocked_ownership(store, monkeypatch):
    from app.agent import runtime
    from app.errors import AnalysisError

    monkeypatch.setattr(runtime, "REQUEST_TIMEOUT_S", 0.2, raising=False)
    r = identified()
    async with store.owner(r.analysis_id, r.input_fingerprint, "v1") as first:
        await first.finish(None, 0)
    async with await psycopg.AsyncConnection.connect(os.environ["AGENT_TEST_DSN"]) as blocker:
        await blocker.execute(
            "SELECT 1 FROM agent_runtime.analyses WHERE analysis_id=%s FOR UPDATE", (r.analysis_id,)
        )
        with pytest.raises(AnalysisError, match="ANALYSIS_SLICE_EXHAUSTED"):
            await asyncio.wait_for(analyze(r, Scripted()), 1.2)


async def test_early_provider_timeout_refunds_unspent_time(store):
    from app.errors import AnalysisError

    r = identified()
    with pytest.raises(AnalysisError, match="ANALYSIS_SLICE_EXHAUSTED"):
        await analyze(r, Scripted(LLMError("retry will not fit", code="LLM_TIMEOUT")))
    async with await psycopg.AsyncConnection.connect(os.environ["AGENT_TEST_DSN"]) as db:
        row = await (
            await db.execute(
                "SELECT consumed_ms,models FROM agent_runtime.analyses WHERE analysis_id=%s", (r.analysis_id,)
            )
        ).fetchone()
        assert row[0] < 10000 and row[1] == 1


async def test_initial_claim_loses_its_transaction_when_lock_session_dies(store):
    from app.errors import AnalysisError
    from psycopg import sql

    r = identified()
    dsn = os.environ["AGENT_TEST_DSN"]
    suffix = uuid4().hex
    fn = sql.Identifier("agent_runtime", "test_claim_" + suffix)
    trigger = sql.Identifier("test_claim_" + suffix)
    barrier = 3391
    async with await psycopg.AsyncConnection.connect(dsn, autocommit=True) as db:
        await db.execute(
            sql.SQL(
                "CREATE FUNCTION {}() RETURNS trigger LANGUAGE plpgsql AS $$BEGIN PERFORM pg_advisory_xact_lock(3391); RETURN NEW; END$$"
            ).format(fn)
        )
        try:
            await db.execute(
                sql.SQL(
                    "CREATE TRIGGER {} BEFORE UPDATE ON agent_runtime.analyses FOR EACH ROW WHEN (NEW.analysis_id={}) EXECUTE FUNCTION {}()"
                ).format(trigger, sql.Literal(r.analysis_id), fn)
            )
            await db.execute("SELECT pg_advisory_lock(%s)", (barrier,))
            pending = asyncio.create_task(analyze(r, Scripted({"memo": [], "open_questions": ["보류"]})))
            try:
                async with asyncio.timeout(4):
                    while not await (
                        await db.execute(
                            "SELECT 1 FROM pg_locks WHERE locktype='advisory' AND objid=%s AND NOT granted",
                            (barrier,),
                        )
                    ).fetchone():
                        await asyncio.sleep(0.01)
                killed = await (
                    await db.execute(
                        """SELECT pg_terminate_backend(pid,2000) FROM pg_locks WHERE locktype='advisory' AND granted
                    AND classid=((hashtextextended(%s,0)>>32)&4294967295)::oid AND objid=(hashtextextended(%s,0)&4294967295)::oid""",
                        (r.analysis_id, r.analysis_id),
                    )
                ).fetchone()
                assert killed == (True,)
                await db.execute("SELECT pg_advisory_unlock(%s)", (barrier,))
                with pytest.raises(AnalysisError, match="ANALYSIS_LOCK_LOST"):
                    await asyncio.wait_for(pending, 3)
                row = await (
                    await db.execute(
                        "SELECT generation, consumed_ms FROM agent_runtime.analyses WHERE analysis_id=%s",
                        (r.analysis_id,),
                    )
                ).fetchone()
                assert row is None or row == (0, 0)
            finally:
                pending.cancel()
                await asyncio.gather(pending, return_exceptions=True)
        finally:
            await db.execute(sql.SQL("DROP FUNCTION {}() CASCADE").format(fn))


async def test_returning_to_previous_graph_version_runs_fresh_nodes(store, monkeypatch):
    from app.agent import runtime

    r = identified()
    for version, question in (("v1", "최초"), ("v2", "업데이트"), ("v1", "롤백")):
        monkeypatch.setattr(runtime, "GRAPH_VERSION", version)
        value = await analyze(r, Scripted({"memo": [], "open_questions": [question]}))
        assert value.open_questions == [question]
    async with store.owner(r.analysis_id, r.input_fingerprint, "v1") as current:
        assert (await current.snapshot())["models"] == 3


async def test_persisted_outputs_exclude_configured_plaintext_and_structured_credentials(store, monkeypatch):
    from app.errors import AnalysisError
    from langgraph.checkpoint.base import empty_checkpoint

    monkeypatch.setenv("NVIDIA_API_KEY", "synthetic-key-for-public-state")
    monkeypatch.setenv("LAW_OC", "synthetic-law-owner")
    r = identified()
    result = await analyze(
        r, Scripted({"memo": [], "open_questions": ["이유 synthetic-key-for-public-state 와 synthetic-law-owner"]})
    )
    async with store.owner(r.analysis_id, r.input_fingerprint, "v1") as owner:
        checkpoint = empty_checkpoint()
        unsafe = {"nested": {"X-Ai-Token": "synthetic-header-value"}}
        checkpoint["channel_values"] = {"acquired": [unsafe]}
        checkpoint["channel_versions"] = {"acquired": "1"}
        cfg = {
            "configurable": {"thread_id": owner.thread_id, "checkpoint_ns": "", "checkpoint_id": checkpoint["id"]}
        }
        for operation in (
            lambda: owner.saver.aput(cfg, checkpoint, {}, checkpoint["channel_versions"]),
            lambda: owner.saver.aput_writes(cfg, [("memo", unsafe)], "poison"),
            lambda: owner.finish({"open_questions": ["synthetic-law-owner"]}, 0),
        ):
            with pytest.raises(AnalysisError, match="UNSAFE_SOURCE_DATA"):
                await operation()
        assert result.analysis.termination_reason == "UNSAFE_SOURCE_DATA"
        async with await psycopg.AsyncConnection.connect(os.environ["AGENT_TEST_DSN"]) as db:
            persisted = [
                result.model_dump_json().encode(),
                json.dumps((await owner.snapshot())["result"]).encode(),
            ]
            for table, column in (
                ("checkpoints", "convert_to(checkpoint::text||metadata::text,'UTF8')"),
                ("checkpoint_writes", "blob"),
                ("checkpoint_blobs", "blob"),
            ):
                rows = await (
                    await db.execute(
                        f"SELECT {column} FROM agent_runtime.{table} WHERE thread_id=%s", (owner.thread_id,)
                    )
                ).fetchall()
                persisted.extend(row[0] for row in rows if row[0])
            for sentinel in (b"synthetic-law-owner", b"synthetic-key-for-public-state", b"synthetic-header-value"):
                assert not any(sentinel in item for item in persisted)


async def test_external_service_key_is_excluded_from_every_durable_output(store):
    from app.errors import AnalysisError
    from langgraph.checkpoint.base import empty_checkpoint

    sentinel = "synthetic-external-service-value"
    r = identified()
    question = f"확인할 주소 https://example.invalid/?service%4bey={sentinel}"
    result = await analyze(r, Scripted({"memo": [], "open_questions": [question]}))
    assert result.analysis.termination_reason == "UNSAFE_SOURCE_DATA"
    assert await analyze(r, Scripted()) == result
    async with store.owner(r.analysis_id, r.input_fingerprint, "v1") as owner:
        checkpoint = empty_checkpoint()
        cfg = {"configurable": {"thread_id": owner.thread_id, "checkpoint_ns": "", "checkpoint_id": checkpoint["id"]}}
        private = {"sErViCe_Key": sentinel}
        with pytest.raises(AnalysisError, match="UNSAFE_SOURCE_DATA"):
            await owner.saver.aput(cfg, checkpoint, {"label": private}, {})
        with pytest.raises(AnalysisError, match="UNSAFE_SOURCE_DATA"):
            await owner.saver.aput_writes(cfg, [("memo", {"service-key": sentinel})], "test-task")
        with pytest.raises(AnalysisError, match="UNSAFE_SOURCE_DATA"):
            await owner.finish({"open_questions": [question]}, 0)
        async with await psycopg.AsyncConnection.connect(os.environ["AGENT_TEST_DSN"]) as db:
            saved = [result.model_dump_json().encode(), json.dumps((await owner.snapshot())["result"]).encode()]
            for table, column in (("checkpoints", "convert_to(checkpoint::text||metadata::text,'UTF8')"),
                                  ("checkpoint_blobs", "blob"), ("checkpoint_writes", "blob")):
                rows = await (await db.execute(f"SELECT {column} FROM agent_runtime.{table} WHERE thread_id=%s",
                                              (owner.thread_id,))).fetchall()
                saved.extend(row[0] for row in rows if row[0])
            assert all(sentinel.encode() not in value for value in saved)


async def test_request_deadline_bounds_final_commit_and_reuses_completed_graph(store, monkeypatch):
    from app.agent import runtime
    from app.agent.budget import AnalysisBudget
    from app.errors import AnalysisError

    monkeypatch.setattr(runtime, "REQUEST_TIMEOUT_S", 0.6)
    original = AnalysisBudget.finish
    reached_commit = asyncio.Event()
    r = identified()
    async with await psycopg.AsyncConnection.connect(os.environ["AGENT_TEST_DSN"]) as blocker:

        async def blocked_finish(owner, result, elapsed):
            await blocker.execute(
                "SELECT 1 FROM agent_runtime.analyses WHERE analysis_id=%s FOR UPDATE", (r.analysis_id,)
            )
            reached_commit.set()
            await original(owner, result, elapsed)

        monkeypatch.setattr(AnalysisBudget, "finish", blocked_finish)
        with pytest.raises(AnalysisError, match="ANALYSIS_SLICE_EXHAUSTED"):
            await asyncio.wait_for(analyze(r, Scripted({"memo": [], "open_questions": ["완료된 분석"]})), 2)
        assert reached_commit.is_set()
        await blocker.rollback()
    monkeypatch.setattr(AnalysisBudget, "finish", original)
    result = await analyze(r, Scripted())
    assert result.analysis.resumed and result.open_questions == ["완료된 분석"]
    async with store.owner(r.analysis_id, r.input_fingerprint, "v1") as owner:
        row = await owner.snapshot()
        assert row["models"] == 1 and row["consumed_ms"] >= 120000


@pytest.mark.parametrize("path", ["runnable_metadata", "configurable_scalar", "checkpoint_key", "pending_key"])
async def test_saver_rejects_private_effective_metadata_and_non_string_keys_before_writing(
    store, monkeypatch, path
):
    from app.errors import AnalysisError
    from langgraph.checkpoint.base import empty_checkpoint

    sentinel = "synthetic-saver-sentinel"
    monkeypatch.setenv("GROQ_API_KEY", sentinel)
    r = identified()
    async with store.owner(r.analysis_id, r.input_fingerprint, "v1") as owner:
        checkpoint = empty_checkpoint()
        config = {
            "configurable": {"thread_id": owner.thread_id, "checkpoint_ns": "", "checkpoint_id": checkpoint["id"]}
        }
        nested = {"outer": [{b"opaque-key": "public value"}]}
        checkpoint["channel_values"] = {"memo": nested if path == "checkpoint_key" else ["public"]}
        checkpoint["channel_versions"] = {"memo": "1"}
        if path == "runnable_metadata":
            config["metadata"] = {"source": sentinel}
        if path == "configurable_scalar":
            config["configurable"]["authorization"] = "synthetic-header-value"
        with pytest.raises(AnalysisError, match="UNSAFE_SOURCE_DATA"):
            if path == "pending_key":
                await owner.saver.aput_writes(config, [("memo", nested)], "test-task")
            else:
                await owner.saver.aput(config, checkpoint, {}, checkpoint["channel_versions"])
        async with await psycopg.AsyncConnection.connect(os.environ["AGENT_TEST_DSN"]) as db:
            for query in (
                "SELECT checkpoint,metadata FROM agent_runtime.checkpoints WHERE thread_id=%s",
                "SELECT blob FROM agent_runtime.checkpoint_blobs WHERE thread_id=%s",
                "SELECT blob FROM agent_runtime.checkpoint_writes WHERE thread_id=%s",
            ):
                assert await (await db.execute(query, (owner.thread_id,))).fetchall() == []


async def test_saver_preserves_public_effective_metadata_and_its_precedence(store):
    from langgraph.checkpoint.base import empty_checkpoint

    r = identified()
    async with store.owner(r.analysis_id, r.input_fingerprint, "v1") as owner:
        c = empty_checkpoint()
        config = {
            "metadata": {"label": "runnable", "kind": "public"},
            "configurable": {
                "thread_id": owner.thread_id,
                "checkpoint_ns": "",
                "kind": "less specific",
                "extra": 3,
                "__private": "excluded from metadata",
            },
        }
        updated = await owner.saver.aput(config, c, {"label": "explicit"}, {})
        stored = await owner.saver.aget_tuple(updated)
        assert stored.metadata == {"label": "explicit", "kind": "public", "extra": 3}


async def test_selected_detail_failure_is_retained_in_saved_trace_and_cached_response(store, monkeypatch):
    from app.agent import loop
    from app.lawapi import LawApi

    def handler(request):
        if request.url.path.endswith("lawSearch.do"):
            return httpx.Response(200, json={"PrecSearch": {"prec": [
                {"판례일련번호": "71", "사건명": "판례"}, {"판례일련번호": "72", "사건명": "판례"}]}})
        if request.url.params["ID"] == "71":
            return httpx.Response(403, text="private-upstream-detail")
        return httpx.Response(200, json={"PrecService": {"판례내용": "근로시간을 확인한다."}})

    api = LawApi(httpx.AsyncClient(transport=httpx.MockTransport(handler)), oc="test")
    monkeypatch.setattr(loop, "get_law_api", lambda: api)
    r = identified()
    value = await analyze(r, Scripted(tc("search_precedent", query="근로시간"), {"memo": [], "open_questions": ["보류"]}))
    assert await analyze(r, Scripted()) == value
    async with store.owner(r.analysis_id, r.input_fingerprint, "v1") as owner:
        cached = (await owner.snapshot())["result"]
        snapshot = await owner.saver.aget_tuple({"configurable": {"thread_id": owner.thread_id}})
        for call in [snapshot.checkpoint["channel_values"]["calls"][0], cached["tool_calls"][0]]:
            assert set(call["evidence_ids"]) == {"prec:71", "prec:72"}
            assert "상세 조회 실패: prec:71" in call["result_summary"]
        assert [e["id"] for e in cached["new_evidence"]] == ["prec:72"]
        assert "private-upstream-detail" not in str(cached) + str(snapshot.checkpoint)
