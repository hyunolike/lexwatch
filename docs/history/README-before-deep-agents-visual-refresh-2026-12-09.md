# Deep Agents 그림과 문서 개편 전 README

2026-12-09 그림과 현재 상태 설명을 개편하기 전 보관본이다. 기준 커밋은 `f73d38bf37931c8b2390111e95a0e1c282a04b85`다. 아래 내용과 수치는 당시 기록이며, 상대 링크만 보관 위치에 맞췄다. 기존 그림 파일은 그대로 보존한다.

[최신 README](../../README.md) · [개발 및 배포 이력](README.md)

---

<p align="center">
  <img src="../../docs/images/banner.webp" alt="LexWatch: 법령 개정을 지켜보고, 변호사가 확인할 초안과 근거를 준비합니다" width="100%">
</p>

# LexWatch

**법령 개정을 수집하고, 변호사가 검토할 영향 분석 초안과 원문 근거를 준비하는 웹 서비스입니다.**

법령이 바뀌면 어느 실무그룹에 관련이 있는지 찾고, 바뀐 조문과 관련 자료를 대조해야 합니다. LexWatch는 이 중 자료 수집, 관련성 분류, 초안 작성과 자동 검사를 연결했습니다. 변호사는 초안의 문장과 근거를 나란히 확인하고 승인하거나 반려할 수 있습니다.

