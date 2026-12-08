### Spec Compliance

❌ Issues found for `bbea946..68a5a36`. Five Important findings remain in the HTTP deadline, time accounting, first reservation, version restart and public-state boundary. The requested Task 4 files and provider/contract changes are present.

⚠️ Task 5 owns the .NET 130-second wait, frozen request serialization, selected evidence passage persistence, StepRun ownership and result publication. The generated properties at `backend/src/LexWatch.Api/Ai/AiClient.g.cs:940` and `backend/src/LexWatch.Api/Ai/AiClient.g.cs:987` expose the wire contract. This diff cannot verify its use by the workflow or the final approval transaction.

### Strengths

- `ai/app/agent/budget.py:49` and `ai/app/agent/checkpoints.py:28` fence normal saver operations and ledger writes on the same transaction as their SQL. The PostgreSQL tests exercise both pending writes after a generation change and rollback of an in-flight checkpoint after loss of the dedicated connection at `ai/tests/test_agent_persistence.py:43` and `ai/tests/test_agent_persistence.py:414`.
- `ai/tests/test_agent_persistence.py:159` kills the first Python process after a tool checkpoint and starts a second process. The test asserts both the saved evidence and durable counters. `ai/app/providers/llm/nim.py:156` observes each physical send, and `ai/tests/test_agent_persistence.py:115` checks two 429 sends, a real adapter switch, actual known token usage and null failure usage.
- `ai/app/agent/fingerprint.py:10` uses typed defaults, ordered evidence and UTC millisecond timestamps. `ai/tests/test_fingerprint.py:8` checks independently specified canonical bytes and SHA-256 values. `ai/app/agent/graph.py:66` reindexes original and raw acquired evidence, with tests for conflicting versions and new passages under an existing ID at `ai/tests/test_agent_graph.py:90` and `ai/tests/test_agent_graph.py:118`.
- `ai/app/main.py:33` keeps token middleware. `ai/app/agent/loop.py:147` preserves keyless extraction. `ai/app/agent/checkpoints.py:41` sets the pool maximum to two, while `ai/app/agent/admin.py:14` and `ai/app/agent/admin.py:30` keep initialization and seven-day pruning explicit. `render.yaml:58` keeps legacy active.

### Issues

#### Critical

None.

#### Important

1. **The 120-second HTTP deadline covers only graph invocation.** `ai/app/agent/runtime.py:77` puts the deadline around `ainvoke`. Ownership acquisition at `ai/app/agent/runtime.py:122`, initial or cached state reads at `ai/app/agent/runtime.py:62`, and final reads and commit at `ai/app/agent/runtime.py:96` run outside it. A ledger row lock can block a database statement indefinitely while the dedicated connection continues to answer the heartbeat. A request can therefore exceed even the .NET 130-second wait. Bound ownership, recovery and finalization with one request deadline and reserve time for cancellation or conservative ledger settlement. Test a blocked ownership or finalization statement against a short injected deadline.

2. **An early provider timeout consumes a whole time slice.** `ai/app/agent/runtime.py:87` charges all reserved milliseconds on any `ANALYSIS_SLICE_EXHAUSTED`. `ai/app/agent/graph.py:192` maps provider `LLM_TIMEOUT` to this code, including a retry that cannot fit before the deadline. The existing `ai/tests/test_agent_graph.py:137` exercises an early provider timeout without checking durable elapsed time. A healthy process returning this 503 can consume 120 seconds after only part of the slice elapsed. Preserve the retry signal but settle using actual elapsed time for an early return. A hard crash still retains the reservation, and a genuine slice expiration consumes the slice.

3. **Loss of the owner session during the first reservation can commit 120 seconds and a generation.** `ai/app/agent/checkpoints.py:65` checks the dedicated PID once. The initial ledger update at `ai/app/agent/checkpoints.py:73` and commit execute on a different connection, outside the post-write check used at `ai/app/agent/budget.py:64`. If the lock session dies while that update executes, the next owner can inherit a charged slice from an acquisition that never became usable. Execute the initial ledger transaction on the already locked dedicated connection or otherwise provide equivalent fencing through its write. Add a PostgreSQL case that interrupts ownership during that initial update and verifies rollback of the generation and reservation.

4. **Returning to a previously used server version revives the old checkpoint.** `ai/app/agent/checkpoints.py:66` identifies a version transition and clears the cached result, but `ai/app/agent/budget.py:40` constructs the same thread ID every time a given version serves the analysis. `ai/app/agent/runtime.py:64` always reads that thread. With v1 → v2 → v1, a completed v1 snapshot has no pending nodes and is immediately republished, or an older partial v1 snapshot resumes. This can occur during a rolling deployment with both revisions serving traffic. Start the destination thread fresh on an actual version transition, under ownership, while preserving the ID-level ledger. Keep the prescribed thread format if clearing prior destination checkpoints. Extend the one-way rollout case at `ai/tests/test_agent_persistence.py:280` with the second transition.

5. **Free-text checkpoint fields can retain configured credentials.** `ai/app/agent/graph.py:51` recognizes a limited set of query parameters, URL userinfo and a textual authorization header. `ai/app/agent/graph.py:197` relies on that predicate for arbitrary model question, reason, memo and tool argument strings. A configured API key or OC copied as a plain value in one of those fields passes this check and can enter a checkpoint and `analyses.result`. The existing case at `ai/tests/test_agent_graph.py:147` only covers the OC query-string form. Enforce the public-state rule for known credential values and structured credential fields at the persistence boundary. Use synthetic sentinels to assert they are absent from checkpoint writes and the stored final result.

#### Minor

None.

### Focused checks and scope

- Checked whether an adapter can emit a timeout before the wall-clock deadline. The hunk ends inside the retry logic, so inspected its continuation and the call that supplies the deadline at `ai/app/providers/llm/nim.py:190` and `ai/app/providers/llm/nim.py:218`. It can leave the loop when the next wait exceeds remaining time. `ai/app/providers/llm/base.py:25` confirms output-format errors have their own exception type.
- Checked whether attaching the source-budget callback could affect another analysis or miss the original-detail reads. The factory at `ai/app/agent/loop.py:74` makes a fresh client. `ai/app/agent/tools.py:109` uses that client for detail reads, and `ai/app/lawapi.py:115` reserves immediately before the HTTP operation. The binding detail-specific budget definition is in `docs/features/agent-reliability/design.md:164`.
- Checked whether the verifier's pre-send deterministic checks changed the required Task 4 interface. The continuation at `ai/app/agent/validation.py:171` handles deterministic failures, `ai/app/agent/graph.py:145` validates citations before model reservation, and graph mode explicitly propagates the timeout at `ai/app/agent/graph.py:153`. The controller clarified that graph nodes own logical reservations.
- Reviewed the supplied diff in bounded passes, including the generated client, schema and dependency metadata. Cross-checked rolling-version, time and privacy semantics against `docs/features/agent-reliability/spec.md:40` and `docs/features/agent-reliability/design.md:134`. The controller confirmed 15 real-PostgreSQL tests and 212 full AI tests passed at this head. No suite was rerun in this review.

### Assessment

**Task quality — Needs fixes.** Durable graph reuse, physical send accounting and normal write fencing are covered by meaningful integration tests. The remaining issues affect request completion, retained time, freshness after version transitions and the contents permitted in storage.
