### Spec Compliance

- ❌ 수정 필요. `docs/deploy.md:167`의 AI 선배포 절차를 기본 CI 배포로는 보장할 수 없다. 아래 Important 항목에 배포 코드와의 차이를 기록했다.
- `web/src/lib/api.ts:60`과 `web/src/app/reviews/[id]/EvidencePanel.tsx:67`·`:74`·`:88`은 선택 구절을 기존 발췌와 링크 사이에 추가한다. 브라우저의 기본 `details`와 한글 라벨을 사용하며 구절이 없는 응답에서도 패널이 동작한다.
- `README.md:196`·`:198`과 `ai/README.md:7`·`:26`은 기본 모드, 분석과 승인 책임, 채팅 비영속성과 인용 교정을 설명한다. 과거 프레임워크 선택 이유의 기록 여부와 현재 코드에서 읽을 수 있는 근거를 구분했다. 국내외 조사 기록은 `docs/features/agent-reliability/research.md:7`과 `:14`에 있다.
- `docs/deploy.md:142`·`:150`·`:162`·`:173`·`:177`에는 명시적 초기화와 정리, DDL 및 DML 역할, 세션 연결과 풀 한도, 롤백 시 보존 대상이 있다. Task 6 변경은 운영 설정과 기존 출처 계약을 건드리지 않았다.
- `eval/results/agent_contract_2026-12-08.json:2`와 `docs/features/agent-reliability/tasks.md:50`·`:56`·`:58`은 스크립트 계약과 모델 평가를 구분한다. 패치에서 JSON을 읽고 입력 파일 SHA-256, 결과 40개 ID와 분류, 법령/MST 기준 세트 분리, 사례별 불리언 집계, 두 코드 SHA를 확인했다. 개발·보류 각각 10/20에서 20/20, 개발자 작성 후보 호출 수 48에서 60이며 모델 정확도는 null이다. 기존 크리틱과 검색 평가 파일 변경은 없다.
- ⚠️ `docs/features/agent-reliability/tasks.md:11`에 과거 EGM 9단계 FAIL이 남아 있다. 새로운 전체 브랜치 검토와 `reviews/`의 최종 기록은 이번 Task 6 검토 다음에 진행하는 단계다. 운영 Supabase 권한과 세션 연결, Render 리소스와 최초 응답 시간, 실제 법제처 상세 조회와 모델 평가는 `docs/deploy.md:187`에 미측정으로 명시됐다.

### Strengths

- `web/src/lib/evidencePassages.test.tsx:29`·`:45`·`:57`은 실제 패널을 렌더링해 240자 발췌에 없는 인용이 라벨이 붙은 접힘 영역에 포함되는지, HTML 표기가 문자로 출력되는지, 이전 응답의 발췌와 출처 링크가 유지되는지 확인한다. `EvidencePanel.tsx:75`·`:81`은 근거 선택이 바뀔 때 접힘 상태를 재설정하고 본문 해시를 구절 키로 사용한다. RED/GREEN과 타입 오류 수정은 `.superpowers/sdd/plan/task-6-report.md:14`에 기록됐다.
- 응답 필드 불일치 가능성을 확인했다. `backend/src/LexWatch.Api/Reviews/ReviewEndpoints.cs:96`이 내보내는 `passages`의 세 필드는 `backend/src/LexWatch.Api/Ai/AiClient.g.cs:1275`·`:1280`·`:1284`의 직렬화 이름과 일치한다. `backend/src/LexWatch.Api/Ai/EvidenceContent.cs:177`에서 합칠 때 본문 해시로 중복을 제거한다.
- 런북과 초기화·재개 구현의 불일치 가능성을 확인했다. `ai/app/agent/admin.py:14`·`:30`·`:52`는 환경 DSN과 명시적 명령을 사용하고, `ai/app/agent/checkpoints.py:13`·`:55`·`:60`·`:75`는 스키마 검색 경로, 최대 2개 풀 연결, 별도 세션 잠금, 24시간 한도를 확인해 준다. `ai/app/agent/runtime.py:32`·`:126`·`:150`과 `ai/app/agent/loop.py:145`에 보이는 기본 경로와 저장소 오류 처리는 런북과 일치한다. 채팅의 전체 답변 교정과 인용 없는 답변 거부는 `ai/app/review_chat.py:239`에 있다.
- `docs/features/agent-reliability/tasks.md:35`~`:46`과 `.superpowers/sdd/plan/task-6-report.md:30`~`:39`의 기존 증거를 검토했다. AI 230개(실제 PostgreSQL 26개 포함), .NET 367개, 웹 367개와 CSS 13개, 계약·EF 모델·웹 빌드 및 Docker 이미지 세 종과 오프라인 AI 스모크가 기록됐다. 리뷰는 패치를 구간별로 읽고 평가 결과물을 대조했다. 테스트 재실행은 없었다.

