# Agent Reliability Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Native Tasks 1–2 used superpowers:executing-plans; remaining tasks use superpowers:subagent-driven-development with one implementer at a time and independent task reviews. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 실제 원문과 버전을 확인한 초안을 만들고 중단된 Python 분석을 영속 상태에서 재개한다.

**Architecture:** .NET이 업무 상태와 승인을 소유한다. Python의 분석 내부를 LangGraph 노드로 나누고 PostgreSQL 체크포인트와 호출 예산 장부를 사용한다. 채팅은 저장하지 않는다.

**Tech Stack:** Python 3.12, FastAPI, Pydantic, httpx, LangGraph, psycopg, PostgreSQL, .NET 10, EF Core.

**Selected dependency versions:** `langgraph==1.2.25`, `langgraph-checkpoint-postgres==3.2.1`. Parent-worker official PyPI metadata lookup on 2026-12-08 established package publication and Python >=3.10 declarations; actual installation, transitive psycopg lock and Python 3.12 adapter compatibility remain implementation preflight checks, not completed evidence. Do not silently substitute a different graph/checkpointer version.

**Spec:** [명세](spec.md), [승인된 설계](design.md).

## Global Constraints

- Python HTTP 시도 120초, .NET 분석 대기 130초, 누적 예약 실행 시간 360초.
- 도구 명령 최대 8회, 외부 자료 조회 최대 12회, 모델 논리 호출 최대 6회, 공급자 시도 최대 12회, 보완 최대 1회.
- 재개 유효기간 24시간, 상태 최대 1 MiB, 보존 7일.
- 키 없는 실행, 기존 근거 ID와 공급자 어댑터, 크리틱과 승인 정책을 보존한다.
- checkpoint에는 공개 분석 자료만 저장한다. 채팅 원문·API 키·OC를 기록하지 않는다.
- 이 계획과 구현은 사용자에게 승인받았다. 작업 사이 확인 없이 진행하고 운영 배포·자격증명 변경은 하지 않는다.

## Approved Review Clarifications

- `Evidence.passages` is an optional array (default empty) of `{text, body_sha256, source_sha256}`. Deduplicate by normalized text hash; at most two passages of 4,000 characters each per normalized evidence ID. Preserve all used quotes within this bound or return a hold. Return passages for existing IDs in `new_evidence` as well as new IDs; .NET merges same-source passages into version-1 `ProvenanceJson` without changing stored `Body` or `ChangeMarksJson`. Added passages must round-trip through generated contracts, business persistence, deterministic/model critics, approval recheck, chat mapping and review response `passages`. Use one shared evidence-text reader, with legacy Body as the fallback. Keep legacy IDs and historical provenance unchanged.
- In the final worker-owned result transaction, lock the WorkflowRun row, verify the existing StepRun ownership fence, then reconcile evidence. Compare normalized IDs against all existing run evidence, including entries omitted from the selected snapshot and entries another group inserted after it. Known source version/hash disagreement prevents memo creation and persists `EVIDENCE_CONFLICT` with the safe reason. Do not silently skip an existing ID. All analysis evidence writers use this same lock order.
- Add request-scoped optional hooks to the existing NIM common HTTP adapter. Reserve one durable provider-attempt slot immediately before every `client.post`, including internal retries; observe safe status, elapsed time and available usage immediately afterward. Failover shares this context, and graph nodes separately reserve logical model slots. Persist no exception body, request URL query, header or credentials; failed token usage is null when unknown. A ledger failure aborts further sends. No hook is required for legacy/chat calls.
- Server deployment constant `GRAPH_VERSION` selects the graph namespace. Request `graph_version` is a snapshot hint and cannot select old code. Fingerprint business request fields excluding `analysis_id`, `input_fingerprint`, `graph_version`; preserve ordered evidence. An updated server restarts in its namespace while retaining the analysis-ID ledger's creation time, consumed budgets and repair count.
- The runtime ledger has a monotonically increasing owner `generation`. After acquiring the dedicated session advisory lock, increment generation atomically. Budget reservations, checkpoint writes and terminal-result writes must check generation under the ledger row lock in the SAME transaction and connection as their write. Lock connection loss cancels execution and returns `ANALYSIS_LOCK_LOST`; do not reconnect under the old token. Reject late results and stale saves. The chosen checkpointer adapter must support this guarded transaction boundary; a preflight that cannot establish it blocks graph activation rather than weakening the guarantee.
- PostgreSQL persistence tests use explicit isolated `AGENT_TEST_DSN`, separate from production `AGENT_CHECKPOINT_DSN`. CI provisions a PostgreSQL service and must fail if that DSN is absent. Local tests may use a dedicated temporary database created on an available local PostgreSQL server when Testcontainers cannot reach a compatible Docker API; the same process-kill/restart tests still run. Do not repurpose production databases or call a skipped test verified.
- For .NET local integration tests, modify `backend/tests/LexWatch.Tests/PostgresFixture.cs` to accept optional `LEXWATCH_TEST_DATABASE` only when the parsed host is loopback and the database matches `lexwatch_*_test`; reject unsafe overrides before connecting. Keep Testcontainers as the default in CI and when no override is supplied. Add fixture validation tests in `backend/tests/LexWatch.Tests/TestDatabaseSafetyTests.cs`. Never persist a live DSN in tracked documentation.

