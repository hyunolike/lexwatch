# Deep Agents Integration Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

**Goal:** Add a real Deep Agents analysis runtime with planning, bounded research delegation and restart recovery.

**Architecture:** Keep the .NET business workflow and the shared PostgreSQL owner/budget. Compile the Deep Agents harness as a child of the analysis graph, normalize its candidate into the existing evidence verification and repair path, and retain both old modes.

**Tech Stack:** Python 3.12, deepagents 0.7.46, LangChain 1.x, LangGraph 1.2.25, PostgreSQL checkpointer, .NET 10.

**Spec:** [Requirements](spec.md), [approved design](design.md), [SDK source findings](research.md).

## Global Constraints

- Maintain tools 8, HTTP 12, models 6, providers 12, repairs 1; request 120s, total 360s, resume window 24h, state 1MiB.
- All models and tools use the same owner. No host FS, shell, arbitrary network, cross-analysis memory or nested delegation.
- Final evidence is actual tool/input evidence, never generated notes or researcher prose. Preserve existing verification and .NET save/approval.
- Runtime namespace `deepagents-v1`; no shared cached results between modes and no automatic runtime fallback on storage errors.
- Keep current feature branch in the existing checkout. No new worktree requested; do not alter the user's checkout topology. Native execution continues under the approved design without a second plan approval.

## Review Focus

- Tool error or cancellation after an external read: persisted work must be reused and errors must not leak upstream payloads (Task 2/4).
- Child state and tool messages: evidence must survive delegation and restart without becoming generated prose (Task 2/4).
- Built-in summarization and filesystem tools: cannot bypass budgets, deadline, size or readonly roots (Task 1/2).
- Parent/child pending writes and version rollback: stale owners cannot persist objects, credentials or cached results (Task 1/3/4).
- Real provider function calls and a cold container: no implicit provider key, unsupported message type or OOM activation (Task 1/4).

## Task 1: Provider bridge and public state codec (DA-04/05/08)

**Files:** create `ai/app/agent/deep_model.py`, `deep_state.py`; modify `checkpoints.py`, `ai/pyproject.toml`, `ai/uv.lock`; tests `ai/tests/test_deep_model.py`, `test_deep_state.py`.

**Interfaces:** `ProviderChatModel(provider, budget, deadline, node)` implements async BaseChatModel invocation and `bind_tools`. `public_state(value)` returns only validated JSON for inspection; unsupported objects fail closed. A pinned JSON+message codec supports exact message/tool round trips without loosening generic privacy rules.

**Review resolutions:** Override `ResearchState.messages` with the full-state `add_messages` reducer in both harnesses; do not use SDK DeltaChannel. Serde uses explicit tagged dict/list/tuple/message/Send envelopes, restores only whitelisted System/Human/AI/Tool/Remove messages and Send, and rejects unknown objects. The first model-to-tools routing checkpoint is tested. `_DeltaSnapshot` is deliberately unsupported and its absence is asserted via actual persisted harness execution.

**Aggregate bound:** Under the existing analyses-row transaction, guarded saver checks latest checkpoints in every namespace of the current thread. Record public full-state encoded bytes in checkpoint metadata. Sum latest namespace sizes plus serialized pending writes belonging to those latest checkpoint IDs. For a proposed full checkpoint replace its namespace contribution; for pending writes conservatively add incoming serialized bytes. This is a conservative upper bound, with atomic row-lock serialization across concurrent saves; historical completed checkpoints are excluded. Pending duplicates may count conservatively but never reduce the bound. No schema migration. Oversize/unsafe save becomes a terminal hold recovered from last safe state.

- [x] Write failing bridge tests: preserved system/user/assistant/tool roles and IDs, function arguments, structured output, model+provider reservations, deadlines, secrets and unknown objects.
- [x] Run `uv run pytest tests/test_deep_model.py tests/test_deep_state.py -q`; expect missing production modules/behavior.
- [x] Implement bridge with explicit local token estimation (no tokenizer downloads), provider info and generic safe exceptions. Give all harness model clients the same owner.
- [x] Extend guarded saver only in the selected Deep Agents namespace: inspect public message state, metadata and pending writes; serialize and restore supported messages, enforce combined public state size. Existing legacy JSON checks stay unchanged.
- [x] Run new tests and existing agent/session tests; expect all passing. Commit this task.

