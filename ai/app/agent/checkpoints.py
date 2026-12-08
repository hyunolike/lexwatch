from contextlib import asynccontextmanager
from contextvars import ContextVar

import psycopg
from langgraph.checkpoint.base import get_serializable_checkpoint_metadata
from langgraph.checkpoint.postgres.aio import AsyncPostgresSaver
from psycopg.rows import dict_row
from psycopg_pool import AsyncConnectionPool

from app.agent import budget
from app.agent.privacy import require_public
from app.errors import AnalysisError

OPTIONS = dict(
    autocommit=True,
    row_factory=dict_row,
    prepare_threshold=0,
    options="-csearch_path=agent_runtime",
    connect_timeout=4,
)

_pending_size = ContextVar('checkpoint_size_proposal', default=None)


async def configure_session(conn):
    # Supabase's session pooler can ignore libpq startup options.
    # Issue SQL on each physical connection before any unqualified table access.
    await conn.execute("SET search_path TO agent_runtime")


class GuardedSaver(AsyncPostgresSaver):
    """Pinned saver uses _cursor for both aput and aput_writes. Fence the actual SQL."""

    def __init__(self, owner):
        self.deep = owner.version.startswith('deepagents-')
        if self.deep:
            from app.agent.deep_state import PublicSerializer
            super().__init__(owner.pool, serde=PublicSerializer())
        else:
            super().__init__(owner.pool)
        self.owner = owner

    @asynccontextmanager
    async def _cursor(self, *, pipeline=False):
        async with self.owner.transaction() as (cursor, _):
            proposed = _pending_size.get()
            if self.deep and proposed is not None:
                await cursor.execute('''
                    WITH latest AS (
                      SELECT DISTINCT ON (checkpoint_ns) checkpoint_ns, checkpoint_id,
                        COALESCE((metadata->>'lexwatch_state_bytes')::bigint,0) AS state_bytes
                      FROM checkpoints WHERE thread_id=%s
                      ORDER BY checkpoint_ns, checkpoint_id DESC
                    )
                    SELECT l.checkpoint_ns, l.checkpoint_id, l.state_bytes,
                      COALESCE(sum(octet_length(w.blob)),0) AS pending_bytes
                    FROM latest l LEFT JOIN checkpoint_writes w
                      ON w.thread_id=%s AND w.checkpoint_ns=l.checkpoint_ns AND w.checkpoint_id=l.checkpoint_id
                    GROUP BY l.checkpoint_ns,l.checkpoint_id,l.state_bytes
                ''', (self.owner.thread_id, self.owner.thread_id))
                rows = await cursor.fetchall()
                ns, checkpoint_id, full, incoming = proposed
                total = incoming
                for row in rows:
                    current = row['state_bytes'] + row['pending_bytes']
                    if full and row['checkpoint_ns'] == ns:
                        # A full snapshot covers its preceding pending writes. Never let an older save
                        # reduce the conservative contribution of a newer namespace checkpoint.
                        if row['checkpoint_id'] > checkpoint_id:
                            total += max(0, current - incoming)
                    else:
                        total += current
                from app.agent.deep_state import STATE_LIMIT
                if total > STATE_LIMIT:
                    raise AnalysisError('CONTEXT_BUDGET_EXCEEDED')
            yield cursor

    async def aput(self, config, checkpoint, metadata, new_versions):
        if self.deep:
            from app.agent.deep_state import public_bytes
            state_bytes = len(public_bytes(checkpoint['channel_values']))
        else:
            require_public(checkpoint["channel_values"])
        effective_metadata = get_serializable_checkpoint_metadata(config, metadata)
        require_public(effective_metadata)
        if self.deep:
            effective_metadata['lexwatch_state_bytes'] = state_bytes
        # Pass the checked metadata and only routing fields. The saver must not reimport
        # unchecked scalar values from the caller's mutable config while it awaits SQL.
        routing = {
            key: config["configurable"][key]
            for key in ("thread_id", "checkpoint_ns", "checkpoint_id")
            if key in config["configurable"]
        }
        token = _pending_size.set((routing.get('checkpoint_ns', ''), checkpoint['id'], True, state_bytes)) if self.deep else None
        try:
            return await super().aput({"configurable": routing}, checkpoint, effective_metadata, new_versions)
        finally:
            if token is not None:
                _pending_size.reset(token)

    async def aput_writes(self, config, writes, task_id, task_path=""):
        # LangGraph persists exception reprs by default. Never serialize upstream payloads.
        safe = [(key, "ANALYSIS_INTERRUPTED" if key == "__error__" else value) for key, value in writes]
        if self.deep:
            from app.agent.deep_state import public_bytes
            incoming = sum(len(public_bytes(value)) for _, value in safe)
            cfg = config['configurable']
            token = _pending_size.set((cfg.get('checkpoint_ns', ''), cfg.get('checkpoint_id', ''), False, incoming))
        else:
            require_public(safe)
            token = None
        try:
            await super().aput_writes(config, safe, task_id, task_path)
        finally:
            if token is not None:
                _pending_size.reset(token)