## Review Focus

- 같은 조문의 긴 본문과 다른 발췌가 충돌로 잘못 처리되는 경우: 원문 해시와 구절 해시를 구분한다(Task 2).
- 네트워크 단절과 HTTP 200 오류 본문: 본문을 확보한 것으로 간주하지 않는다(Task 2).
- 유효 인용과 가짜 인용이 섞인 자연스러운 답: 일부 인용 삭제 후 그대로 내보내지 않는다(Task 3).
- 외부 요청 성공 직후 프로세스 종료: 저장 전 결과는 중복될 수 있지만 예산 슬롯은 새로 생기지 않는다(Task 4).
- 체크포인트 결과 반환 후 업무 DB 저장 실패: 재개 결과를 재사용하고 최신 워커 시도만 반영한다(Task 5).

---

### Task 1: 기준선과 평가 계약

**Files:** `eval/agent_cases.jsonl`, `scripts/eval_agent.py`, `ai/tests/test_agent_eval.py`, `docs/features/agent-reliability/tasks.md`.

**Interfaces:** 평가 JSONL은 `id`, `split`, `law_id`, `mst`, `category`, `input`, `expected`를 갖는다. `evaluate_case(case, result) -> dict`는 원문 여부, 인용 ID, quote 존재, 보류 상태를 결정적으로 측정한다. 모델 정확도를 대신 판정하지 않는다.

- [x] Step 1: 최소 40건, 개발·보류 그룹 분리와 JSON 형식을 검사하는 테스트를 작성한다. 원문 없음, 혼합 인용, 버전 충돌, 예외와 근거 부족을 포함한다.
- [x] Step 2: `cd ai && uv run pytest tests/test_agent_eval.py -q`의 실패를 확인한다.
- [x] Step 3: 실제 녹화 자료에 근거한 사례와 합성 오류 사례를 구분해 작성하고 오프라인 채점기와 결과 CLI를 구현한다. 기존 20건/36질의는 보존한다.
- [x] Step 4: 해당 테스트와 기존 AI 전체를 실행한다. 기준선 JSON에 코드 SHA, 공급자, 모델, 데이터 지문과 실호출 여부를 기록한다.
- [x] Step 5: 관련 파일만 커밋한다. `test: 에이전트 근거 검증 기준선과 평가 사례`.

### Task 2: 원문 확보와 출처 계약

**Files:** `ai/app/lawapi.py`, `ai/app/schemas.py`, `ai/app/agent/tools.py`, 신규 `ai/app/agent/evidence.py`, `ai/tests/test_source_evidence.py`, 기존 `ai/tests/test_agent.py`, `fixtures/lawapi/`의 상세 응답 fixture, `fixtures/retrieval/provenance_golden.json`.

**Interfaces:** `Evidence`는 설계의 nullable 출처 필드를 추가한다. `LawApi.precedent(id: str) -> dict[str, str]`, `LawApi.administrative_rule(id: str) -> dict[str, str]`가 정규화 원문을 반환한다. `normalize_source(text: str) -> str`, `source_digest(text: str) -> str`를 공용 규칙으로 사용한다. 기존 `Tools.run(name, args) -> list[Evidence]` 계약은 유지한다.

