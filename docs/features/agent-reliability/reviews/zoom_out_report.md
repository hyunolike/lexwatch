# Stage 5: Initial Zoom Out Review

Date: 2026-12-08. Mode: uninterrupted. Target: `../design.md`, full file. Fresh native reviewers used `fork_turns: none`; instruction-file isolation remains unverified. Both reviewers confirmed reading their actual persona and selected local baseline; zoom-out also confirmed its required standard. No network, memory, writes, builds, or nested reviewers were used by reviewers.

## Zoom-out reviewer

### S5-Z1 — Major — Validated additional passages disappear at the business boundary

Scope: design lines 73–75, 89–96, 145, 170–172. Same-source excerpts accumulate in graph-only `passages`, but the response and business persistence contract does not carry them. `AnalyzeStep.cs:48–55` skips already known evidence IDs; `ReviewEndpoints.cs:72–98` reads business evidence. A quote available only in a second excerpt could validate a memo that the lawyer cannot substantiate from displayed evidence. Reuse Evidence and ProvenanceJson to carry every used excerpt through response, persistence, critic input and review API. Add a round-trip acceptance case where the quote exists only in the second excerpt.

### S5-Z2 — Major — Actual provider retries bypass the proposed accounting boundary

Scope: design lines 23, 143, 155–160; plan Task 4. The plan changes failover.py but `nim.py:147–177` retries individual HTTP posts internally. Reserving at LLMProvider.chat counts several physical attempts as one and loses failed-attempt usage. Put request-scoped reservation/observation hooks immediately around each actual provider HTTP send; graph nodes count logical model calls. Include nim.py in the scope and test internal 429 retry followed by failover against exact send counts. Unknown failed-attempt token usage must remain unknown.

The reviewer verified reuse through actual code searches in Python tools, loop, LawApi, chat, schemas, providers and critique, and .NET analysis, fetch, mapping, gateway, retry, worker and review code. No Blocker or Nit reported.

## Inventive-catalyst reviewer

No false compromise detected

Reading confirmed: inventive_catalyst.md, full design, spec, plan, research, root README, Python loop/tools/providers/FastAPI, and .NET AnalyzeStep/WorkflowWorker/RetryPolicy. No advisory findings.

## Failed Reviewers

None.
