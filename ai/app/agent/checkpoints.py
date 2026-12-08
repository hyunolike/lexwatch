from contextlib import asynccontextmanager

import psycopg
from langgraph.checkpoint.postgres.aio import AsyncPostgresSaver
from psycopg.rows import dict_row
from psycopg_pool import AsyncConnectionPool

from app.agent import budget
from app.errors import AnalysisError

OPTIONS = dict(
    autocommit=True,
    row_factory=dict_row,
    prepare_threshold=0,
    options="-csearch_path=agent_runtime",
    connect_timeout=4,
)


class GuardedSaver(AsyncPostgresSaver):
    """Pinned saver uses _cursor for both aput and aput_writes. Fence the actual SQL."""

    def __init__(self, owner):
        super().__init__(owner.pool)
        self.owner = owner

    @asynccontextmanager
    async def _cursor(self, *, pipeline=False):
        async with self.owner.transaction() as (cursor, _):
            yield cursor

    async def aput_writes(self, config, writes, task_id, task_path=""):
        # LangGraph persists exception reprs by default. Never serialize upstream payloads.
        safe = [(key, "ANALYSIS_INTERRUPTED" if key == "__error__" else value) for key, value in writes]
        await super().aput_writes(config, safe, task_id, task_path)


class PostgresStore:
    def __init__(self, dsn):
        self.dsn = dsn
        self.pool = AsyncConnectionPool(dsn, min_size=0, max_size=2, open=False, kwargs=OPTIONS, timeout=5)

    @asynccontextmanager
    async def owner(self, analysis_id, fingerprint, version):
        async with await psycopg.AsyncConnection.connect(self.dsn, **OPTIONS) as lock:
            cur = await lock.execute(
                "SELECT pg_try_advisory_lock(hashtextextended(%s,0)) AS acquired", (analysis_id,)
            )
            if not (await cur.fetchone())["acquired"]:
                raise AnalysisError("ANALYSIS_BUSY")
            async with self.pool.connection() as conn, conn.transaction():
                await conn.execute(
                    """INSERT INTO analyses(analysis_id,input_hash,graph_version) VALUES (%s,%s,%s)
                                      ON CONFLICT DO NOTHING""",
                    (analysis_id, fingerprint, version),
                )
                cur = await conn.execute(
                    """SELECT *, now() >= created_at + interval '24 hours' AS expired
                                            FROM analyses WHERE analysis_id=%s FOR UPDATE""",
                    (analysis_id,),
                )
                row = await cur.fetchone()
                if row["input_hash"] != fingerprint:
                    raise AnalysisError("ANALYSIS_INPUT_MISMATCH", 409)
                await budget.check_lock(cur, lock.info.backend_pid, analysis_id)
                same_version = row["graph_version"] == version
                cached = same_version and row["result"] is not None
                reserved = (
                    0 if cached or row["expired"] else min(budget.SLICE_MS, budget.TOTAL_MS - row["consumed_ms"])
                )
                resumed = row["generation"] > 0
                row["generation"] += 1
                await conn.execute(
                    """UPDATE analyses SET generation=%s, consumed_ms=consumed_ms+%s,
                      version_restarted=(version_restarted OR graph_version<>%s), graph_version=%s, result=CASE WHEN graph_version=%s THEN result ELSE NULL END
                      WHERE analysis_id=%s""",
                    (row["generation"], reserved, version, version, version, analysis_id),
                )
            owner = budget.AnalysisBudget(self.pool, lock.info.backend_pid, row, version, reserved, resumed)
            owner.saver = GuardedSaver(owner)
            owner.lock = lock
            yield owner
