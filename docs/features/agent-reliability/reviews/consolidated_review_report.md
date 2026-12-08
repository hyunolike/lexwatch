# Agent Reliability: Consolidated EGM Review

Date: 2026-12-08. Execution: explicitly authorized uninterrupted stages 5 → 6 → 7 → 8 → 9. Target: `../design.md`; original split feature lines 1–199 / detailed lines 200–202; revised split feature lines 1–209 / detailed lines 210–212. `../plan.md` is the authoritative full detailed plan.

**Result: feature architecture review completed; strict implementation readiness has not passed.** Stage 8 found no new architectural issues after approved technical clarifications. Stage 9 reported six distinct unresolved Major action items. These remain visible for the builder to resolve before treating affected phases as ready; no architectural scope change or operational activation was approved by this review.

## Review Evidence

All ten actual native reviewer runs used `fork_turns: none`, no inherited conversation, at most two concurrent children, explicit local reading lists, actual installed persona paths and required standards. Every reviewer returned read confirmation. Stage 6 received only the target and comprehension persona; both complete paraphrases are preserved in comprehension_report.md. Host instruction-file exclusion was not separately verified. Reviewers were read-only: no product writes, installs, builds, tests, network, history/memory retrieval or nested reviewers. Stage reports were written by the orchestrator after actual results, not simulated.

| Stage | Actual reviewers | Result | Report |
|---|---|---|---|
| 5 | zoom-out; inventive-catalyst | 2 Major; No false compromise detected | [Initial zoom-out](zoom_out_report.md) |
| 6 | comprehension directly | 1 Nit; full paraphrases retained | [Comprehension](comprehension_report.md) |
| 7 | design critic; structural; style | 4 design Major, structural none, 1 style Major | [Critic](critic_report.md) |
| 8 | zoom-out | No new findings; architectural clarifications accepted | [Intermediate zoom-out](intermediate_zoom_out_report.md) |
| 9 | implementation readiness; codebase details; style | 5 readiness Major, 3 codebase Major with overlap, 1 style Nit | [Implementation readiness](implementation_readiness_report.md) |

## Unresolved Action Items

No verified 🔴 Blocker was reported. The following 🟡 Major items prevent claiming a strict zero-decision implementation-ready plan.

| ID | Action | Raw findings | Required closure evidence |
|---|---|---|---|
| O1 | Define cross-language canonical request bytes, defaults/nulls, Unicode/date encoding and lowercase/uppercase hash form | S9-R1 | Shared Python/.NET golden fixture for Korean text, null metadata, passages and evidence order |
| O2 | Replace abbreviated and directory-wide file sections with exact action-labelled repository paths, including fixtures, generated migration/snapshot, baseline/results and reports | S9-R2, S9-B1 | Enforceable Create/Modify/Delete manifest with only narrow generated-output patterns |
| O3 | Regenerate OpenAPI and C# outputs in every schema-changing stable phase, or group those changes atomically | S9-R3 | Tasks 2–4 no longer claim completed commits with contract drift; actual regeneration checks during implementation |
| O4 | Specify runtime/reservation schema, typed graph state, idempotency and reserve/save/complete/prune transitions, plus response checks/usage types and adapter boundary | S9-R4, S9-B3 | Concrete schemas and state transitions; chosen saver guarded transaction API and actual preflight before activation |
| O5 | Define evaluation case input/expected/result schemas, scoring keys and denominators, expected holds and treatment of missing baseline fields | S9-R5 | Scored old/new example; disjoint (law_id,mst) splits; fixed baseline output path |
| O6 | Choose deferred AI-result application under the worker ownership fence and run-row lock; move evidence reconciliation/version allocation/mutations into it | S9-B2 | Exact interface/file contract and real-worker concurrency/late-conflict regression tests; update shared helper scope if needed |

The installed dependency compatibility, guarded saver behavior, real PostgreSQL restart/lock-loss tests, backend integration tests, live model evaluation and operational activation were not run by this review. Parent-provided package publication metadata is identified as such in plan.md. Publication metadata is not runtime compatibility evidence.

## Applied Approved-Scope Clarifications

