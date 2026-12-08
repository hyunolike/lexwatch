# README 독자 구성 개편 전 보관본

2026-12-09 독자별 설명 순서를 개편하기 전의 README다. 기준 커밋은 `4779b6f`이며 상대 링크만 보관 위치에 맞췄다. 아래 운영 상태와 측정치는 당시 기록이다. [최신 README](../../README.md) · [개발 및 배포 이력](README.md)

---

<p align="center">
  <img src="../../docs/images/banner.webp" alt="LexWatch: 법령 개정을 지켜보고, 변호사가 확인할 초안과 근거를 준비합니다" width="100%">
</p>

<p align="center">
  <a href="https://lexwatch-web.netlify.app"><b>LexWatch 바로가기</b></a>
  &nbsp;|&nbsp;
  <a href="../../docs/deploy.md">배포 런북</a>
  &nbsp;|&nbsp;
  <a href="../../docs/features/agent-reliability/design.md">에이전트 설계</a>
  &nbsp;|&nbsp;
  <a href="../../docs/history/README.md">개발 및 배포 이력</a>
</p>

LexWatch는 공포된 법령 개정을 수집하고 노동, 개인정보, 금융 실무그룹별 영향 검토 초안을 준비하는 서비스입니다. 초안에 사용한 원문을 연결하고 자동 검사 결과를 표시합니다. 변호사가 근거를 대조해 승인해야 데모 알림함에 안내문이 생깁니다.

무료 서버의 첫 접속은 1분쯤 걸릴 수 있습니다. 로그인 없이 **변호사 / 파트너 / 관리자** 역할을 바꿔 둘러볼 수 있으며, 실제 고객에게 알림을 발송하지 않습니다.