## Task 2: Real harness, research and common verification (DA-01/02/03/06/07/09)

**Files:** create `ai/app/agent/deep_graph.py`, `deep_tools.py`; modify `graph.py`; tests `ai/tests/test_deep_graph.py`, `test_deep_tools.py`.

**Interfaces:** `build_deep_graph(req,llm,budget,deadline,saver)` returns the outer compiled graph. Reuse `initial_state` and the existing `response` mapper; extend graph state with SDK channels. Extract `analysis_nodes(req,llm,budget,deadline)` from existing graph construction for shared verify/repair without copying validation logic. `ResearchState` carries acquired Evidence and call records through parent and CompiledSubAgent. Deterministic ID reducers reject conflicting content.

- [x] Write failing real-harness tests using Scripted provider: direct candidate, explicit write_todos, task->research read->candidate, shared evidence/quote, bounded repair and insufficient evidence. Confirm RED.
- [x] Add real `create_deep_agent`, explicit Todo middleware and registered project profile; disable default general-purpose subagent. Build a compiled source-researcher without task or write tools. Add it to the parent harness.
- [x] Add tools using current schemas and Tools.run, Command state updates and per-command ledger reservations. Serialize individual operations without holding a non-reentrant tool lock while a delegated task invokes child tools. Propagate hard budget/storage errors out of SDK tool handling.

**Executable ordering:** Provider bridge rejects the entire response if it contains more than one tool call, before any tool can execute. Prompt and binding request a single tool; rejection is enforced independently of provider support. This prevents parent/sibling tool fan-out. The sole task may synchronously await its child tools without a cross-task lock, and the child has no task tool. Test a response containing two delegations plus a file tool: no tool executes and the run holds. Retry does not silently drop or reorder calls.
- [x] Use state-only backend with readonly `/evidence/`, writable `/notes/` only for main, and safe filesystem tool allowlists. Validate normalized paths, secret data and size before any backend mutation.
- [x] Mount compiled harness as graph node, then normalize candidate and invoke shared verify/repair. Any final unknown/unsafe tool or invalid candidate fails closed. Capture plan/delegation summaries in generic existing tool history.
- [x] Run `uv run pytest tests/test_deep_graph.py tests/test_deep_tools.py tests/test_agent_graph.py -q`; expect PASS, all models/tools counted. Commit.

## Task 3: Runtime identity and contract integration (DA-10/11)

**Files:** modify `ai/app/agent/runtime.py`, `loop.py`, `models.py`, `ai/app/main.py`; `backend/src/LexWatch.Api/Workflow/Steps/AnalyzeStep.cs`; generated `ai/openapi.json`, `backend/src/LexWatch.Api/Ai/AiClient.g.cs`; tests `ai/tests/test_deep_runtime.py` and `backend/tests/LexWatch.Tests/AnalysisSnapshotTests.cs`. Config/docs `.env.example`, `docker-compose.yml`, `docs/deploy.md`, `README.md`, feature task/review records.

- [x] Write RED tests for selecting deepagents, required identity/storage, keyless explicit fallback, API cancellation and AnalysisInfo.runtime; add .NET stage-summary case.
- [x] Select builder+version server-side, initialize the same store for either durable mode, and use the selected version for both cached responses and owner/thread identity. Preserve old behavior in both old modes.
- [x] Accept runtime `deepagents` in response model and .NET stage summary; generate OpenAPI/C# together with `scripts/gen-ai-client.sh`.
- [x] Run Python runtime and .NET tests plus contract drift check; expect PASS. Document the three modes and current activation status accurately. Commit.

## Task 4: Persistence, regression and operations (DA-06/08/09/12)

