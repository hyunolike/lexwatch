# Stage 7: Critic Review

Date: 2026-12-08. Mode: uninterrupted single pass. Original feature scope: design lines 1–199. Three fresh native reviewers used `fork_turns: none`; each confirmed reading its actual persona, target and selected local baseline. Design and structural reviewers confirmed `feature-spec-standard.md`; style had no separate standard. Reviewers were read-only, with no network/history/memory/builds or nested agents.

## Design critic

### S7-D1 — Major — Selected input cannot detect all same-run evidence conflicts

Scope: design original lines 75, 122; AnalyzeStep.cs lines 31–40, 49–55, 146. Python receives a selected subset of run evidence. A tool may fetch an existing ID outside that subset, or another group may store it after the snapshot. Existing AnalyzeStep skips matching IDs. Recheck normalized IDs, versions and source hashes against all stored run evidence in the final owned transaction; prevent memo persistence and hold EVIDENCE_CONFLICT on disagreement. Concurrent group inserts must be serialized as part of this check.

### S7-D2 — Major — Used additional passages are absent from business evidence

Scope: design original lines 75, 89–96, 145, 166. Graph-only passages disappear from .NET Body-based critics and review responses; pruning after seven days can remove the only copy. Preserve support excerpts with IDs and source hashes in business records and make critic/review consumers use the same data, while retaining existing Body.

### S7-D3 — Major — Losing the separate advisory-lock connection allows overlapping writers

Scope: design original lines 135, 141–145, 162. A disconnected session releases its advisory lock while a model request or another checkpoint connection may continue. A second owner can then write the same state. Define cancellation on lock loss and durable generation fencing for every subsequent write, including late results; test termination of only the lock connection while checkpoint connections remain available.

### S7-D4 — Major — Frozen graph_version conflicts with deployed graph version

Scope: design original lines 122–129, 170, 174. Retry sends the frozen graph_version but a new deployment must not read old graph state. Specify server authority over the executable version, fingerprint treatment of version metadata, and preservation of analysis-wide budgets and repair count across a namespace restart.

## Structural reviewer

No findings. The feature scope contains motivation, boundaries, alternatives and concrete trade-offs, component/data flows, security and failure limits. Heading hierarchy, tables, lists, fences and local links passed. The standard does not require literal English heading names. The reviewer read actual persona, standard, target, sibling baseline documents and root README; code was not needed for this structural check.

## Style reviewer

### S7-S1 — Major — CALIBRATE the claim about existing stateless chat

Scope: original design line 85. “Current question and source only” contradicts review_chat.py lines 147–165, which also supplies previous user questions and the review draft and findings. Say that request-carried context is retained while server-side conversation persistence remains absent; otherwise an implementer could remove existing behavior.

No other style findings. The reviewer read actual style persona, target feature scope, sibling spec/plan/research, relevant README, Python analysis/chat and .NET analysis/worker/recheck code.

## Disposition before Stage 8

The orchestrator added narrow approved-scope contracts for support-passage round trip, final transaction conflict fencing, lock-loss generation fencing, server version authority, real-send accounting and chat wording, plus the Stage 6 critic explanation. Exact changes and downstream readiness results are tracked in consolidated_review_report.md. These edits are not an independent re-review of the fixes.

## Failed Reviewers

None.