- [x] Step 1: 목록 성공/상세 실패, 빈 원문, 실제 판시사항·부칙, HTML 스크립트 제외, OC 없는 주소, MST 사용, 동일 원문 다른 구절과 실제 충돌의 테스트를 작성한다.
- [x] Step 2: `cd ai && uv run pytest tests/test_source_evidence.py -q`에서 실패를 확인한다.
- [x] Step 3: 상세 API 파서와 상위 최대 2건 조회, 출처 메타데이터, 인용 가능한 본문 구분을 구현한다. 모든 외부 요청에 runtime 예산 hook을 연결할 수 있게 `LawApi`의 요청 전 callback을 제공한다.
- [x] Step 4: 새 테스트, 기존 법제처 녹화와 agent 테스트를 실행한다. 동일 조문 ID는 기존 한글 조문 형식으로 맞춘다.
- [x] Step 5: 관련 파일만 커밋한다. `feat(ai): 검색한 판례와 행정규칙의 원문을 확보한다`.

### Task 3: 버전 전달과 인용·문장 검증

**Files:** `ai/app/agent/loop.py`, 신규 `ai/app/agent/validation.py`, `ai/app/review_chat.py`, `ai/tests/test_agent_validation.py`, `ai/tests/test_review_chat.py`.

**Interfaces:** `validate_citations(memo, evidence) -> list[str]`, `verify_memo(memo, evidence, llm, deadline) -> list[SupportCheck]`. `SupportCheck`는 문장 번호·verdict·근거 ID·quote·사유다. `ReviewChatRequest.law: LawSummary | None`를 추가한다. legacy `analyze` 진입점은 유지한다.

- [x] Step 1: 교정 후에도 없는 인용을 반환하는 분석, 혼합 인용 채팅, 없는 quote, 목록 인용, uncertain·잘린 근거, 채팅 MST 전달을 테스트한다.
- [x] Step 2: 새 테스트를 실행하고 기존 기대 동작과 충돌하는 테스트는 명세 AR-05에 맞게 갱신한 뒤 실패를 확인한다.
- [x] Step 3: 결정적 인용 게이트와 제한된 구조화 근거 대조를 구현한다. 채팅의 전체 답변 교정은 기존 36초 안에서 한 번까지다.
- [x] Step 4: `cd ai && uv run pytest tests/test_agent_validation.py tests/test_agent.py tests/test_review_chat.py -q`를 통과시킨다.
- [x] Step 5: 관련 파일만 커밋한다. `fix(ai): 근거 밖 인용과 확인되지 않은 주장을 차단한다`.

### Task 4: LangGraph와 영속 분석 실행

**Files:** 신규 `ai/app/agent/graph.py`, `ai/app/agent/runtime.py`, `ai/app/agent/budget.py`, `ai/app/agent/checkpoints.py`, `ai/app/agent/admin.py`, `ai/app/agent/loop.py`, `ai/app/providers/llm/failover.py`, `ai/app/main.py`, `ai/app/errors.py`, `ai/pyproject.toml`, `ai/uv.lock`, `ai/tests/test_agent_graph.py`, `ai/tests/test_agent_persistence.py`, `.env.example`, `docker-compose.yml`, `render.yaml`, `.github/workflows/ci.yml`.

**Interfaces:** `run_analysis(req: AnalyzeRequest, llm: LLMProvider | None = None) -> AnalyzeResponse` is the graph entry; `analyze` dispatches by `AGENT_RUNTIME`. `analysis_id`, `input_fingerprint`, `graph_version` are optional in legacy and required in graph mode. `RuntimeError` variants map to safe 409/503 responses. `AnalysisBudget` reserves tools/HTTP/model/provider slots durably before invocation.

- [x] Step 1: Write tests: completed model/tool nodes are reused, source failures keep budget, partial 120s timeout gives resumable 503, cumulative exhaustion gives terminal hold, same ID different input gives 409, duplicate requests give busy, graph version changes do not deserialize old state, keyless needs no DB.
- [x] Step 2: Run `cd ai && uv run pytest tests/test_agent_graph.py -q`; confirm failures before implementation.
- [x] Step 3: Implement discrete StateGraph nodes using the existing providers, bounded repair and support validation. Use PostgreSQL checkpointer, a separate runtime ledger keyed by analysis ID, session advisory lock and at most two pooled checkpoint connections. Capture usage at each provider attempt without persisting credentials.
- [x] Step 4: Preserve existing HTTP request authentication. Open and close the checkpointer connection in FastAPI lifespan; add explicit admin initialization/prune commands and configuration. Legacy stays the default. CI uses a PostgreSQL service for persistence tests; local tests use an explicit temporary DB DSN.
- [x] Step 5: Run real PostgreSQL tests including a child-process exit/restart. A persistence test may be skipped when no DSN exists locally, but CI must require it. Do not label skipped persistence as verified.
- [x] Step 6: Commit task files. `feat(ai): LangGraph 분석을 영속 체크포인트에서 재개한다`.

