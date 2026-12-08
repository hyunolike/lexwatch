"""Explicit administrative entry points: python -m app.agent.admin init|prune."""

import argparse
import asyncio
import os

import psycopg
from langgraph.checkpoint.postgres.aio import AsyncPostgresSaver
from psycopg import sql

from app.agent.checkpoints import OPTIONS, configure_session


async def initialize(dsn):
    async with await psycopg.AsyncConnection.connect(dsn, **OPTIONS) as conn:
        await conn.execute("CREATE SCHEMA IF NOT EXISTS agent_runtime")
        await configure_session(conn)
        await conn.execute("""CREATE TABLE IF NOT EXISTS analyses (
            analysis_id text PRIMARY KEY, input_hash text NOT NULL, graph_version text NOT NULL,
            created_at timestamptz NOT NULL DEFAULT now(), generation bigint NOT NULL DEFAULT 0,
            consumed_ms integer NOT NULL DEFAULT 0, tools integer NOT NULL DEFAULT 0,
            http integer NOT NULL DEFAULT 0, models integer NOT NULL DEFAULT 0,
            providers integer NOT NULL DEFAULT 0, repairs integer NOT NULL DEFAULT 0,
            events jsonb NOT NULL DEFAULT '[]', result jsonb)""")
        await conn.execute(
            "ALTER TABLE analyses ADD COLUMN IF NOT EXISTS version_restarted boolean NOT NULL DEFAULT false"
        )
        await AsyncPostgresSaver(conn).setup()


async def prune(dsn):
    async with await psycopg.AsyncConnection.connect(dsn, **OPTIONS) as conn, conn.transaction():
        await configure_session(conn)
        cur = await conn.execute("SELECT analysis_id FROM analyses WHERE created_at < now()-interval '7 days'")
        for row in await cur.fetchall():
            aid = row["analysis_id"]
            lock = await conn.execute(
                "SELECT pg_try_advisory_xact_lock(hashtextextended(%s,0)) AS acquired", (aid,)
            )
            if not (await lock.fetchone())["acquired"]:
                continue
            for table in ("checkpoint_writes", "checkpoint_blobs", "checkpoints"):
                await conn.execute(
                    sql.SQL("DELETE FROM {} WHERE split_part(thread_id,':',2)=%s").format(sql.Identifier(table)),
                    (aid,),
                )
            await conn.execute("DELETE FROM analyses WHERE analysis_id=%s", (aid,))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("command", choices=["init", "prune"])
    cmd = parser.parse_args().command
    asyncio.run((initialize if cmd == "init" else prune)(os.environ["AGENT_CHECKPOINT_DSN"]))