**Files:** `ai/tests/test_deep_persistence.py`, `scripts/eval_agent.py` (if needed to select runtime), results under `eval/results/`, feature reviews/tasks and deployment/readme records.

- [x] Write RED actual PostgreSQL tests for saved parent and delegated tool recovery, full child-process termination/new-process resume, completed replay, mode switching preserving budgets, stale child writes, lost lock, unsafe/oversize state and pending writes.
- [x] Fix only observed integration defects, retaining every assertion; run all AI tests with `AGENT_TEST_DSN` against a disposable local PostgreSQL. Expect no skipped DB checks.
- [x] Run existing 40-case contract evaluation and a runtime-specific scripted Deep Agents evaluation with preserved dataset/provider conditions. Record holds and calls, not legal accuracy claims.
- [x] Run .NET, web, API contract and Docker builds. Start actual AI container and test keyless health/analyze without external credentials. Test real provider planning/delegation and legal-source lookup in isolation, measure memory under 512MiB.
- [x] Request independent whole-branch review with the approved design and Review Focus. Resolve material findings with failing regression tests and rerun affected checks.
- [x] Open PR, wait required CI and merge. Drain active analyses, change only selected runtime configuration, deploy actual reviewed SHA, verify health, same-input restart recovery and .NET single-draft save, then real langgraph rollback and deepagents reactivation. Preserve checkpoints, budget and schedules; record actual evidence. If activation criteria fail, keep langgraph and report the exact remaining blocker.

## Traceability and execution record

Task 1 covers model/serialization; Task 2 harness/guarded sources; Task 3 mode and API; Task 4 recovery, evaluation and rollout. Progress, test evidence and justified interface adjustments are recorded in this plan's SDD ledger and summarized in [tasks](tasks.md). Deployment reports are feature artifacts, not a worklog.

Initial Task 4 rollout status (before output compatibility fix): PR/merge/deploy completed, but live-provider quota and final-output failures prevented the final draft and .NET activation gates. Production returned to langgraph. See the production report; do not mark the remaining rollout step complete.

## Task 5: Native final candidate submission compatibility

Regression: Groq rejects an undeclared `JSON` call after delegated research. Register a schema-backed, parent-only return_direct output tool and normalize its public candidate into the unchanged common verifier. Existing plain JSON output remains supported. Do not parse/replay provider error payloads or change provider/model/billing/budgets.

- [x] RED real harness tests for declared native JSON submission, no extra finalization model turn, common invalid-citation handling and charged tool budget.
- [x] Implement parent-only submitted candidate state and validated return_direct tool. Verify native and plain paths plus actual PostgreSQL recovery/replay.
- [x] Replay recorded public parent messages with real Groq; verify registered tool output and common source checks, then run full Python suite and same 40-case contract evaluation.
- [x] Independent focused review of return_direct boundary, native schema, persisted public state and budget handling.
- [x] PR/CI/merge/deploy; drain and activate deepagents, verify actual restart/replay and .NET single-draft persistence, rollback/reactivation while preserving schedules. Record actual outcomes; retain langgraph if gates fail.

### Task 5 operating-provider ruling

Repeated production preflight still returns Cloudflare HTTP429/error4006 (daily free allocation exhausted). For actual activation, explicitly select the already-configured Groq provider with `LLM_PROVIDER=groq` instead of retrying the unavailable primary on each new instance. Preserve the configured Groq model, both provider credentials, billing, and all budgets. This is an operating routing override, not a new provider implementation. Record the old selector (`auto`) and final selector; keep it through rollback/reactivation so restart validation uses the available provider without priming a circuit-breaker. Cost: automatic primary recovery/failover is not used until the operator verifies Cloudflare and restores `auto`. Production verification must still pass from a fresh process under the same limits.

Final rollout: PR57/b781d9e passed production restart and completed replay, .NET frozen-input retry/draft1/all critics success, actual langgraph rollback and deepagents reactivation. Same probe models/providers1→2→3; original completed result and counts unchanged. Schedules restored. Current selector Groq, runtime deepagents. See production-activation-v2 report.