**Additional exact scope from review:** Modify `ai/app/providers/llm/nim.py`, `ai/app/providers/llm/base.py`, `ai/tests/test_failover.py`, `ai/tests/test_nim.py`. `ai/app/agent/validation.py` permits graph callers to propagate timeouts so an interrupted verifier can resume; legacy/chat remain compatible. Logical-model reservations are performed by graph nodes. Test a provider's internal 429 retries followed by failover and assert durable attempt count equals physical sends, with safe unknown usage on failures. Kill only the lock session, acquire a newer generation in a second request, then assert the old request cannot save a checkpoint, reserve another slot or publish its late result. Test frozen v1 input on a v2 deployment without old checkpoint deserialization or budget/repair reset.

### Task 5: .NET의 고정 입력과 근거 보존

**Files:** `backend/src/LexWatch.Api/Workflow/Steps/AnalyzeStep.cs`, `FetchArticlesStep.cs`, `backend/src/LexWatch.Api/Ai/AiMapping.cs`, generated `AiClient.g.cs`, `ai/openapi.json`, `backend/src/LexWatch.Api/Data/Entities/Entities.cs`, EF migration and snapshot, `backend/src/LexWatch.Api/Reviews/ReviewEndpoints.cs`, `backend/tests/LexWatch.Tests/AnalyzeStepTests.cs`, `AnalyzeRetrievalTests.cs`, `ReviewEndpointTests.cs`, 신규 `AnalysisSnapshotTests.cs`.

**Interfaces:** Store provenance in nullable `Evidence.ProvenanceJson`; reuse SourceUrl/FetchedAt. Freeze the request in StepRun.InputJson under `(Running, Attempt)` ownership before HTTP. `analysis_id` is StepRun.Id, automatic retry reuses the snapshot; admin retry creates a new step. Persist hold reasons in GroupReview.Reason and stage summary.

- [x] Step 1: Add tests proving retry does not rerun retrieval or change input, a superseded attempt cannot freeze/commit, hold reasons survive, new provenance round trips, chat carries LawChange.Mst, legacy response fields still read.
- [x] Step 2: Generate AI contract and compile; verify the behavioral tests fail before production changes.
- [x] Step 3: Implement nullable metadata migration, mapping and snapshot creation in a short owned transaction; call HTTP outside it. Preserve the worker's final ownership fence. Do not change approval policy.
- [x] Step 4: Run focused backend tests, generated-client drift check and full backend tests. If the local Docker engine cannot run Testcontainers, record the environment failure and use supported CI rather than reporting success.
- [x] Step 5: Commit related files. `feat(api): 분석 입력과 근거 버전을 고정하고 재개 요청을 연결한다`.

**Additional exact scope from review:** Modify `backend/src/LexWatch.Api/Data/LexWatchDb.cs` for nullable JSON metadata mapping, `backend/src/LexWatch.Api/Workflow/Steps/CriticSteps.cs`, `backend/src/LexWatch.Api/Critic/DraftRecheck.cs`, `backend/tests/LexWatch.Tests/AiMappingTests.cs`, `backend/tests/LexWatch.Tests/CriticTests.cs`. Create `backend/src/LexWatch.Api/Ai/EvidenceContent.cs` for shared Body-plus-provenance reading. The existing `AiMapping.cs` and `ReviewEndpoints.cs` also use it. Test a final quote found only in the second passage through persistence, both critics/recheck and the review API. Test conflicting evidence omitted from the snapshot and concurrent groups inserting the same normalized ID; a conflicting memo must never be stored. Reuse the worker ownership fence and add the run-row lock inside its final result transaction; this additionally permits modifying `backend/src/LexWatch.Api/Workflow/WorkflowWorker.cs` and focused `backend/tests/LexWatch.Tests/WorkflowWorkerTests.cs`.