| ID | Exact document change | Raw findings | Validation/disposition |
|---|---|---|---|
| A1 | design: bounded Evidence.passages (2 × 4,000 chars), same-source response/ProvenanceJson merge, unchanged Body/marks, shared Body-plus-passages readers for critics/recheck/mapping, review response passages, business retention independent of checkpoint prune; final all-run conflict comparison under WorkflowRun row lock after StepRun fence. spec: added acceptance clarification. plan: added exact affected reader/worker/tests paths and required round-trip/concurrent-conflict cases | S5-Z1, S7-D1, S7-D2 | Stage 8 accepted architectural clarification. O6 still needs the concrete deferred application mechanism |
| A2 | design/plan: reserve and observe at every physical NIM HTTP send, including internal retry and failover; graph counts logical calls; safe metadata only, unknown token usage null; ledger failure stops further sends. plan adds nim.py/base.py and focused provider tests | S5-Z2 | Stage 8 accepted architecture; actual hooks not implemented or tested here |
| A3 | design/plan: monotonic runtime generation; same-transaction, same-connection guard for budget/checkpoint/result writes; cancel on lock loss; reject late results and stale owners; dedicated lock-only connection-loss test; adapter incompatibility blocks activation | S7-D3 | Stage 8 accepted architecture. O4 still needs concrete storage/adapter transitions |
| A4 | design/plan: server GRAPH_VERSION selects executable namespace; request graph_version is a hint; fingerprint excludes identity/version transport fields; version restart retains ID-wide creation time, budgets and repair count | S7-D4 | Stage 8 accepted architecture. O1 still needs canonical byte encoding |
| A5 | design: explain three critic tiers; preserve request-carried current/prior questions, draft/checks and evidence while keeping server conversation storage absent | S6-C1, S7-S1 | Stage 8 accepted wording and architecture |
| A6 | design/plan: select langgraph 1.2.25 and langgraph-checkpoint-postgres 3.2.1 from parent-provided PyPI metadata, explicitly leaving install/API compatibility unverified | Parent technical selection | Not an independently verified dependency preflight |
| A7 | plan: isolated AGENT_TEST_DSN; required CI persistence DSN; optional safe loopback lexwatch_*_test .NET fixture override and safety-test path; preserve Testcontainers default; no tracked live DSN | Parent environment steering | Tests not run by reviewers; exact live credentials never saved in these docs |
| A8 | plan Task 4: separate existing request authentication from opening/closing checkpointer in lifespan | S9-S1 | Exact editorial correction applied; no re-audit |

## Raw Finding Traceability

| Raw ID | Consolidated ID | State |
|---|---|---|
| S5-Z1 | A1 | Document architecture clarified; concrete integration O6 remains |
| S5-Z2 | A2 | Document architecture clarified |
| S6-C1 | A5 | Clarified |
| S7-D1 | A1 | Document architecture clarified; O6 remains |
| S7-D2 | A1 | Document architecture clarified |
| S7-D3 | A3 | Document architecture clarified; O4 remains |
| S7-D4 | A4 | Document architecture clarified; O1 remains |
| S7-S1 | A5 | Clarified |
| S9-R1 | O1 | Open |
| S9-R2 | O2 | Open |
| S9-R3 | O3 | Open |
| S9-R4 | O4 | Open |
| S9-R5 | O5 | Open |
| S9-B1 | O2 | Open, duplicate consolidated |
| S9-B2 | O6 | Open |
| S9-B3 | O4 | Open, duplicate consolidated |
| S9-S1 | A8 | Editorial correction applied, not re-audited |

Inventive-catalyst, Stage 7 structural and Stage 8 zoom-out returned no finding IDs. No false compromise detected remains the actual catalyst conclusion.

## Exact Files Changed by This Review

- `docs/features/agent-reliability/design.md`
- `docs/features/agent-reliability/spec.md`
- `docs/features/agent-reliability/plan.md`
- `docs/features/agent-reliability/reviews/zoom_out_report.md`
- `docs/features/agent-reliability/reviews/comprehension_report.md`
- `docs/features/agent-reliability/reviews/critic_report.md`
- `docs/features/agent-reliability/reviews/intermediate_zoom_out_report.md`
- `docs/features/agent-reliability/reviews/implementation_readiness_report.md`
- `docs/features/agent-reliability/reviews/consolidated_review_report.md`

No product code, packages, credentials, deployment settings or commits were changed by the review orchestrator. No failed/not-run reviewer. No re-audit was claimed for final Stage 9 editorial remediation. Subsequent builder resolutions must append their actual disposition and evidence rather than replacing these historical reviewer outcomes with a pass.
