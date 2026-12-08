1. **Whole-request deadline — ADDRESSED.** `ai/app/agent/runtime.py:137` establishes the absolute deadline before graph processing. The task created at `ai/app/agent/runtime.py:157` includes ownership acquisition, state and ledger reads, execution and result commit. The wait at `ai/app/agent/runtime.py:160` bounds that task and the cancellation wait at `ai/app/agent/runtime.py:170` uses the remaining time. The PostgreSQL tests block ownership at `ai/tests/test_agent_persistence.py:450` and finalization at `ai/tests/test_agent_persistence.py:597`. The latter also checks that a retry reuses the completed graph.

2. **Refund after an early provider timeout — ADDRESSED.** `ai/app/agent/runtime.py:92` checks whether the deadline actually elapsed. An earlier provider timeout uses the owner's measured elapsed time, and `ai/app/agent/runtime.py:97` settles before raising the resumable error. `ai/app/agent/budget.py:109` computes the refund from that measurement. The early-return test reads the stored milliseconds and model count at `ai/tests/test_agent_persistence.py:475`. The existing genuine-timeout and killed-process cases retain their respective time charges at `ai/tests/test_agent_persistence.py:226` and `ai/tests/test_agent_persistence.py:223`.

3. **Initial reservation after loss of the dedicated session — ADDRESSED.** The connection taking the session advisory lock at `ai/app/agent/checkpoints.py:54` also opens the ownership transaction at `ai/app/agent/checkpoints.py:60` and executes the generation and time update at `ai/app/agent/checkpoints.py:86`. Terminating that session rolls back the in-flight claim. `ai/tests/test_agent_persistence.py:481` blocks the first update in PostgreSQL, terminates the lock session and checks that neither a generation nor a time charge survived.

4. **Revival of an old checkpoint on A → B → A — ADDRESSED.** `ai/app/agent/checkpoints.py:75` clears the destination thread on each server-version change within that same transaction. The pinned saver's `langgraph/checkpoint/postgres/aio.py:354` deletes its checkpoint, blob and pending-write rows. The ledger update at `ai/app/agent/checkpoints.py:87` clears the prior result on transition and preserves the ID's counters. `ai/tests/test_agent_persistence.py:539` verifies three distinct responses and three model reservations. The existing test at `ai/tests/test_agent_persistence.py:280` verifies retention of the repair reservation with frozen input.

5. **Public-state checks on all saver writes and the final result — NOT ADDRESSED (Important).** The ordinary model-text case is fixed at `ai/app/agent/graph.py:185`. The final JSON result is checked at `ai/app/agent/budget.py:107`. The PostgreSQL test at `ai/tests/test_agent_persistence.py:551` verifies these paths against the persisted result and all three checkpoint tables. Two inputs to the saver still fall outside the storage check.

   - `ai/app/agent/checkpoints.py:35` validates the explicit metadata argument. The pinned saver's `langgraph/checkpoint/postgres/aio.py:307` writes the metadata returned by a helper which also imports scalar fields from runnable metadata and configurable values at `langgraph/checkpoint/base/__init__.py:794`. A credential field or configured secret supplied there can enter checkpoint metadata. The graph currently constructs a narrow config at `ai/app/agent/runtime.py:62`, and the direct saver test likewise supplies only routing fields at `ai/tests/test_agent_persistence.py:566`. The storage boundary needs to check the effective metadata that is persisted.
   - `ai/app/agent/privacy.py:45` checks a string representation of each mapping key. The original mapping goes to the saver at `ai/app/agent/checkpoints.py:36` or `ai/app/agent/checkpoints.py:42`. The pinned serializer accepts non-string keys at `langgraph/checkpoint/serde/jsonplus.py:876` and serializes the original object at `langgraph/checkpoint/serde/jsonplus.py:886`. An opaque bytes key inside a channel mapping can therefore enter the blob or pending-write table. The bytes case at `ai/tests/test_agent_graph.py:213` covers a value. Rejecting non-string mapping keys closes the remaining JSON-type gap.

   Extend the direct saver regression at `ai/tests/test_agent_persistence.py:551` with effective metadata contributed separately by runnable metadata and configurable fields. Cover a nested non-string mapping key in both a completed checkpoint and a pending write. Assert rejection before any database writes and verify the relevant JSON and blob columns for the same test thread.

### New breakage in the fix diff

None independently of the two remaining parts of finding 5.

### Out-of-scope observations

None.

### Verification and verdict

The controller verified 21 PostgreSQL tests passed in 7.43 seconds and 223 full AI tests passed in 7.48 seconds at `37e7f6c`. This re-review inspected the fix and the pinned saver and serialization code paths. No suites were rerun.

**Fix round — Findings remain open.** Findings 1–4 are addressed. Finding 5 remains open for effective checkpoint metadata and non-string mapping keys.