class PostgresStore:
    def __init__(self, dsn):
        self.dsn = dsn
        self.pool = AsyncConnectionPool(
            dsn, min_size=0, max_size=2, open=False, kwargs=OPTIONS,
            configure=configure_session, timeout=5,
        )

    @asynccontextmanager
    async def owner(self, analysis_id, fingerprint, version):
        require_public(analysis_id)
        async with await psycopg.AsyncConnection.connect(self.dsn, **OPTIONS) as lock:
            await configure_session(lock)
            cur = await lock.execute(
                "SELECT pg_try_advisory_lock(hashtextextended(%s,0)) AS acquired, pg_backend_pid() AS pid",
                (analysis_id,),
            )
            claim = await cur.fetchone()
            if not claim["acquired"]:
                raise AnalysisError("ANALYSIS_BUSY")
            try:
                async with lock.transaction():
                    await lock.execute(
                        """INSERT INTO analyses(analysis_id,input_hash,graph_version) VALUES (%s,%s,%s)
                                          ON CONFLICT DO NOTHING""",
                        (analysis_id, fingerprint, version),
                    )
                    cur = await lock.execute(
                        """SELECT *, now() >= created_at + interval '24 hours' AS expired
                                                FROM analyses WHERE analysis_id=%s FOR UPDATE""",
                        (analysis_id,),
                    )
                    row = await cur.fetchone()
                    if row["input_hash"] != fingerprint:
                        raise AnalysisError("ANALYSIS_INPUT_MISMATCH", 409)
                    same_version = row["graph_version"] == version
                    if not same_version:
                        # Version transitions clear only the destination thread, atomically with the ID-level claim.
                        await AsyncPostgresSaver(lock).adelete_thread(f"{version}:{analysis_id}:{fingerprint}")
                    cached = same_version and row["result"] is not None
                    reserved = (
                        0
                        if cached or row["expired"]
                        else min(budget.SLICE_MS, budget.TOTAL_MS - row["consumed_ms"])
                    )
                    resumed = row["generation"] > 0
                    row["generation"] += 1
                    await lock.execute(
                        """UPDATE analyses SET generation=%s, consumed_ms=consumed_ms+%s,
                          version_restarted=(version_restarted OR graph_version<>%s), graph_version=%s, result=CASE WHEN graph_version=%s THEN result ELSE NULL END
                          WHERE analysis_id=%s""",
                        (row["generation"], reserved, version, version, version, analysis_id),
                    )
            except psycopg.OperationalError:
                if lock.closed:
                    raise AnalysisError("ANALYSIS_LOCK_LOST") from None
                raise
            # A pooler's protocol BackendKeyData PID may be synthetic. Fence the SQL session.
            owner = budget.AnalysisBudget(self.pool, claim["pid"], row, version, reserved, resumed)
            owner.saver = GuardedSaver(owner)
            owner.lock = lock
            yield owner
