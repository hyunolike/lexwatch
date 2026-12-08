1. **과거 원문끼리 충돌해도 잘못된 출처로 초안이 저장됨** — ADDRESSED. 같은 정규 ID로 묶은 기존 행, 고정 입력, 새 응답의 원문 해시를 비교한다. 출처 해시가 없는 구계약 원문에는 전체 본문을 정규화한 해시를 사용한다. 충돌은 선택 근거와 초안 저장 전에 `EVIDENCE_CONFLICT`로 보류되므로 `analysis`가 없는 응답에도 적용된다. 실행 행 잠금 아래 두 번째 그룹이 먼저 저장된 근거를 읽는다. 구계약의 다른 본문은 보류하고 같은 정규화 본문은 기존 인용 ID로 저장하는 두 사례, 동시 그룹에서 초안 하나만 남기는 두 사례, 기존 검색 목록에 원문을 연결하는 사례가 모두 통과했다. [EvidenceContent.cs](/Users/hyuno/orca/lexwatch/backend/src/LexWatch.Api/Ai/EvidenceContent.cs:140), [AnalyzeStep.cs](/Users/hyuno/orca/lexwatch/backend/src/LexWatch.Api/Workflow/Steps/AnalyzeStep.cs:168), [WorkflowWorker.cs](/Users/hyuno/orca/lexwatch/backend/src/LexWatch.Api/Workflow/WorkflowWorker.cs:104), [AnalysisSnapshotTests.cs](/Users/hyuno/orca/lexwatch/backend/tests/LexWatch.Tests/AnalysisSnapshotTests.cs:52), [동시 그룹 사례](/Users/hyuno/orca/lexwatch/backend/tests/LexWatch.Tests/AnalysisSnapshotTests.cs:224), [검색 목록 사례](/Users/hyuno/orca/lexwatch/backend/tests/LexWatch.Tests/ReviewEndpointTests.cs:78)
2. **뷰어 URL의 인증정보가 저장되고 검토 API에 노출됨** — ADDRESSED. 법제처의 호스트와 지원 경로를 확인하고 디코딩한 쿼리에서 공개 대상, 숫자 ID 또는 MST, 지원 출력 형식으로 URL을 다시 만든다. `serviceKey`, ID에 인코딩된 추가 쿼리, fragment는 저장 전에 보류한다. 기존 행과 provenance를 읽을 때도 같은 검사를 적용한다. 저장 테스트는 정상 `target`/`ID`/`type`과 법령 일련번호 링크를 유지하고, HTTP 통합 테스트는 합성 키가 `SourceUrl`, `ProvenanceJson`, 검토 상세 응답에 없음을 확인했다. [EvidenceContent.cs](/Users/hyuno/orca/lexwatch/backend/src/LexWatch.Api/Ai/EvidenceContent.cs:88), [기존 행 읽기](/Users/hyuno/orca/lexwatch/backend/src/LexWatch.Api/Ai/EvidenceContent.cs:36), [AnalyzeStep.cs](/Users/hyuno/orca/lexwatch/backend/src/LexWatch.Api/Workflow/Steps/AnalyzeStep.cs:192), [ReviewEndpoints.cs](/Users/hyuno/orca/lexwatch/backend/src/LexWatch.Api/Reviews/ReviewEndpoints.cs:96), [저장 테스트](/Users/hyuno/orca/lexwatch/backend/tests/LexWatch.Tests/AnalysisSnapshotTests.cs:144), [HTTP 테스트](/Users/hyuno/orca/lexwatch/backend/tests/LexWatch.Tests/ReviewEndpointTests.cs:56), [법제처 신구법 본문 조회 가이드](https://open.law.go.kr/LSO/openApi/guideResult.do?htmlName=oldAndNewInfoGuide)

### New Breakage in the Fix Diff

None. 저장소의 법령·신구조문·판례·행정규칙 원문 링크 생산자는 지원하는 일련번호 또는 법령 ID 경로를 사용한다. [EvidenceContent.cs](/Users/hyuno/orca/lexwatch/backend/src/LexWatch.Api/Ai/EvidenceContent.cs:66), [tools.py](/Users/hyuno/orca/lexwatch/ai/app/agent/tools.py:65), [lawapi.py](/Users/hyuno/orca/lexwatch/ai/app/lawapi.py:192)

### Out-of-Scope Observations

None.

### Verdict

**Fix round** — All findings addressed, no new Critical/Important breakage. 기준 `43ed531`에서 6개 실패, 7개 통과를 확인했다. `e209a8d`의 전체 백엔드 결과는 367개 통과, 실패 및 생략 0개다. 기존 TRX를 직접 읽었으며 이번 검토에서 테스트를 다시 실행하지 않았다. [RED TRX](/private/tmp/lexwatch-task-5-tests/task5-fix1-red.trx), [GREEN TRX](/private/tmp/lexwatch-task-5-tests/task5-fix1-green.trx)