[36초 소개 영상](https://lexwatch-web.netlify.app/intro.mp4) · [시스템 구조](#시스템-구조) · [검토 흐름](#수집에서-사람-승인까지) · [LangGraph 도입 전후](#langgraph-도입-전후) · [로컬 실행](#로컬에서-실행하기)

## 현재 상태

2026-12-08 [PR #46](https://github.com/hyunolike/lexwatch/pull/46)의 고도화 코드를 배포한 뒤, [PR #48](https://github.com/hyunolike/lexwatch/pull/48)에서 운영 세션 풀러 호환성을 보완했습니다. **현재 운영 AI는 LangGraph 모드로 분석합니다.** 실제 재시작 복구, .NET 자동 재시도, legacy 복귀와 재활성화를 확인했습니다. [운영 전환 기록](../../docs/features/agent-reliability/reviews/2026-12-08-production-activation.md)

| 항목 | 확인한 상태 |
|---|---|
| 운영 분석 모드 | `langgraph`. 전용 스키마와 제한된 서비스 역할로 PostgreSQL 체크포인트 사용. `legacy`로 복귀 가능 |
| 원문과 인용 | 판례와 행정규칙의 목록을 본문과 구분하고, 확보한 원문 구절과 출처 정보를 보존 |
| 단계 재시도 | .NET이 `StepRun.Id`, 입력과 지문을 고정. 결과를 저장하기 전에 시도 소유권과 기존 근거를 재확인 |
| DB 변경 | nullable JSONB `Evidence.ProvenanceJson` 마이그레이션 적용 확인 |
| 배포 확인 | AI/API health와 웹 응답 정상. 검토 상세와 근거 팝업의 실제 데이터 로딩 확인 |
| 검증의 경계 | 실제 공급자를 사용한 복구와 자동 재시도는 확인. 법률 정확도 벤치마크, 다중 인스턴스 부하와 장시간 유휴 후 첫 응답은 별도 |

이번 변경 전의 긴 설명과 예전 측정치는 [이전 README 보관본](../../docs/history/README-before-refresh-2026-12-08.md)에 남겼습니다. 변경 순서와 배포 증거는 [개발 및 배포 이력](../../docs/history/README.md)에 모았습니다.

## 무엇을 할 수 있나

| 기능 | 동작 |
|---|---|
| 승인 대기함 | 실무그룹별 초안을 모으고 자동 검사에서 걸린 문장을 먼저 확인 |
| 초안과 근거 대조 | 문장의 인용을 눌러 근거와 신구조문을 열고, 새로 저장된 추가 원문 구절까지 확인 |
| 크리틱 3단 | 인용 ID, 숫자와 날짜, 과잉해석을 차례로 검사. 승인 직전에 수정된 초안으로 1·2단 재검사 |
| 검토 보조 | 민감정보를 가린 질문에 근거를 들어 답변. 질문과 답변 본문은 서버에 저장하지 않음 |
| 사람 승인 | 승인, 수정 후 승인, 반려를 기록. 적발을 확인하고 승인한 초안은 파트너 최종 승인 필요 |
| 실행 이력과 운영 현황 | 단계별 실패와 재시도, 소요 시간, 최종 공급자와 검토 대기 상태 확인 |
| 법안 레이더 | 실무그룹이 지켜보는 법률의 국회 발의 개정안 진행 단계 확인. 공포 전 AI 영향 분석은 수행하지 않음 |

| 승인 대기함 | 초안과 근거를 나란히 확인 |
|---|---|
| ![실무그룹별 승인 대기함](../../docs/screenshots/01-approval-queue.png) | ![초안 상세와 근거 패널](../../docs/screenshots/02-draft-detail.png) |

스크린샷은 기존 화면 기록입니다. 최신 원문 보존 계약은 [에이전트 명세](../../docs/features/agent-reliability/spec.md)에 있습니다. 상세 사용 가이드와 나머지 화면은 [이전 README](../../docs/history/README-before-refresh-2026-12-08.md#3분-사용-가이드)에서 볼 수 있습니다.

## 시스템 구조

![브라우저, Render API와 AI, 업무 DB 및 선택형 체크포인트 저장소의 연결](../../docs/diagrams/system-architecture.svg)

[Mermaid 원본](../../docs/diagrams/system-architecture.mmd)

- **.NET Workflow가 업무 상태의 정본입니다.** 단계 재시도, 초안 저장, 승인과 알림을 맡습니다. 워커는 `FOR UPDATE SKIP LOCKED`로 대기 단계를 가져오며, 오래된 시도의 응답은 저장하지 않습니다.
- **Python은 모델 판단과 읽기 전용 도구를 실행합니다.** 분류, 영향 분석, 크리틱 3단과 검토 보조를 처리합니다. 모델 공급자는 설정된 키에 따라 NVIDIA → Cloudflare → Groq 순서로 구성하고, 키가 없으면 별도 표시된 대체 구현을 사용합니다.
- **업무 DB와 체크포인트의 책임을 나눕니다.** Supabase에는 법령, 근거, 초안과 승인 기록을 저장합니다. 운영 LangGraph는 별도 `agent_runtime` 스키마에 분석 중간 상태와 누적 예산을 저장합니다. 같은 DB 서버를 사용하며 스키마와 역할 권한을 분리했습니다.
- **브라우저가 API를 직접 호출합니다.** Netlify는 Next.js 웹을 제공하고 API와 AI는 Render의 별도 서비스입니다. 잠든 AI는 브라우저가 공개 health 주소로 직접 깨웁니다.

| 구성 | 기술 | 운영 위치 |
|---|---|---|
| 웹 | Next.js 16, React 19, TypeScript, Tailwind CSS 4, Base UI | Netlify |
| 업무 API와 워커 | .NET 10, ASP.NET Core, EF Core, OpenTelemetry | Render |
| AI | Python 3.12, FastAPI, 선택형 LangGraph, uv | Render |
| 업무 DB와 검색 | PostgreSQL, pgvector, BM25 + 벡터 검색의 RRF 결합 | Supabase |
| 검사와 배포 | GitHub Actions, Docker, Render CLI, Netlify CLI | GitHub Actions |

## 수집에서 사람 승인까지

![법령 수집과 그룹별 분석, 근거 부족 보류, 크리틱과 사람 승인의 흐름](../../docs/diagrams/review-workflow.svg)

[Mermaid 원본](../../docs/diagrams/review-workflow.mmd)

한 번의 수집은 개정별 실행을 만들고 관련 그룹별로 검토를 나눕니다. 분석에는 변경 조문과 하이브리드 검색으로 고른 근거를 보냅니다. **분류 점수는 그룹 관련성이고, 초안의 정확도가 아닙니다.**

원문이 없거나 인용 오류가 남으면 성공 초안으로 넘기지 않습니다. 초안이 만들어지면 크리틱이 문장별로 사유를 표시하고 사람이 판단합니다. 자동 검사 통과도 법률적 정답을 보장하지 않습니다. 알림은 최종 승인 이후에만 생기며 외부 발송은 구현하지 않았습니다.

## 에이전트에서 달라진 점

| 이전의 한계 | 이번 변경 |
|---|---|
| 판례와 행정규칙의 검색 목록을 찾은 것과 본문을 읽은 것을 구분하기 어려움 | 목록은 `discovery`, 확보한 본문은 `source_text`로 구분. 상세 조회에 실패한 목록을 원문 근거로 쓰지 않음 |
| 짧은 발췌만 저장해 실제 사용한 구절을 검토 화면에서 확인하기 어려움 | 자료 ID, 공개 원문 주소, 해시와 취득 시각을 보존하고 `passages`를 크리틱, 검토 화면과 채팅에 전달 |
| 잘못된 인용을 지워도 주장이 답변에 남을 수 있음 | 유효한 본문 인용과 실제 구절을 검사하고, 보완 1회 뒤에도 해결되지 않으면 초안 보류 또는 채팅 거절 |
| 자동 재시도 시 입력이 바뀌거나 늦게 돌아온 응답이 저장될 위험 | 단계 입력과 지문을 고정하고 저장 시 소유권, 근거 버전과 충돌을 재확인 |
| Python 프로세스 종료 시 분석 내부의 완료 지점을 잃음 | 선택형 LangGraph에서 완료 노드의 체크포인트를 저장하고 같은 분석 ID로 재개 |

과거 실행에서 불완전하게 수집한 본문을 일괄 덮어쓰지는 않습니다. 정확한 원문이 필요하면 새 실행에서 다시 수집해야 합니다. [설계와 실패 처리](../../docs/features/agent-reliability/design.md)

### LangGraph 도입 전후

![안경 쓴 부엉이와 Python, LangGraph, PostgreSQL, .NET 로고로 비교한 도입 전후. 이전에는 검증 중 중단되면 분석을 처음부터 다시 시작하고, 도입 후에는 PostgreSQL에 저장한 완료 지점에서 검증을 재개한다. 두 방식 모두 .NET이 업무 재시도와 초안 저장, 사람 승인을 담당한다.](../../docs/images/langgraph-before-after-3d.png)

**가장 큰 변화는 Python 분석이 중단돼도 저장된 완료 지점부터 이어갈 수 있다는 점입니다.** 기존 .NET 워크플로는 분석 단계 전체의 재시도를 담당했고, Python 내부의 원문 조회와 모델 응답은 요청 메모리에 있었습니다. LangGraph를 도입한 뒤에는 분석 내부 상태도 PostgreSQL에 남깁니다.

그림은 원문 조회와 초안 작성이 끝난 뒤 검증 중 프로세스가 종료된 상황을 단순화했습니다. 같은 분석 ID와 고정 입력으로 완료 노드를 재사용하며, 체크포인트 저장 전에 종료된 외부 호출은 반복될 수 있습니다. [이미지 제작 프롬프트와 로고 출처](../../docs/diagrams/langgraph-before-after-3d-prompt.md)

| 비교 항목 | 기존 Python 루프 | LangGraph 도입 후 |
|---|---|---|
| 실행 구조 | 하나의 도구 호출 루프에서 조회와 초안 작성을 처리 | `decide`, `tool`, `verify`, `repair` 노드와 분기로 표현 |
| 중간 상태 | 요청 메모리에만 유지 | 완료 노드의 상태와 결과를 PostgreSQL 체크포인트로 보존 |
| 프로세스 종료 후 재시도 | Python 분석을 다시 시작해 조회와 모델 호출이 반복될 수 있음 | 같은 분석 ID와 고정 입력으로 저장된 완료 지점을 재사용하고 남은 작업 수행 |
| 완료 응답 재요청 | 분석 내부의 완료 응답을 재사용할 영속 저장소가 없음 | 저장된 완료 응답을 반환해 도구와 모델을 추가 호출하지 않음 |
| 재시도 예산 | Python 요청마다 횟수와 시간 제한을 적용 | 별도로 구현한 영속 장부로 같은 분석의 누적 호출 수와 실행 예산을 유지 |
| 운영 구성 | Python 분석 내부의 체크포인트 저장소가 없음 | 전용 스키마와 서비스 역할, 세션 잠금, 그래프 버전과 7일 보존 정리 관리 |

<details>
<summary>실무진을 위한 상세 복구 흐름도</summary>

![기존 방식은 분석을 다시 시작하고 LangGraph는 저장된 원문과 초안에서 검증을 재개하는 비교](../../docs/diagrams/langgraph-before-after.svg)

[비교 흐름도 Mermaid 원본](../../docs/diagrams/langgraph-before-after.mmd)

두 경로 모두 상위 .NET 워크플로가 업무 단계 재시도, 초안 저장과 사람 승인을 담당합니다. LangGraph는 그 안의 Python 분석을 더 작은 단위로 복구합니다.

</details>

운영에서는 실제 Cloudflare 분석의 도구 조회 1건이 저장된 뒤 Render AI를 재시작했습니다. 새 인스턴스가 `resumed=true`로 초안을 완료했고, 도구 기록은 1건으로 유지됐습니다. .NET 자동 재시도도 같은 StepRun과 입력으로 두 번째 시도에 초안 한 버전을 저장했습니다. 실제 `legacy` 복귀와 LangGraph 재활성화 후에도 체크포인트와 호출 수가 유지됐습니다. [운영 검증 근거와 한계](../../docs/features/agent-reliability/reviews/2026-12-08-production-activation.md)

원문 확보와 인용 검증은 `legacy`와 `langgraph`에 공통으로 적용한 자체 개선입니다. 입력 고정, 누적 예산과 저장 소유권 검사도 함께 구현했습니다. LangGraph의 도입 효과는 완료 노드 재사용과 중단 후 복구 동작으로 확인했으며, 법률 정확도 향상은 별도 평가 대상입니다.

### 왜 LangGraph를 일부에만 적용했나

기존 분석은 횟수와 시간이 제한된 단일 도구 루프여서 직접 구현할 수 있는 규모였습니다. **처음 LangGraph를 쓰지 않은 이유를 명시한 결정 기록은 확인되지 않아**, 이 설명은 당시 코드 구조에 근거한 해석입니다.

이번에 필요해진 것은 Python 분석 내부의 중단 후 재개입니다. 그래서 그 범위에만 LangGraph를 추가했습니다. .NET 업무 워크플로를 옮기거나 검토 채팅을 장기 보관하는 용도로 쓰지 않습니다. 원문 확보와 인용 검증은 롤백 경로인 `legacy`에도 적용됩니다.

![고정된 업무 입력에서 legacy 또는 선택형 LangGraph로 분기하고 .NET이 최종 결과를 저장하는 흐름](../../docs/diagrams/analysis-runtime.svg)

[Mermaid 원본](../../docs/diagrams/analysis-runtime.mmd)

LangGraph는 `decide → tool → decide`로 근거를 확보하고 `verify`와 제한된 `repair`를 거칩니다. 같은 StepRun의 자동 재시도는 고정 입력과 같은 분석 ID를 사용합니다. 완료 상태가 저장된 노드부터 재개하지만, 외부 호출 직후 저장 전에 죽으면 그 호출은 반복될 수 있습니다. 외부 호출의 정확히 한 번 실행을 보장하지 않습니다.

코드와 로컬 설정의 기본값은 `AGENT_RUNTIME=legacy`이며, **운영 Render AI는 `langgraph`로 설정했습니다.** 전용 `AGENT_CHECKPOINT_DSN`과 역할 권한을 준비하고 세션 잠금, 실제 재시작 복구와 legacy 롤백을 검증했습니다. 시작과 health 검사에서는 테이블을 만들지 않습니다. [활성화와 롤백 런북](../../docs/deploy.md#영향-분석-체크포인트-운영)

국내 슈퍼로이어와 한국 법률 벤치마크 KBL, 해외 Harvey와 Anthropic, LangGraph 공식 자료를 비교한 [조사 기록](../../docs/features/agent-reliability/research.md)과 [요구사항 및 수용 기준](../../docs/features/agent-reliability/spec.md)에 선택 근거를 남겼습니다.

## 검증 결과와 한계

2026-12-08 최종 구현과 세션 풀러 보완 후 검증 결과입니다. [병합 커밋 CI와 배포](https://github.com/hyunolike/lexwatch/actions/runs/48006168064)도 통과했습니다.

| 범위 | 결과 |
|---|---|
| Python | 271개 통과. 실제 PostgreSQL 복구 및 세션 풀러 호환성 검사 포함 |
| .NET | 371개 통과, 생략 0개 |
| 웹 | Vitest 368개와 CSS 검사 13개 통과 |
| 계약과 빌드 | OpenAPI/C# 클라이언트 생성 차이 없음. 타입 검사, 린트, 웹 빌드와 Docker 이미지 3종 빌드 통과 |
| 복구와 중복 제어 | 격리 환경에서 실제 프로세스 종료 후 새 프로세스 재개, 세션 상실, 동시 호출, 저장소 장애와 그래프 버전 전환 검증 |
| 운영 전환 | 실제 Cloudflare 분석의 체크포인트를 남긴 뒤 Render AI 재시작 및 재개. .NET 자동 재시도의 고정 입력과 초안 1개 저장 확인. 실제 legacy 복귀 후 재활성화 검증 |
| 오프라인 계약 평가 v2 | 같은 개발자 작성 40개 사례에서 변경 전 20/40, 변경 후 40/40. 스크립트 공급자 호출은 48회 → 60회 |

40/40은 고정 응답 공급자를 사용한 계약 검사 결과이며 실제 모델의 법률 정확도를 뜻하지 않습니다. 운영 전환에서는 실제 OC로 판례와 행정규칙 상세를 각 1건 조회했고, 재시작 검증 인스턴스의 메모리는 1분 간격 표본에서 약 93~99MiB였습니다(한도 512MiB). 대규모 입력과 다중 인스턴스 부하, 무료 서비스의 장시간 유휴 후 전체 기동 시간은 별도로 측정해야 합니다.

공식 웹 주소의 첫 로딩에서 React #418 hydration 오류를 관찰했습니다. 화면이 복구된 뒤 API 조회와 근거 팝업은 동작했습니다. 개별 배포 주소에서는 같은 오류가 재현되지 않았고 공식 주소 응답에는 Netlify HUD 스크립트가 추가됩니다. 관련 가능성은 있으나 원인은 확정하지 않았습니다.

[검증 명령과 근거](../../docs/features/agent-reliability/tasks.md) · [v2 변경 전 결과](../../eval/results/agent_baseline_v2_2026-12-08.json) · [v2 변경 후 결과](../../eval/results/agent_contract_v2_2026-12-08.json) · [기존 크리틱과 검색 평가](../../docs/history/README-before-refresh-2026-12-08.md#-크리틱-3단과-평가)

## 로컬에서 실행하기

Docker와 Compose v2가 있으면 키 없이 전체 서비스를 실행할 수 있습니다.

```bash
docker compose up --build
```

| 주소 | 용도 |
|---|---|
| `http://localhost:3000` | 웹 |
| `http://localhost:5080` | .NET API |
| `http://localhost:8000/health` | AI 서비스 health |

키가 없으면 LLM 대체 구현, 키워드 검색과 재현 데이터가 동작합니다. 실제 공급자를 쓰려면 [.env.example](../../.env.example)을 참고해 저장소 루트의 `.env`를 설정합니다. Compose가 전달하는 공급자 설정은 [docker-compose.yml](../../docker-compose.yml)에 있습니다.

### 테스트

.NET SDK 10, Python 3.12와 uv, Node.js 22와 pnpm이 필요합니다. .NET 통합 테스트는 기본적으로 Docker에서 pgvector 테스트 DB를 만듭니다.

```bash
# 저장소 루트에서 실행
make test-backend

# 괄호 안에서만 디렉터리를 바꾸고 저장소 루트로 돌아옴
(cd ai && uv sync --frozen && uv run pytest -q)
(cd web && pnpm install --frozen-lockfile && pnpm test && pnpm build)
```

Python의 체크포인트 통합 테스트를 포함하려면 **전용 테스트 DB**의 `AGENT_TEST_DSN`을 설정해야 합니다. CI는 이를 구성합니다. 로컬 DB 준비와 .NET의 기존 테스트 DB 사용법은 [검증 재현 절차](../../docs/features/agent-reliability/tasks.md#로컬-검증-재현)를 참고합니다.

## 운영과 문서

| 작업 | 현재 구성 |
|---|---|
| PR 검사 | .NET, Python, OpenAPI 드리프트, 웹, Docker의 다섯 잡 |
| main 배포 | 다섯 검사가 통과하면 Netlify 웹과 Render API/AI를 배포. API와 AI 잡은 병렬 |
| 법령 및 발의 법안 수집 | 매일 07:13 KST 예약, 09:13 KST 보조 예약. GitHub 예약 실행은 지연될 수 있음 |
| 데모 초기화 | 매일 04:07 KST 예약, 06:07 KST 보조 예약. 재현 예시와 채팅 할당량을 재생성 |
| 체크포인트 정리 | Supabase pg_cron이 매일 04:35 KST에 7일 지난 분석을 정리. 잠긴 분석은 보존하고 다음 실행에서 처리 |
| 직접 배포 | 진행 작업을 비우고 AI → API 순서로 배포한 뒤 SHA와 마이그레이션 확인. 상세 절차는 런북 참고 |

| 문서 | 내용 |
|---|---|
| [개발 및 배포 이력](../../docs/history/README.md) | 주요 변경, PR, 과거 README와 운영 배포 확인 |
| [에이전트 명세](../../docs/features/agent-reliability/spec.md) / [설계](../../docs/features/agent-reliability/design.md) / [조사](../../docs/features/agent-reliability/research.md) | 이번 고도화의 요구사항, 선택 근거와 검증 |
| [배포 런북](../../docs/deploy.md) | 시크릿, 마이그레이션, 수집 제어, 활성화와 롤백 |
| [하이브리드 검색](../../docs/features/hybrid-rag/spec.md) | BM25, pgvector와 RRF, 임베딩 장애 시 대체 |
| [AI 거버넌스](../../docs/features/ai-governance/spec.md) | 민감정보 마스킹, AI 사용 기록과 사람 승인 |
| [디자인 시스템 v2](../../docs/features/design-system-v2/design.md) | 두 테마, 근거 분할 화면과 키보드 조작 |
| [구조도 편집 및 재생성](../../docs/diagrams/README.md) | 직접 작성한 Mermaid 원본과 SVG 생성 방법 |

```text
lexwatch/
├── backend/    업무 API, Workflow, 크리틱 1·2단, 검토와 승인
├── ai/         모델 공급자, 분석 도구, 선택형 그래프, 크리틱 3단과 채팅
├── web/        검토 화면, 실행 이력, 법안 레이더와 디자인 시스템
├── eval/       평가 사례와 버전별 결과
├── fixtures/   녹화 응답과 재현 데이터
├── scripts/    계약 생성과 평가 도구
└── docs/       기능 명세, 운영 런북, diagrams/와 history/
```

현재 범위에 SSO, 실제 의뢰인 문서, 외부 발송, 범용 법률 상담은 포함하지 않습니다. 국내외 참고 자료는 [에이전트 조사](../../docs/features/agent-reliability/research.md), [디자인 조사](../../docs/features/design-system-v2/research.md)와 [이전 출처 기록](../../docs/history/README-before-refresh-2026-12-08.md#-출처)에 있습니다.

배너와 기존 스크린샷은 이전 자산을 유지했습니다. LangGraph 도입 전후의 3D 개요 그림은 기존 부엉이 캐릭터와 공식 LangGraph 로고를 참고해 내장 이미지 생성 도구로 제작했습니다. [생성 프롬프트와 출처](../../docs/diagrams/langgraph-before-after-3d-prompt.md)를 함께 보관합니다. 시스템 구조도와 상세 흐름도 네 개는 코드의 역할과 분기를 바탕으로 Mermaid를 직접 작성하고 SVG로 렌더링했습니다.

만든 사람: [hyunolike](https://github.com/hyunolike)
