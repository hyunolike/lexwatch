"""ID-level reservations are independent of the graph checkpoint namespace."""

import time
from contextlib import asynccontextmanager
from copy import deepcopy

from psycopg import sql
from psycopg.types.json import Jsonb

from app.agent.models import UsageEvent
from app.agent.privacy import require_public
from app.errors import AnalysisError

LIMITS = {"tools": 8, "http": 12, "models": 6, "providers": 12, "repairs": 1}
SLICE_MS = 120_000
TOTAL_MS = 360_000


class BudgetExhausted(Exception):
    pass


async def check_lock(cursor, pid, analysis_id):
    await cursor.execute(
        """
        SELECT 1 FROM pg_locks WHERE pid=%s AND locktype='advisory' AND granted
        AND classid=((hashtextextended(%s,0) >> 32) & 4294967295)::oid
        AND objid=(hashtextextended(%s,0) & 4294967295)::oid AND objsubid=1
        """,
        (pid, analysis_id, analysis_id),
    )
    if not await cursor.fetchone():
        raise AnalysisError("ANALYSIS_LOCK_LOST")


class AnalysisBudget:
    def __init__(self, pool, pid, row, version, reserved_ms, resumed):
        self.pool, self.pid = pool, pid
        self.analysis_id = row["analysis_id"]
        self.generation = row["generation"]
        self.thread_id = f"{version}:{self.analysis_id}:{row['input_hash']}"
        self.reserved_ms = reserved_ms
        self.started = time.monotonic()
        self.resumed = resumed
        self.expired = row["expired"]
        self.cached = row["result"] if row["graph_version"] == version else None
        self.version = version

    @asynccontextmanager
    async def transaction(self):
        async with self.pool.connection() as conn, conn.transaction(), conn.cursor(binary=True) as cur:
            await cur.execute(
                """
                SELECT * FROM analyses WHERE analysis_id=%s FOR UPDATE
                """,
                (self.analysis_id,),
            )
            row = await cur.fetchone()
            if not row or row["generation"] != self.generation:
                raise AnalysisError("ANALYSIS_LOCK_LOST")
            await check_lock(cur, self.pid, self.analysis_id)
            yield cur, row
            # The dedicated lock connection can die while a blob is encoded or SQL is in flight.
            # Fail inside this transaction so even those completed statements are rolled back.
            await check_lock(cur, self.pid, self.analysis_id)

    async def snapshot(self):
        async with self.transaction() as (_, row):
            return row

    async def reserve(self, kind, event: UsageEvent | None = None):
        if event is not None:
            require_public(event.model_dump())
        limit = LIMITS[kind]
        async with self.transaction() as (cur, row):
            count = row[kind]
            if count >= limit:
                raise BudgetExhausted(f"{kind.upper()}_BUDGET_EXHAUSTED")
            await cur.execute(
                sql.SQL("UPDATE analyses SET {}=%s WHERE analysis_id=%s").format(sql.Identifier(kind)),
                (count + 1, self.analysis_id),
            )
            if event is not None:
                await cur.execute(
                    "UPDATE analyses SET events=events || %s WHERE analysis_id=%s",
                    (Jsonb([event.model_dump()]), self.analysis_id),
                )
            return count

    async def observe(self, index, outcome, elapsed_ms, usage):
        async with self.transaction() as (cur, row):
            events = deepcopy(row["events"])
            event = events[index]
            event.update(outcome=outcome, elapsed_ms=elapsed_ms)
            for key in ("prompt_tokens", "completion_tokens", "total_tokens"):
                value = usage.get(key)
                if type(value) is int and 0 <= value < 2**31:
                    event[key] = value
            await cur.execute(
                "UPDATE analyses SET events=%s WHERE analysis_id=%s", (Jsonb(events), self.analysis_id)
            )

    def elapsed(self):
        return min(self.reserved_ms, max(0, round((time.monotonic() - self.started) * 1000)))

    async def finish(self, result, elapsed_ms):
        require_public(result)
        async with self.transaction() as (cur, _):
            refund = self.reserved_ms - min(self.reserved_ms, max(0, elapsed_ms))
            await cur.execute(
                """UPDATE analyses SET consumed_ms=consumed_ms-%s, result=%s
                                 WHERE analysis_id=%s""",
                (refund, Jsonb(result) if result is not None else None, self.analysis_id),
            )
