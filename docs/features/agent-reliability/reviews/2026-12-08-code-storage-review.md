### Spec Compliance

❌ Issues found in the all-run conflict check for legacy evidence and in the exclusion of credentials from persisted viewer URLs. Both are Important. The second-passage requirement itself passes.

- The request snapshots the StepRun identifier, fingerprint, evidence order and retrieval output before the analyze HTTP call. The conditional update requires the owning running attempt. The worker serializes final updates on the run, checks the step attempt, then applies the deferred result and saves. The automatic retry test compares both requests and counts a single embedding call. An admin retry creates a fresh analyze step with an empty input. See `Workflow/Steps/AnalyzeStep.cs:31`, `Workflow/WorkflowWorker.cs:104`, `AnalyzeRetrievalTests.cs:86`, `WorkflowWorkerTests.cs:28`, `AnalysisSnapshotTests.cs:210` and `Runs/RunEndpoints.cs:151`.
- The .NET canonical JSON writer removes all three transport fields, preserves array order and emits sorted properties, UTC milliseconds and lowercase UTF-16 escapes. The shared literal vectors check both bytes represented by the ASCII serialization and final digests. The additive migration adds one nullable JSONB column. See `Ai/AnalysisFingerprint.cs:15`, `AiMappingTests.cs:10`, `Data/Migrations/20261208033625_EvidenceProvenance.cs:11` and `Data/Migrations/LexWatchDbModelSnapshot.cs:424`.
- Task 3 Important 3 is covered. The PostgreSQL integration case uses a legacy listing and an acquired original, with its supporting quote only in passage two. It executes the four real workflow handlers, inspects the outgoing critique payload, reads passage two from the detail API, compares the chat payload, approves with zero findings and checks original Body, FetchedAt and ChangeMarksJson. A separate approval recheck rejects an assertion found only in the old listing. The Python test inspects the model's actual input, and the keyless case tests the transition rule. See `ReviewEndpointTests.cs:56`, `CriticTests.cs:17`, `ai/tests/test_critique.py:96` and `ai/app/critique/rules.py:30`. A missing supporting quote causes a hold without a draft at `AnalysisSnapshotTests.cs:66`.
- Hold reason propagation, safe optional runtime metadata, chat law MST and pre-connection test database validation each have focused coverage. See `AnalysisSnapshotTests.cs:84`, `AnalysisSnapshotTests.cs:137`, `ReviewEndpointTests.cs:661`, `PostgresFixture.cs:15` and `TestDatabaseSafetyTests.cs:5`.
- ⚠️ The Python graph/checkpoint implementation, generated schema/client from Task 4, unchanged chat persistence and approval policy, and Task 6 passage presentation are outside this diff. Root reports zero generated-contract drift and EF model alignment, 358 backend tests with zero skips, and 230 AI tests including PostgreSQL. No suites were rerun for this review. The implementation report notes an EF CLI/runtime patch-version advisory during the model check; final build/test output was clean.

### Strengths

- The stale-owner and concurrent-group tests coordinate workers at a specific boundary. The run-row lock precedes acquisition comparison and draft writes, and failure rolls back deferred writes before retry. `Workflow/WorkflowWorker.cs:89`, `Workflow/WorkflowWorker.cs:104`, `AnalysisSnapshotTests.cs:174`.
- The selected acquisition is read by both mapping and source checks, keeping the raw legacy body available without assigning its contents the selected MST. The conflict tests cover a conflicting database row excluded from retrieval and an incoming pinned acquisition that disagrees with the raw stored body. `Ai/EvidenceContent.cs:35`, `Ai/AiMapping.cs:37`, `Critic/DraftRecheck.cs:27`, `AnalyzeRetrievalTests.cs:72`, `AnalysisSnapshotTests.cs:158`.

### Issues

#### Critical

None.

#### Important

1. **A legacy-to-legacy conflict can still store a memo under the wrong source.** `Ai/EvidenceContent.cs:114` compares explicit versions/hashes, and its full legacy-body check at line 118 requires a pinned observation. In the legacy branch at line 136, a current row without a source hash causes the function to return the current observation regardless of the incoming body. Consider a stored substantive `law:L1:제23조` that says “10일” and a backward-compatible success response adding `law:L1:23` that says “30일”, citing it in a “30일” memo. Both observations have default legacy content level and no source hash. With the optional analysis block absent there is no check at `Workflow/Steps/AnalyzeStep.cs:184`; lines 121–128 store the memo under the stored “10일” citation. A second group returning a different unversioned original for the same normalized ID follows the same path even with correct run locking. Compare full normalized digests for substantive legacy observations sharing an ID and hold on disagreement before draft creation. Preserve the existing discovery-list exception. Add a legacy-response alias test with no analysis block and assert the hold, zero drafts and unchanged evidence.
2. **Viewer URLs can persist credentials.** `Ai/EvidenceContent.cs:81` rejects a finite set of query parameter names while line 86 accepts everything else on any HTTP(S) URI. A query containing a field named `serviceKey` passes with a non-empty value. The accepted URL goes into SourceUrl on insertion and ProvenanceJson on encode at `Workflow/Steps/AnalyzeStep.cs:199` and `Workflow/Steps/AnalyzeStep.cs:208`, then appears in review details at `Reviews/ReviewEndpoints.cs:99`. Scope viewer query parameters to the documented public identifiers for the supported viewer, with parsed/decoded parameter names and values, and reject or discard unexpected query and fragment data before persistence. Extend `AnalysisSnapshotTests.cs:107` with an unrecognized credential-bearing field and assert that the value reaches neither storage nor the review API. Keep the positive case for target, public ID and type.

#### Minor

None.

### Scoped checks

- The diff ended mid-function in `AnalyzeStep.SelectEvidenceAsync` and `FetchArticlesStep.ExecuteAsync`. Their tails confirm that both normal retrieval routes use AiMapping and that original statute and old/new API requests use the LawChange MST. The previous producer of analyze jobs at `Workflow/Steps/IndexArticlesStep.cs:56` enqueues null input, so the old queue format there does not masquerade as a frozen snapshot.
- Focused checks of source identity and checked quotes used the unchanged `ai/app/agent/evidence.py:12`, `ai/app/agent/validation.py:76`, `ai/app/agent/graph.py:224` and precedent acquisition in `ai/app/agent/tools.py:105`. These distinguish historical listing evidence, source hashes and updated response evidence. A separate check of `Runs/RunEndpoints.cs:130` confirms administrative requeue takes the run lock first. Hold mappings were checked against `ai/app/agent/runtime.py:75` and `Ai/AiGateway.cs:73`. No branch-wide review, database operations, new test runs or git mutations were performed.

### Assessment

**Task quality — Needs fixes.** The worker, snapshot, and second-passage integration have direct implementation and regression coverage. Both remaining gaps are reachable with supported response shapes, and the current cases in `AnalysisSnapshotTests.cs:107` and `AnalysisSnapshotTests.cs:174` do not exercise them.