**Selected-source snapshot clarification:** `ProvenanceJson` version1 may store the complete selected Evidence acquisition including its bounded body and metadata, not just hashes. Preserve original Entity.Body/marks/fetched-at. A shared reader supplies the selected original text and its matching MST/hash to AI mapping, critics and review, rather than attaching a selected MST to unversioned Entity.Body. On a legacy substantive body without version metadata, require its full normalized hash to match the pinned incoming source before adding verified context; otherwise hold. A known legacy search listing is discovery, not an original-body conflict, and can gain a selected original snapshot while retaining original raw Body. Compare against prior selected observations under the owned transaction so two groups cannot silently change the selected source/version. This closes Task3 review Important3 and must be tested end-to-end.

**Task5 generated migration paths:** `backend/src/LexWatch.Api/Data/Migrations/20261208033625_EvidenceProvenance.cs`, `20261208033625_EvidenceProvenance.Designer.cs`, and `LexWatchDbModelSnapshot.cs` (the latter two in the same directory). The generated migration adds only nullable JSONB `Evidence.ProvenanceJson`.

**Task5 integration scope clarification:** `backend/src/LexWatch.Api/Runs/RunEndpoints.cs` and `backend/tests/LexWatch.Tests/RunEndpointTests.cs` clear an old analysis snapshot when an administrator creates a new analyze StepRun while preserving other step inputs. `ai/app/critique/judge.py`, `ai/app/critique/rules.py`, and `ai/tests/test_critique.py` use the existing shared evidence-text reader for additional passages; forwarding passages without reading them in the model critic does not complete AR-06/14.

### Task 6: 전체 검증과 런북

**Files:** `README.md`, `ai/README.md`, `docs/deploy.md`, `docs/features/agent-reliability/tasks.md`, `eval/results/agent_*.json`, `docs/features/agent-reliability/reviews/`.

**Builder integration clarification:** Modify `web/src/lib/api.ts` and `web/src/app/reviews/[id]/EvidencePanel.tsx`; create `web/src/lib/evidencePassages.test.tsx`. The review API's optional passages must be visible as original text in the existing evidence panel, not only available in JSON. Render text through React, retain the existing excerpt and link, and use a labelled disclosure for extra passages. Write a failing render test for a quote absent from the old 240-character excerpt, then pass it. No navigation or visual-system redesign. Read `web/AGENTS.md` and bundled Next.js docs before editing.

**Interfaces:** Keep offline evaluation and live-model evaluation explicitly separate. Document `AGENT_RUNTIME`, `AGENT_CHECKPOINT_DSN`, init/prune commands, schema ownership and session pooling constraint, activation and rollback order.

- [x] Step 1: Run AI whole suite with persistence DSN, backend suite, contract drift and relevant Docker build. Run existing web checks if client-visible contracts changed.
- [x] Step 2: Execute the offline 40-case evaluation and save exact results. Live-model metrics remain not measured unless actually executed with a suitable key and budget.
- [x] Step 3: Obtain a fresh whole-branch code review. Fix critical/important findings once, with failing then passing regression tests, and record residual limitations.
- [x] Step 4: Update the runbook and tasks with exact commands/results, skipped checks and next operational activation step. Do not deploy or alter production credentials.
- [x] Step 5: Commit documentation and validation evidence. `docs: 에이전트 복구 검증과 운영 전환 절차를 기록한다`.

## Self-review

AR-01~04 → Task 2/5; AR-05~07 → Task 3/4; AR-08~12 → Task 4/5; AR-13 → Task 4; AR-14 → Task 2~6; AR-15 → Task 1/6; AR-16 → Task 4~6. Interfaces share the same Evidence, AnalyzeRequest and response contracts. User approval permits continuous execution; routine implementation choices are recorded in the execution ledger.

## Readiness dispositions (2026-12-08)

The historical Stage9 FAIL remains in the review report. Before implementation the builder settles its six mechanical gaps as follows; actual code/tests must still establish them.

