"""A session pooler may discard libpq startup options; use a disposable database."""

import os
from uuid import uuid4

import psycopg
import pytest
from psycopg import sql
from psycopg.conninfo import make_conninfo


async def test_admin_and_runtime_use_agent_schema_when_startup_options_are_ignored(monkeypatch):
    base = os.getenv("AGENT_TEST_DSN")
    if not base:
        if os.getenv("CI"):
            pytest.fail("AGENT_TEST_DSN required in CI")
        pytest.skip("set AGENT_TEST_DSN to a disposable PostgreSQL database")

    from app.agent.admin import initialize, prune
    from app.agent.checkpoints import OPTIONS, PostgresStore

    name = "lexwatch_schema_test_" + uuid4().hex
    async with await psycopg.AsyncConnection.connect(base, autocommit=True) as admin:
        await admin.execute(sql.SQL("CREATE DATABASE {}").format(sql.Identifier(name)))
        try:
            dsn = make_conninfo(base, dbname=name)
            # Reproduce the observed pooler behavior without depending on a hosted service.
            monkeypatch.setitem(OPTIONS, "options", "")
            await initialize(dsn)
            async with await psycopg.AsyncConnection.connect(dsn, autocommit=True) as check:
                cur = await check.execute("SELECT to_regclass('agent_runtime.analyses'),to_regclass('public.analyses')")
                assert await cur.fetchone() == ("agent_runtime.analyses", None)

            store = PostgresStore(dsn)
            # Pooler protocol IDs need not be PostgreSQL's pg_locks PID.
            monkeypatch.setattr(psycopg.ConnectionInfo, "backend_pid", property(lambda self: 0))
            await store.pool.open()
            try:
                async with store.owner("schema-active", "a" * 64, "v1") as owner:
                    cur = await owner.lock.execute("SELECT pg_backend_pid() AS pid")
                    assert owner.pid == (await cur.fetchone())["pid"]
                    assert owner.pid != owner.lock.info.backend_pid
                    await owner.reserve("models")
                    assert (await owner.snapshot())["models"] == 1
                    assert await owner.saver.aget_tuple({"configurable": {"thread_id": owner.thread_id}}) is None
                    await owner.finish({"ok": True}, 1)
                async with store.pool.connection() as connection:
                    cur = await connection.execute("SELECT current_schema()")
                    assert (await cur.fetchone())["current_schema"] == "agent_runtime"
            finally:
                await store.pool.close()

            async with await psycopg.AsyncConnection.connect(dsn, autocommit=True) as check:
                await check.execute("INSERT INTO agent_runtime.analyses (analysis_id,input_hash,graph_version,created_at) VALUES ('schema-expired','x','v1',now()-interval '8 days')")
            await prune(dsn)
            async with await psycopg.AsyncConnection.connect(dsn, autocommit=True) as check:
                cur = await check.execute("SELECT analysis_id FROM agent_runtime.analyses ORDER BY analysis_id")
                assert await cur.fetchall() == [("schema-active",)]
        finally:
            await admin.execute(sql.SQL("DROP DATABASE {} WITH (FORCE)").format(sql.Identifier(name)))
