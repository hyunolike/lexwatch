1. **Effective checkpoint metadata from runnable metadata and configurable values — ADDRESSED.** `ai/app/agent/checkpoints.py:36` derives the metadata using the pinned saver’s helper and checks it at `ai/app/agent/checkpoints.py:37` before invoking the saver. The forwarded configuration contains only the routing fields at `ai/app/agent/checkpoints.py:40`. The pinned helper excludes those fields from its second metadata merge (`langgraph/checkpoint/base/__init__.py:794`, `langgraph/checkpoint/base/__init__.py:826`), and the saver writes the resulting metadata at `langgraph/checkpoint/postgres/aio.py:307`. The PostgreSQL regression covers both metadata sources at `ai/tests/test_agent_persistence.py:646` and confirms public metadata precedence on readback at `ai/tests/test_agent_persistence.py:682`.

2. **Opaque keys in completed checkpoints and pending writes — ADDRESSED.** The recursive guard rejects non-string mapping keys at `ai/app/agent/privacy.py:45`. Both saver paths use it before serialization (`ai/app/agent/checkpoints.py:35`, `ai/app/agent/checkpoints.py:50`). The PostgreSQL regression places a bytes key inside a mapping nested within a list at `ai/tests/test_agent_persistence.py:643`, exercises both writes at `ai/tests/test_agent_persistence.py:650`, and checks all three checkpoint tables at `ai/tests/test_agent_persistence.py:657`.

### New breakage in the fix diff

None.

### Out-of-scope observations

None.

### Verification and verdict

The PostgreSQL log records 26 passes in 7.55 seconds. The controller independently observed the four new regression cases fail before the fix and all 26 pass afterward. No suites were rerun for this review.

**Fix round — All scoped findings addressed.** No new Critical or Important breakage in the fix diff.