1. Fingerprint: typed business request including null/default fields; recursively sorted ASCII property names; JSON without whitespace, ASCII encoding of strings with lowercase UTF-16 `\\uXXXX`; date-only values `YYYY-MM-DD`; fetched-at timestamps UTC milliseconds `yyyy-MM-ddTHH:mm:ss.fffZ`; SHA256 of UTF8 bytes; exclude analysis_id/input_fingerprint/graph_version. Cross-language vectors live in `fixtures/retrieval/provenance_golden.json`.
2. Ledger: `agent_runtime.analyses(analysis_id text primary key, input_hash text, created_at timestamptz, generation bigint, consumed_ms integer, tools integer, http integer, models integer, providers integer, repairs integer, events jsonb, result jsonb)`. Checkpoint tables are managed by the pinned library under the same schema; runtime writes check owner generation inside their transaction. Result is scoped by server graph version, budgets by analysis ID. `SupportCheck` and `AnalysisInfo` are Pydantic types exported by OpenAPI; usage is a typed list of safe metadata events, unknown token counts are null.
3. Deferred apply: `StepResult.Deferred(Func<CancellationToken,Task<StepResult>> Apply)` carries the successful AI response without staging DB mutations. Worker begins its result transaction, locks WorkflowRun then verifies StepRun ownership, then invokes Apply to reconcile against all stored evidence and allocate the next draft version. `AiSeed.ExecuteAsync` exercises the same deferred-apply boundary for integration tests.
4. Contract drift: regenerate OpenAPI and C# after every schema-changing task before committing; include both generated files in that task's commit, not only Task5.
5. Evaluation: each case contains a business request, a deterministic scripted candidate and expected status/allowed evidence/required quote. The offline CLI executes production validation or a scripted legacy analyze path, explicitly labels results `scripted_contract` rather than live-model accuracy, and emits per-case booleans. Cases identify source fixture and synthetic transformations; group split is by law/MST. Exact result files: `eval/results/agent_baseline_2026-12-08.json` and `eval/results/agent_contract_2026-12-08.json`.
6. File scope: paths in task Files lists are repository-relative; shorthand backend filenames resolve under `backend/src/LexWatch.Api/Workflow/Steps/`, tests under `backend/tests/LexWatch.Tests/`. Additions necessary for the contracts are `ai/app/agent/models.py`, `ai/app/agent/hooks.py`, `ai/app/agent/fingerprint.py`, `ai/app/agent/privacy.py`, `ai/tests/test_fingerprint.py`, `backend/tests/LexWatch.Tests/PostgresFixture.cs`, `backend/tests/LexWatch.Tests/AiTestSupport.cs`, `backend/src/LexWatch.Api/Workflow/StepResult.cs`, `backend/src/LexWatch.Api/Ai/AnalysisFingerprint.cs`, `fixtures/lawapi/agent_prec_detail.json`, `fixtures/lawapi/agent_admrul_detail.json`, and `docs/features/agent-reliability/reviews/readiness_dispositions.md`. Generated EF migration paths are recorded in this plan once generated, before commit. Budget tests reside in `ai/tests/test_agent_persistence.py` and exercise durable counters and actual provider sends rather than a separate placeholder test file. Existing review files are preserved; new final code review reports stay in this feature's reviews directory.

## Final review fix scope (2026-12-08)

The independent review of `f871748..746e74f` identified C1 and I1–I8 plus three minor findings. One consolidated fix wave addresses the original AR source, privacy, visibility, context and evaluation contracts. The additional production path is `ai/app/agent/context.py` for shared bounded model context. `backend/src/LexWatch.Api/LawApi/LawApiClient.cs` and `backend/tests/LexWatch.Tests/LawApiClientTests.cs` preserve recorded nested-array legal text and verify source digests. Existing `fixtures/retrieval/provenance_golden.json` carries actual recorded article parity; versioned `eval/results/agent_*_v2_2026-12-08.json` preserve the original v1 artifacts while measuring corrected mechanical checks with explicit evaluator/runtime hashes. Chat remains nonpersistent, workflow authority and approval policy remain unchanged. Final findings, fix evidence and scoped re-review are retained with the completion audit.

## Completion evidence

Code completion: `124b9c7`. The final scoped re-review closed C1, I1–I8 and all three minor findings; the original reports and correction history remain under `reviews/`. Python270 including28 PostgreSQL tests, native.NET371, web368 plus13 CSS tests, type/lint/build, all three rebuilt images, offline keyless smoke and zero generated-contract drift are recorded in tasks.md and the completion audit. The strict v2 evaluator ran the same40 cases on archived f871748 and the corrected app tree:20/40 and40/40. This does not measure live model quality. Production deployment and graph activation were not performed; legacy remains default.