### Issues

#### Critical (Must Fix)

- 없음.

#### Important (Should Fix)

- `docs/deploy.md:166`·`:167`은 DB 준비 뒤 새 AI를 `legacy`로 먼저 배포하고 그 뒤 API/워커를 배포하라고 한다. 같은 런북의 `:73`·`:78`이 안내하는 기본 경로에서 `.github/workflows/ci.yml:141`·`:148`·`:156`의 API와 AI 배포는 서비스별 동시성 그룹을 쓰는 병렬 매트릭스다. 기존 요청 필드에 선택 필드를 추가했고 분석 메타데이터도 선택이므로, 혼합 버전에서 기본 `legacy` 요청과 응답은 전송 형식상 호환될 수 있다. `ai/app/agent/loop.py:34`, `backend/src/LexWatch.Api/Ai/AiClient.g.cs:987`. 새 API가 먼저 기동하면 옛 AI가 검증한 결과를 받을 수 있으며, 새 API도 응답에 없던 구절 검증 메타데이터를 복원할 수 없다. `backend/src/LexWatch.Api/Workflow/Steps/AnalyzeStep.cs:182`. 런북에 병렬 기본 배포와 기존 수동 AI 선배포의 관계를 적는다. 신규 동작이 필요한 실분석과 그래프 활성화 전, Render 배포 기록에서 두 서비스 모두 대상 커밋인지 확인하고 nullable 마이그레이션, 새 API를 거친 재시도의 고정 입력, 추가 구절의 저장과 화면 표시를 확인한다. CI에서 AI의 `/health` 200만으로는 이 조건을 확인할 수 없다. `.github/workflows/ci.yml:182`.

#### Minor (Nice to Have)

- `docs/features/agent-reliability/tasks.md:37`·`:43`의 로컬 재검증은 각 시스템의 임시 설정과 스모크 스크립트에 의존한다. 버려지는 경로와 이미지 ID는 당시 결과를 식별할 수 있지만 다음 작업자가 설정을 다시 만드는 방법은 남아 있지 않다. 비밀값 없이 `LEXWATCH_TEST_DATABASE`를 주입하는 방법과 스모크에서 사용하는 요청 구성 경로를 적으면 명령을 다시 실행할 수 있다. `.superpowers/sdd/plan/task-6-report.md:31`·`:37`, `backend/tests/LexWatch.Tests/PostgresFixture.cs:16`.
- 검증 로그에 Vite 차기 기본 설정 경고, EF 10.0.3 도구와 10.0.4 런타임 차이 안내, AI 이미지의 시스템 UID 범위 안내가 있었다. Vite 경고는 기준선에도 있고 EF와 UID는 이번 변경에서 생긴 회귀 증거가 없다. `.superpowers/sdd/plan/web-baseline.log:5`, `.superpowers/sdd/plan/task-6-report.md:15`·`:33`·`:36`, `ai/Dockerfile:10`.

### Assessment

- **Task quality** — Needs fixes. 원문 표시, API 응답 계약, 오프라인 결과는 명세에 맞는다. 운영 런북이 안내하는 기본 배포 흐름에서는 중요한 초기 전환 순서를 보장할 수 없다.
- **Severity counts** — Critical 0, Important 1, Minor 2.
