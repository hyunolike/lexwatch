# Stage 9: Implementation Readiness Review

Date: 2026-12-08. Mode: uninterrupted single pass. Target: design lines 210–212 and authoritative `../plan.md` in full. Readiness and codebase-details used the implementation-readiness standard. All reviewers run as fresh native contexts with `fork_turns: none`; host instruction-file exclusion is unverified. Reviewers are read-only. No builds, tests, network, history, memory, installation or nested agents were used in these reviews.

## Implementation-readiness reviewer

Verdict: FAIL — five Major findings. No Blocker reported.

### S9-R1 — Major — Cross-language input fingerprint bytes are unspecified

Scope: plan lines 29, 84, 99–103; design lines 129–135. Included fields and evidence order are defined, but canonical JSON does not define property order, omitted/default/null values, Unicode escaping, UTF-8 encoding, date/time form or hash casing. .NET freezes the request using System.Text.Json Web defaults; Python verifies a Pydantic model. Specify a byte-level protocol and shared Korean/null/passages/order golden fixtures.

### S9-R2 — Major — Exact write allowlist is incomplete

Scope: plan Task 1 baseline output; Task 2 unspecified detail fixtures; Task 5 abbreviated paths and unnamed EF migration/snapshot; Task 6 entire reviews directory. Enumerate repository-relative Create/Modify/Delete paths. Generated migration names may use a narrow generated-output pattern. Missing proposed new files are not defects.

### S9-R3 — Major — Schema-changing task commits leave generated contracts stale

Scope: Tasks 2–5. Evidence changes in Task 2, chat law in Task 3 and analysis contracts in Task 4, but generated OpenAPI/C# outputs appear only in Task 5. CI regenerates and rejects drift at each intermediate commit. Regenerate and scope both outputs in every schema-changing phase, or group the changes into one atomic stable checkpoint.

### S9-R4 — Major — Persistent state and public analysis response contracts remain unspecified

Scope: plan lines 30, 82–89; design state/storage/budget/API sections. Define concrete runtime/reservation table keys and columns, attempt identity, completed result fields, version-independent repair accounting, tombstones, serialized graph state and response `analysis.checks`/`usage` types and nullability. Bind generation and reservation tests to explicit state transitions.

### S9-R5 — Major — Evaluation lacks reproducible case and scoring contracts

Scope: plan Tasks 1 and 6; design evaluation section. `input`, `expected` and returned scoring dict have no schemas or denominators/pass rules. Define baseline handling of missing pre-feature check/quote fields, hold expectations, source availability versus semantic judgment, split isolation by (law_id, mst), exact output paths and scored old/new examples.

Required dependency/adapter preflight is not another missing-design finding. Published graph versions do not prove Python 3.12 compatibility. The plan explicitly blocks activation if guarded same-transaction checkpoint writes cannot be established; no such preflight was claimed complete here.

Read confirmation: actual readiness persona and standard, target detailed range, full plan, spec/research, root README, and relevant schemas, loop/tools/LawApi, providers, API/errors/chat, .NET analyze/fetch/worker fence, mapping/entities/critics/recheck/reviews, PostgreSQL test fixture, contract generation and CI.

## Codebase-details reviewer

Verdict: FAIL — three Major findings. No verified Blocker.

### S9-B1 — Major — File boundary is not an executable allowlist

Scope: plan Tasks 2, 5 and 6. Missing action labels, abbreviated paths, unnamed migration/snapshot, fixture directory and reviews directory corroborate S9-R2. Use one action-labelled manifest; actual existing snapshot is `backend/src/LexWatch.Api/Data/Migrations/LexWatchDbModelSnapshot.cs`.

### S9-B2 — Major — Result application is not integrated with the worker-owned transaction

Scope: plan lines 27, 99–107; AnalyzeStep.cs, WorkflowWorker.cs and AiTestSupport.cs. AnalyzeStep currently stages evidence/tool calls and allocates a memo version before the worker opens and fences its result transaction. Adding a run lock afterward does not move these decisions under that transaction. Choose a deferred result application contract: retain the AI response without staging business mutations, then under worker ownership and run-row lock reload/reconcile evidence, allocate the version and apply either success or conflict hold atomically. Specify interface/result changes and paths. AiSeed.ExecuteAsync bypasses the worker fence, so concurrent/conflict tests need a real-worker helper or route.

### S9-B3 — Major — Runtime storage and transition contract remains design work

Scope: plan runtime clarifications and Task 4. Corroborates S9-R4, also requiring concrete adapter method boundaries and acquire/resume/reserve/save/complete/prune pseudocode. Current loop has request-local variables and no existing durable runtime implementation. A chosen adapter API and recorded compatibility preflight are prerequisites; inability to provide guarded writes blocks activation.

Read confirmation: actual codebase-details persona and standard, target range, full plan, spec/research and root README; Python source/provider/API/retrieval code; .NET workflow/mapping/gateway/critic/review/data code; fixture and shared test infrastructure; CI/deployment and generation script. Actual local source verification performed.

## Style reviewer

### S9-S1 — Nit — Separate request authentication from connection lifespan

Scope: plan Task 4 Step 4, line 89 at review time. “Authenticated lifespan setup” leaves the authentication target unclear. Preserve existing HTTP request authentication; open/close the checkpointer in lifespan; keep initialization/prune commands separate. The orchestrator applied this exact wording correction after the review; it was not independently re-audited.

No other material ambiguity, exaggeration or unverified capability claim found. Package installation and live model evaluation remain explicitly unverified.

Read confirmation: actual style persona, target detailed range and supporting design context, full plan, spec/research and root README. No separate style standard. Read-only; no network/writes/builds/nested reviewers.

## Failed Reviewers

None. All three Stage 9 reviewers completed and confirmed required reads. No failed or not-run reviewer was substituted by an orchestrator review.