[**서비스 열기**](https://lexwatch-web.netlify.app) · [36초 소개 영상](https://lexwatch-web.netlify.app/intro.mp4) · [설계 문서](../../docs/features/agent-reliability/design.md) · [개발 및 배포 이력](../../docs/history/README.md)

| 한눈에 보기 | 내용 |
|---|---|
| 사용자와 업무 | 노동, 개인정보, 금융 실무그룹의 법령 개정 검토 |
| 처리 범위 | 공개 법령 수집 → 관련 그룹 분류 → 근거 검색과 초안 작성 → 자동 검사 → 사람 승인 |
| 주요 구현 | .NET 업무 워크플로, Python AI 에이전트, 근거 검색, LangGraph 복구와 Deep Agents 조사 위임, Next.js 검토 화면 |
| 운영 상태 | 웹과 API, AI 배포 완료. LangGraph 운영 전환과 실제 재시작 복구 검증 완료(2026-12-08 기록 기준) |
| 데모 범위 | 공개 데이터와 데모 역할 사용. 실제 의뢰인 문서와 외부 알림 발송은 제외 |

[화면 둘러보기](#화면-둘러보기) · [해결한 기술 문제](#해결한-기술-문제) · [시스템 구조](#시스템-구조) · [LangGraph 도입 전후](#langgraph-도입-전후) · [Deep Agents 도입](#deep-agents-도입) · [검증 결과와 한계](#검증-결과와-한계) · [로컬 실행](#로컬에서-실행하기)

## 화면 둘러보기

로그인 없이 **변호사 / 파트너 / 관리자** 역할을 바꿔 볼 수 있습니다. 무료 서버의 첫 접속에는 약 1분이 걸릴 수 있습니다.

1. **승인 대기함에서 초안을 고릅니다.** 실무그룹별 검토 대상과 자동 검사에서 발견한 문제를 확인합니다.
2. **초안의 문장을 원문과 대조합니다.** 인용을 누르면 근거와 개정 전후 조문을 확인할 수 있습니다. 검토 보조 채팅에는 현재 검토 건에 관한 질문을 할 수 있습니다.
3. **승인 과정을 확인합니다.** 승인, 수정 후 승인, 반려를 기록합니다. 자동 검사 지적을 확인하고 승인한 건 등 추가 검토 대상은 파트너가 최종 승인합니다. 최종 승인된 안내문만 데모 알림함에 표시됩니다.

| 승인 대기함 | 초안과 근거 대조 |
|---|---|
| ![실무그룹별 초안과 검토 상태를 보여 주는 승인 대기함](../../docs/screenshots/01-approval-queue.png) | ![초안과 원문 근거를 나란히 보여 주는 검토 화면](../../docs/screenshots/02-draft-detail.png) |

관리자는 실행 이력에서 단계별 실패, 재시도, 소요 시간과 최종 모델 공급자를 확인할 수 있습니다. **법안 레이더**에서는 관심 법률의 국회 발의 개정안 진행 단계를 살펴볼 수 있으며, 공포 전 법안의 AI 영향 분석은 수행하지 않습니다.

스크린샷은 기존 화면 기록입니다. 나머지 화면과 사용 방법은 [상세 사용 가이드](../../docs/history/README-before-refresh-2026-12-08.md#3분-사용-가이드)에 있습니다.

## 해결한 기술 문제

AI가 초안을 만드는 것 외에도, 사람이 결과를 확인하고 시스템이 실패에서 복구할 수 있도록 구현했습니다.

| 문제 | 구현한 대응 | 확인할 근거 |
|---|---|---|
| 검색 결과가 있어도 실제 본문을 읽었다고 볼 수 없음 | 검색 목록과 확보한 원문을 구분하고, 문장에 사용한 원문 구절과 출처를 보존 | [근거와 인용 명세](../../docs/features/agent-reliability/spec.md) |
| 인용 번호가 맞아도 문장의 내용이 근거를 벗어날 수 있음 | 인용 존재, 숫자와 날짜, 과잉해석을 나눠 검사. 근거가 부족한 분석은 초안 작성 보류 | [검증과 실패 처리 설계](../../docs/features/agent-reliability/design.md) |
| 분석 중 서버가 종료되면 완료한 작업도 다시 수행 | LangGraph와 PostgreSQL에 분석 중간 상태를 저장하고, 같은 분석을 저장된 완료 지점부터 재개 | [운영 재시작 검증](../../docs/features/agent-reliability/reviews/2026-12-08-production-activation.md) |
| 재시도 중 입력이 바뀌거나 이전 시도의 응답이 늦게 도착 | 분석 입력을 고정하고, 현재 시도가 결과를 저장할 권한이 있는지 다시 확인 | [입력 고정과 결과 저장 코드](../../backend/src/LexWatch.Api/Workflow/Steps/AnalyzeStep.cs) |
| 모델 호출 결과만으로 운영 상황을 파악하기 어려움 | 업무 단계, 도구 호출, 실패와 재시도, 승인 이력을 연결하고 실제 호출과 대체 실행을 구분 | [업무 워크플로 코드](../../backend/src/LexWatch.Api/Workflow/) |

## 수집에서 사람 승인까지

업무의 큰 순서는 코드로 정하고, 근거를 더 찾아야 하는 분석 과정에서 AI가 읽기 전용 도구를 선택하게 했습니다.

1. **수집:** 국가법령정보센터 Open API에서 공포된 법령 개정과 조문을 가져옵니다.
2. **분류:** 노동, 개인정보, 금융 중 관련 실무그룹을 고릅니다. 이때의 점수는 그룹 관련성이며 초안의 정확도가 아닙니다.
3. **검색과 분석:** 변경 조문과 관련 근거를 추리고, 에이전트가 필요한 조문이나 판례 등을 조회해 초안을 작성합니다.
4. **검사:** 원문과 인용을 확인하고, 작성된 초안에 세 단계 자동 검사를 적용합니다.
5. **사람 검토:** 변호사가 근거를 대조해 승인하거나 반려합니다. 추가 검토 대상은 파트너 승인까지 거칩니다.
6. **안내:** 최종 승인 후 데모 알림함에 안내문을 만듭니다.

**분석 단계에서 필요한 원문과 유효한 인용을 확보하지 못하면 초안 작성을 보류합니다.** 작성된 초안의 자동 검사 결과도 검토자에게 표시합니다. 검사 통과가 법률적 정답을 보장하지 않으므로 최종 판단과 승인은 사람이 맡습니다.

<details>
<summary>전체 업무 흐름도 보기</summary>

![법령 수집과 분류, 초안과 자동 검사, 사람 검토, 최종 승인 후 데모 알림을 연결한 3D 흐름도. 근거 부족과 반려는 별도 경로로 남긴다.](../../docs/images/review-workflow-3d.png)

[Mermaid 편집 원본](../../docs/diagrams/review-workflow.mmd)

</details>

## 시스템 구조

![브라우저가 Next.js 화면과 .NET API를 각각 호출하고, Render의 .NET과 Python 서비스가 같은 PostgreSQL 안의 업무 데이터와 분석 상태를 나눠 사용하는 3D 구조도](../../docs/images/system-architecture-3d.png)

| 구성 | 맡은 일 | 기술과 배포 위치 |
|---|---|---|
| 검토 화면 | 초안과 근거 대조, 승인, 실행 이력 표시 | Next.js 16, React 19, TypeScript, Tailwind CSS 4, Base UI / Netlify |
| 업무 API와 워커 | 수집, 업무 상태, 단계 재시도, 초안 저장, 승인과 데모 알림 | .NET 10, ASP.NET Core, EF Core, OpenTelemetry / Render |
| AI 서비스 | 관련성 분류, 도구를 사용하는 영향 분석, 과잉해석 검사, 검토 보조 | Python 3.12, FastAPI, LangGraph, Deep Agents, uv / Render |
| 데이터 저장소 | 법령, 근거, 초안, 승인 기록, 검색 색인과 분석 체크포인트 | PostgreSQL, pgvector / Supabase |
| 검사와 배포 | 테스트, 서비스 간 API 계약 검사, Docker 빌드, 운영 배포 | GitHub Actions, Docker, Render CLI, Netlify CLI |

웹 브라우저는 .NET API를 직접 호출합니다. Python의 분석 결과도 .NET을 거쳐 업무 데이터로 저장합니다. 분석 체크포인트는 같은 DB 서버의 별도 `agent_runtime` 스키마에 두고 서비스 역할의 권한을 제한했습니다. [구조도 편집 원본](../../docs/diagrams/system-architecture.mmd)

### 설계 선택과 이유

**업무 상태는 .NET, 분석 내부의 판단은 Python이 담당합니다.** AI 모델이 승인이나 알림을 임의로 실행하지 않도록 경계를 뒀습니다. .NET 워커는 DB에서 처리할 단계를 가져오고, 실패하면 재시도합니다. Python은 읽기 전용 도구로 근거를 조회하며, 최종 초안 저장과 승인 처리는 .NET에 남겼습니다.

**근거 검색에는 키워드와 의미 검색을 함께 사용합니다.** 조문 번호나 법률 용어는 키워드 검색(BM25)으로, 실무자의 다른 표현은 벡터 검색으로 찾고 두 결과의 순위를 합칩니다(RRF). 이렇게 찾은 자료를 모델에 제공하는 RAG 방식을 적용했습니다. 변경 조문과 검색 상위 근거를 분석 입력에 넣어 전체 법령을 매번 보내는 양을 줄였습니다. 임베딩을 사용할 수 없으면 키워드 검색으로 동작합니다. [검색 명세와 평가 기준](../../docs/features/hybrid-rag/spec.md)

**초안 검사는 규칙과 모델의 역할을 나눴습니다.** ‘크리틱 3단’은 세 가지 관점으로 초안을 검사한다는 뜻입니다. 승인 직전에는 수정된 초안으로 1·2단을 다시 검사합니다.

| 검사 | 확인하는 것 | 실행 위치 |
|---|---|---|
| 1단: 인용 확인 | 문장에 인용이 있는지, 인용 ID가 저장된 근거에 존재하는지 | .NET 규칙 |
| 2단: 원문 대조 | 조문 번호, 숫자, 날짜가 원문과 맞는지 | .NET 규칙 |
| 3단: 과잉해석 확인 | 결론이 근거에서 말하는 범위를 벗어나는지 | Python과 AI 모델 |

**실제 호출과 대체 실행을 구분합니다.** 설정된 키에 따라 NVIDIA → Cloudflare → Groq 순서의 모델 공급자 경로를 구성하며, 키가 없을 때 사용하는 대체 구현도 화면과 기록에 표시합니다. 2026-12-08 운영 재시작 검증은 실제 Cloudflare 모델로 수행했습니다. 검토 보조 채팅은 민감정보를 가리고, 질문과 답변 본문을 서버에 저장하지 않습니다.

## LangGraph 도입 전후

![귀여운 부엉이와 기술 로고로 비교한 복구 방식. 도입 전에는 Python 분석을 다시 시작하고, 도입 후에는 PostgreSQL에 저장한 완료 지점에서 재개한다. 두 방식 모두 .NET이 업무 단계 재시도와 초안 저장, 사람 승인을 담당한다.](../../docs/images/langgraph-before-after-3d.png)

**달라진 점은 분석이 중단됐을 때 다시 시작하는 범위입니다.** 이전에는 .NET이 Python 분석 단계 전체를 재시도했습니다. 도입 후에는 Python 내부에서도 완료 노드의 상태를 PostgreSQL에 저장합니다. 이 저장 기록을 **체크포인트**라고 부릅니다.

| 상황 | 도입 전: Python 루프 | 도입 후: LangGraph |
|---|---|---|
| 원문 조회와 초안 작성 후 검증 중 서버 종료 | 분석을 다시 시작해 조회와 모델 호출이 반복될 수 있음 | 저장된 완료 노드를 재사용하고 남은 분석을 수행 |
| 이미 끝난 분석에 같은 요청이 다시 도착 | 분석 내부의 완료 응답을 보관할 저장소가 없음 | 저장된 완료 응답을 반환해 추가 도구와 모델 호출을 피함 |
| 자동 재시도 | 요청별 횟수와 시간 제한 적용 | 별도로 구현한 저장 장부로 같은 분석의 누적 호출 수와 실행 예산도 유지 |
| 초안 저장과 승인 | .NET이 담당 | .NET이 계속 담당 |

그림은 복구 방식을 설명하는 예시입니다. **같은 분석 ID와 고정 입력**일 때 완료 지점을 재사용하며, 외부 호출 직후 체크포인트 저장 전에 종료되면 해당 호출은 반복될 수 있습니다. [그림 제작 프롬프트와 로고 출처](../../docs/diagrams/langgraph-before-after-3d-prompt.md)

### 왜 분석 내부에만 도입했나

기존 분석은 횟수와 시간이 제한된 도구 호출 루프였습니다. 이번에는 ‘서버가 재시작돼도 분석 중간부터 이어가기’가 필요해져 그 범위에 LangGraph를 도입했습니다. 업무 상태와 승인 흐름을 .NET에서 옮기거나 검토 채팅을 장기 보관하는 용도로 사용하지 않습니다. 처음 도입하지 않은 이유를 명시한 당시 결정 기록은 없어, 기존 선택에 대한 설명은 코드 구조에 근거한 해석입니다.

원문 확보와 인용 검증, 입력 고정, 누적 예산과 오래된 응답의 저장 차단은 함께 구현한 기능입니다. **LangGraph 자체의 도입 효과는 완료 노드 재사용과 중단 후 복구입니다.** 법률 정확도 향상은 별도 평가가 필요합니다.

<details>
<summary>분석 노드, 복구 조건과 운영 구성</summary>

분석은 `decide → tool → decide`로 근거를 모은 뒤 `verify`와 필요한 경우 한 번의 `repair`를 거칩니다. 분석 내부에서도 인용과 실제 원문 구절을 확인하고, 보완 뒤에도 근거가 부족하면 초안 작성을 보류합니다. 이는 초안 작성 후 수행하는 크리틱 3단과 구분됩니다.

.NET의 같은 업무 단계(`StepRun`) 자동 재시도는 같은 분석 ID를 사용합니다. 관리자가 새 업무 단계를 만들어 재실행하면 새 분석입니다. 그래프 버전이나 입력이 다르면 이전 완료 노드를 재사용하지 않습니다. DB 세션 잠금으로 같은 분석의 동시 실행을 제어하고, 저장 전에 현재 실행의 소유권을 확인합니다.

![.NET이 분석 ID와 입력을 고정하고 LangGraph가 판단, 읽기 전용 조회, 검증과 제한된 보완을 수행하는 3D 흐름도. 완료 노드는 PostgreSQL에 저장하고 결과는 .NET이 소유권을 확인한 뒤 저장한다.](../../docs/images/analysis-runtime-3d.png)

[분석 구조 Mermaid 원본](../../docs/diagrams/analysis-runtime.mmd)

[상세 복구 비교](../../docs/diagrams/langgraph-before-after.svg) · [Mermaid 편집 원본](../../docs/diagrams/langgraph-before-after.mmd)

운영 AI는 `AGENT_RUNTIME=langgraph`로 전환했습니다. 코드와 로컬 Compose의 기본값인 `legacy`는 기존 실행 방식으로 복귀할 때 사용합니다. 체크포인트는 전용 DSN과 역할 권한으로 접근하며, 7일이 지난 분석은 예약 작업으로 정리합니다. 시작과 health 검사에서는 테이블을 만들지 않습니다. [활성화와 롤백 런북](../../docs/deploy.md#영향-분석-체크포인트-운영)

</details>

## Deep Agents 도입

**LangGraph의 복구 기능 위에 조사 계획과 원문 조사 위임을 추가했습니다.** Deep Agents는 LangChain 도구와 LangGraph 실행 구조를 이용해 계획, 하위 에이전트와 자료 정리를 제공하는 SDK입니다. 별도 AI 모델은 아니며 기존 모델 공급자에 연결했습니다.

| 분석 과정 | 기존 LangGraph | Deep Agents |
|---|---|---|
| 조사 진행 | 주 에이전트가 도구를 골라 순차 조회 | 작업을 계획하고 `source-researcher`에게 원문 조사를 한 단계 위임 가능 |
| 자료 정리 | 구조화한 근거와 호출 기록 | 같은 근거에 읽기 전용 가상 원문과 분석별 가상 메모 추가 |
| 중단 후 복구 | 완료한 분석 노드 재사용 | 부모와 조사 에이전트의 완료 지점도 함께 저장하고 재개 |
| 초안 검증 | 실제 원문과 인용 확인, 제한된 보완 | 같은 검증을 재사용. 하위 에이전트의 요약이나 생성 메모는 근거로 채택하지 않음 |

```mermaid
flowchart LR
  A[.NET: 입력 고정] --> B[Deep Agents: 조사 계획]
  B --> C[주 에이전트의 원문 조회]
  B --> D[source-researcher에 조사 위임]
  C --> E[확보한 원문과 호출 기록]
  D --> E
  E --> F[공통 인용 검증과 제한된 보완]
  F --> G[.NET: 초안 저장과 사람 승인]
  B -.-> P[(PostgreSQL 체크포인트)]
  D -.-> P
```

계획과 위임은 필요한 경우 사용합니다. 도구 8회, 모델 6회 등 **기존 분석 예산을 부모와 자식이 나눠 씁니다.** 한 응답에서 도구 여러 개를 실행하지 않으며, 자식의 재위임과 메모 쓰기, 호스트 파일과 셸 접근은 차단했습니다. 자동 요약과 암묵적 파일 저장도 비활성화했습니다. 긴 조사를 무제한 수행하는 방식은 아닙니다.

격리된 실제 Cloudflare 모델 검증에서는 계획 작성, 원문 조사 위임과 인용 검증을 거쳐 초안이 완료됐습니다. 모델과 물리 공급자 호출 각 6회, 도구 3회, 원문 요청 1회로 24.4초가 걸렸습니다. 이는 동작 확인 한 건이며 정확도나 평균 지연의 개선을 뜻하지 않습니다. 고정 계약 평가에서는 같은 40개 사례가 세 모드에서 모두 통과했습니다.

`deepagents` 구현과 운영 코드 배포를 완료했습니다. **운영 활성화 검증에서 공급자 한도와 최종 출력 오류가 확인돼 현재 운영은 `langgraph`로 유지합니다.** 실제 재시작 후 원문을 다시 조회하지 않는 것은 확인했지만, 최종 초안 완료 조건은 통과하지 못했습니다. [운영 검증과 남은 조건](../../docs/features/deep-agents/reviews/2026-12-09-production-activation.md). [설계](../../docs/features/deep-agents/design.md) · [구현과 검증 상태](../../docs/features/deep-agents/tasks.md) · [검토 수정](../../docs/features/deep-agents/reviews/2026-12-09-code-review.md)

## 검증 결과와 한계

테스트 통과와 실제 모델의 법률적 정확도는 구분합니다. 아래 수치는 **2026-12-08 최종 구현과 운영 호환성 보완 시점의 결과**입니다. [검증 명령과 상세 기록](../../docs/features/agent-reliability/tasks.md) · [해당 병합 커밋 CI와 배포](https://github.com/hyunolike/lexwatch/actions/runs/48006168064)

| 확인한 범위 | 결과와 의미 |
|---|---|
| Python | 271개 통과. 실제 PostgreSQL을 이용한 분석 재개와 세션 풀러 호환성 검사 포함 |
| .NET | 371개 통과, 생략 0개 |
| 웹 | Vitest 368개와 CSS 검사 13개 통과 |
| 서비스 연결과 빌드 | Python API와 C# 클라이언트 계약 일치. 타입 검사, 린트, 웹 빌드와 Docker 이미지 3종 빌드 통과 |
| 오프라인 계약 평가 | 동일한 개발자 작성 40개 사례에서 변경 전 20/40 → 변경 후 40/40. 정해진 실패 처리와 인용 조건을 지키는지 검사한 결과 |
| 운영 재시작 복구 | 실제 Cloudflare 분석의 도구 조회 1건을 저장한 뒤 Render AI 재시작. 새 인스턴스가 조회 기록을 1건으로 유지하며 초안 완료 |
| 운영 재시도와 복귀 | .NET 자동 재시도에서 같은 입력으로 초안 버전 1개 저장. 실제 `legacy` 복귀와 LangGraph 재활성화 후에도 기존 체크포인트와 호출 수 유지 |

운영에서는 실제 계정으로 판례와 행정규칙 본문 조회도 확인했습니다. 근거가 불충분한 긴 원문 사례는 초안을 만들지 않고 검토 대상으로 남겼습니다. 추가 원문 구절의 저장과 API 반환은 확인했지만, 그 사례는 초안이 없어 인용 패널에서 여는 UI 검증까지 수행하지는 않았습니다. [운영 전환 검증과 범위](../../docs/features/agent-reliability/reviews/2026-12-08-production-activation.md)

**40/40은 실제 법률 정확도 100%를 의미하지 않습니다.** 고정 응답 공급자를 사용한 계약 검사이며, 변호사가 정답을 검수한 실제 모델 벤치마크는 수행하지 않았습니다. [변경 전 결과](../../eval/results/agent_baseline_v2_2026-12-08.json) · [변경 후 결과](../../eval/results/agent_contract_v2_2026-12-08.json)

남은 과제는 실제 모델의 법률 정확도 평가, 대규모 입력과 다중 인스턴스 부하 검증, 장시간 유휴 후 첫 응답 측정입니다. 공식 웹 주소의 첫 로딩에서 React #418 화면 초기화 오류를 관찰했으며 원인은 확정하지 못했습니다. 화면 복구 후 데이터 조회와 근거 팝업은 동작했습니다. [발견 당시 기록](../../docs/history/README.md#확인하지-않은-것과-후속-사항)

현재 범위에는 SSO, 실제 의뢰인 문서 처리, 외부 발송, 범용 법률 상담이 포함되지 않습니다. 과거에 불완전하게 수집한 원문을 일괄 덮어쓰지 않으므로, 정확한 원문이 필요하면 새 실행에서 수집해야 합니다.

## 로컬에서 실행하기

Docker와 Compose v2가 있으면 API 키 없이 데모를 실행할 수 있습니다. 저장소 루트에서 실행합니다.

```bash
docker compose up --build
```

| 주소 | 용도 |
|---|---|
| `http://localhost:3000` | 검토 화면 |
| `http://localhost:5080` | .NET API |
| `http://localhost:8000/health` | AI 서비스 상태 확인 |

키가 없으면 모델 대체 구현, 키워드 검색과 재현 데이터를 사용합니다. 실제 모델과 법령 API를 연결하려면 [.env.example](../../.env.example)을 참고해 루트의 `.env`를 설정합니다. 로컬 기본 분석 모드는 `legacy`이며, `langgraph`나 `deepagents` 복구를 사용하려면 체크포인트 DB 초기화와 연결 설정이 필요합니다. [Compose 설정](../../docker-compose.yml) · [LangGraph 설정 절차](../../docs/deploy.md#영향-분석-체크포인트-운영)

<details>
<summary>개발 환경과 테스트 실행 방법</summary>

.NET SDK 10, Python 3.12와 uv, Node.js 22와 pnpm이 필요합니다. .NET 통합 테스트는 기본적으로 Docker에서 pgvector 테스트 DB를 만듭니다.

```bash
# 저장소 루트에서 실행
make test-backend

# 각 하위 디렉터리에서 의존성 설치와 검사
(cd ai && uv sync --frozen && uv run pytest -q)
(cd web && pnpm install --frozen-lockfile && pnpm test && pnpm build)
```

Python의 체크포인트 통합 테스트에는 전용 테스트 DB의 `AGENT_TEST_DSN`이 필요합니다. CI에는 구성되어 있습니다. [로컬 검증 재현 절차](../../docs/features/agent-reliability/tasks.md#로컬-검증-재현)

</details>

## 운영과 문서

PR마다 .NET, Python, 웹, API 계약, Docker 빌드의 다섯 검사를 실행합니다. main의 검사가 모두 통과하면 Netlify 웹과 Render API/AI를 배포합니다. 자동 배포에서 API와 AI는 병렬로 진행합니다. 법령과 발의 법안 수집, 데모 초기화와 체크포인트 정리도 예약 실행합니다. 세부 일정과 직접 배포 절차는 [배포 런북](../../docs/deploy.md)에 있습니다.

| 더 확인하고 싶은 내용 | 문서 |
|---|---|
| 요구사항과 설계, 구현 검증 | [에이전트 명세](../../docs/features/agent-reliability/spec.md), [설계](../../docs/features/agent-reliability/design.md), [작업 및 검증 기록](../../docs/features/agent-reliability/tasks.md) |
| 국내외 사례를 참고한 선택 근거 | [슈퍼로이어, KBL, Harvey, Anthropic, LangGraph 조사](../../docs/features/agent-reliability/research.md) |
| 검색과 데이터 보호 설계 | [하이브리드 검색](../../docs/features/hybrid-rag/spec.md), [AI 거버넌스](../../docs/features/ai-governance/spec.md) |
| 검토 화면과 접근성 설계 | [디자인 시스템 v2](../../docs/features/design-system-v2/design.md), [디자인 조사](../../docs/features/design-system-v2/research.md) |
| 운영 설정과 복구 | [배포 런북](../../docs/deploy.md), [운영 전환 검증](../../docs/features/agent-reliability/reviews/2026-12-08-production-activation.md) |
| 변경 과정과 이전 설명 | [개발 및 배포 이력](../../docs/history/README.md), [이번 개편 전 README](../../docs/history/README-before-audience-refresh-2026-12-09.md), [초기 README 보관본](../../docs/history/README-before-refresh-2026-12-08.md) |
| 그림의 편집 원본과 출처 | [그림과 Mermaid 원본 목록](../../docs/diagrams/README.md), [구조와 흐름 그림 제작 기록](../../docs/diagrams/3d-illustrations.md), [전후 비교 제작 기록](../../docs/diagrams/langgraph-before-after-3d-prompt.md) |

코드는 `backend/`(업무 API와 워커), `ai/`(분석과 모델 연결), `web/`(검토 화면)로 나뉩니다. `eval/`에는 평가 사례와 결과, `fixtures/`에는 재현 데이터, `docs/`에는 명세와 검증 기록을 보관합니다.

시스템 구조, 업무 흐름, 분석 실행과 LangGraph 전후 비교는 같은 부엉이와 기술 로고를 사용해 3D 그림으로 제작했습니다. 내장 이미지 생성 도구의 프롬프트와 세부 흐름을 확인할 Mermaid 원본을 함께 보관합니다. 배너와 실제 화면 스크린샷은 기존 자산입니다.

만든 사람: [hyunolike](https://github.com/hyunolike)
