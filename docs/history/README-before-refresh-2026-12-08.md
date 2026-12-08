# 이전 README — 2026-12-08 개편 전

이 문서는 [`43d344f`](https://github.com/hyunolike/lexwatch/commit/43d344fe3cd03e3be90b9103a9121ab92c4a1ff6)의 README를 보관한 것이다. 본문은 당시 설명과 측정치를 유지하고, 이동한 문서에서 열리도록 상대 링크만 조정했다. 오래된 테스트 수치, 예약 시각과 구현 예정 표시는 현재 상태를 뜻하지 않는다.

현재 설명은 [최신 README](../../README.md), 변경 순서는 [개발 및 배포 이력](README.md)을 참고한다.

---

<p align="center">
  <img src="../../docs/images/banner.webp" alt="LexWatch: 법령 개정을 매일 지켜보고, 변호사가 확인할 초안을 먼저 씁니다" width="100%">
</p>

<p align="center">
  <a href="https://lexwatch-web.netlify.app"><b>🔗 LexWatch 바로가기</b></a>
  &nbsp;|&nbsp;
  <a href="../../docs/deploy.md">배포 런북</a>
  &nbsp;|&nbsp;
  <a href="../../docs/superpowers/specs/2026-11-16-lexwatch-design.md">설계 문서</a>
  &nbsp;|&nbsp;
  <a href="../../docs/features/design-system/design.md">디자인 시스템</a>
</p>

> 무료 서버라 첫 접속은 1분쯤 걸릴 수 있습니다. 서버가 깨어나는 동안 마스코트 렉스가 기다려 줍니다.

https://github.com/user-attachments/assets/b656d181-8d5b-4829-a8c5-12dff8b6b316

<p align="center"><sub>▶ 36초 소개 영상 (소리 없이도 자막으로 볼 수 있어요) · 재생이 안 되면 <a href="https://lexwatch-web.netlify.app/intro.mp4">여기서 열기</a></sub></p>

<br>

## 📝 기획 목적

대형 로펌은 법령 개정을 지켜보다가 실무그룹별로 고객 안내(Legal Update)를 냅니다. 이 일에는 사람이 하던 단계가 여럿 섞여 있습니다. 공포된 개정을 찾고, 어느 그룹과 관련되는지 가리고, 바뀐 조문을 대조해 초안을 쓰고, 틀린 곳이 없는지 검사하고, 책임 변호사가 승인합니다.

**LexWatch는 이 중 사람이 꼭 판단해야 하는 승인만 남기고 나머지를 Workflow로 미리 해 두는 서비스입니다.** 매일 아침 공포된 개정을 수집해 실무그룹별 영향 검토 초안을 만들고, 크리틱 3단이 검사한 뒤, 변호사가 근거를 확인하고 승인해야 알림이 나갑니다. 변호사의 판단을 대신하지 않고, 판단에 필요한 초안과 근거를 먼저 준비해 둡니다.

<br>

## 🎯 문제 정의 & 솔루션

### 🙋 이런 분들을 위해 만들었어요

1. 매일 공포되는 법령 개정을 일일이 찾아 담당 그룹을 가리는 데 시간을 씁니다.
2. 구조문과 신조문을 나란히 놓고 바뀐 글자를 눈으로 찾습니다.
3. AI가 쓴 초안을 받아도 어디까지 믿어도 되는지, 근거가 정말 있는지 다시 확인해야 합니다.
4. 실수로 승인 버튼을 눌러 안내가 나가 버릴까 걱정합니다.

### 💡 LexWatch가 이렇게 도와드려요

1. 매일 아침 7시쯤 국가법령정보센터에서 공포된 개정을 가져와 노동, 개인정보, 금융 그룹별로 나눕니다.
2. 법제처가 표시한 변경 부분을 그대로 받아 신구조문에서 바뀐 글자만 강조합니다.
3. 초안의 모든 문장은 근거를 인용하고, 인용을 누르면 근거 원문이 바로 뜹니다. 크리틱 3단이 인용, 숫자와 날짜, 과잉해석을 검사해 걸린 문장에 사유를 붙입니다.
4. 각 단계를 NVIDIA 모델이 처리했는지, 대체 구현이 처리했는지, 녹화한 데모인지 라벨로 숨김없이 보여 줍니다. 초안마다 어느 단계가 AI이고 어느 단계가 규칙과 사람인지 과정 띠로 보입니다.
5. 승인 전에는 어느 그룹으로 안내가 나가는지 한 번 더 확인합니다.

<br>

## 🏛️ 로펌 업무에서의 위치

![로펌 업무에서 LexWatch의 위치](../../docs/images/law-firm-position.webp)

LexWatch는 사건을 처리하는 본업이 아니라 **법령 개정을 지켜보다 고객에게 알리는 리걸 업데이트 업무**에 속합니다. 수임료를 직접 받는 일은 아니지만, 고객과 접점을 유지하고 다음 자문으로 이어지게 하는 일이라 보통 지식관리팀, 실무그룹 변호사, 마케팅팀이 함께 맡습니다.

| 순서 | 실제 업무 | 보통 맡는 사람 | LexWatch |
|---|---|---|---|
| 0 | 국회에 발의된 개정안 지켜보기 | 지식관리팀, 실무그룹 변호사 | 자동 (법안 레이더, 진행 단계만) |
| 1 | 공포된 개정 찾기 | 지식관리팀, 패러리걸 | 자동 (매일 아침 7시쯤 수집) |
| 2 | 어느 실무그룹과 관련되는지 가리기 | 지식관리 변호사 | 자동 (분류와 신뢰도) |
| 3 | 신구조문 대조, 영향 분석 초안 작성 | 주니어 변호사 | 자동 (에이전트 초안) |
| 4 | 인용, 숫자, 과잉해석 검수 | 시니어 변호사 | 자동 1차 검수 (크리틱 3단) |
| 5 | 최종 검토와 승인 | 실무그룹 파트너 | **사람** (승인, 수정, 반려) |
| 6 | 고객별 발송, 홈페이지 게시 | 마케팅팀 | 일부 (데모 알림함까지) |
| 7 | 고객 문의 대응, 후속 자문 | 담당 변호사 | 범위 밖 |

1~4단계의 찾기, 나누기, 대조하기, 초안 쓰기를 덜어 주고, 법적 판단의 책임이 걸린 5단계 승인은 일부러 사람에게 남겼습니다. 국회 발의 법안은 법안 레이더로 진행 단계까지만 보여 주고, 입법예고와 고객 명단과 엮은 실제 발송, 후속 자문 연결은 아직 다루지 않습니다. 단계 구분은 대형 로펌의 일반적인 업무 관행을 바탕으로 정리했으며 로펌마다 다를 수 있습니다.

<br>

## 🤖 AI는 어디에 쓰이나

![AI는 어디에 쓰이나](../../docs/images/ai-map.webp)

LexWatch에서 AI 모델이 일하는 곳은 아래 다섯 군데입니다. 법령 수집과 조문 저장, 크리틱 1단과 2단, 알림 발송, 법안 레이더는 AI 없이 규칙 코드로 돌아서 같은 입력에는 늘 같은 결과를 냅니다. 마지막 결정은 변호사와 파트너가 합니다.

| 지점 | AI가 하는 일 | 사람이 보는 곳 |
|---|---|---|
| 분류 | 새 개정이 노동, 개인정보, 금융 중 어느 실무그룹 일인지 고르고 얼마나 확실한지 점수를 매깁니다 | 승인 대기함의 관련성 막대 |
| 영향 분석 에이전트 | 근거 저장소에서 조문과 판례를 찾아 읽고 검토 초안을 씁니다. 모든 문장은 근거 ID를 인용해야 합니다 | 검토 화면의 초안 본문 |
| 조문 검색 임베딩 | 에이전트가 읽을 조문을 고를 때 표현은 달라도 뜻이 가까운 조문을 찾습니다(Cloudflare `bge-m3`). 임베딩을 못 받으면 키워드 검색만으로 계속 동작합니다 | 화면에는 드러나지 않음 |
| 크리틱 3단 | 초안의 결론이 근거보다 앞서 나갔는지(과잉해석) 판정합니다. 아래 [크리틱 3단과 평가](#-크리틱-3단과-평가)에서 자세히 설명합니다 | 문장 옆 적발 사유 |
| 검토 보조 채팅 | 변호사가 초안을 보며 던진 질문에 근거를 들어 답합니다. 질문 속 민감정보는 .NET API가 가린 뒤 보냅니다 | 검토 화면의 검토 보조 (변호사로 볼 때) |

모델은 NVIDIA, Cloudflare, Groq 순서로 부르고 앞 공급자가 한도 초과나 장애로 실패하면 다음으로 넘어갑니다. 키가 하나도 없으면 패턴 규칙으로 만든 대체 구현이 대신 돌고, 이때는 화면에 "AI" 라벨을 붙이지 않습니다.

<br>

## ✨ 핵심 기능

| 승인 대기함 | 초안 상세 |
| :---: | :---: |
| ![승인 대기함](../../docs/screenshots/01-approval-queue.png) | ![초안 상세](../../docs/screenshots/02-draft-detail.png) |
| 실무그룹별 초안을 모아 크리틱 적발이 있는 초안을 먼저 보여 줍니다. `j`/`k`로 행을 옮기고 `⌘K`로 검토를 찾습니다. | 넓은 화면에서는 초안과 근거 패널을 나란히 봅니다. 문장이나 인용을 고르면 오른쪽에 근거 원문과 이어지는 신구조문이 나오고, 문장마다 "검사 통과, 확인 필요, 검사 전"이 붙습니다. |
| **근거 바로 보기** | **AI 라벨** |
| ![인용 근거 팝오버](../../docs/screenshots/05-citation-popover.png) | ![AI 라벨 설명](../../docs/screenshots/08-ai-label.png) |
| 인용 칩에 마우스를 올리면 근거 제목과 본문 앞부분, 원문 링크를 미리 봅니다. 근거가 없는 인용은 경고 모양이 됩니다. | AI가 만든 초안, 판정, 답변에 붙은 라벨을 누르면 쓴 모델, AI에 보낸 근거 수, 한계가 뜹니다. |
| **승인 확인** | **알림함** |
| ![승인 확인 대화상자](../../docs/screenshots/06-approve-dialog.png) | ![알림함](../../docs/screenshots/04-demo-inbox.png) |
| 승인과 수정 후 승인은 어느 그룹 알림함으로 발송되는지 확인한 뒤에 진행됩니다. 단축키 `a`도 바로 승인하지 않고 이 창을 엽니다. | 승인된 그룹의 안내문이 도착합니다. 외부로 나가는 실제 발송은 없습니다. |
| **실행 타임라인** | **운영 현황** |
| ![실행 타임라인](../../docs/screenshots/03-run-timeline.png) | ![운영 현황](../../docs/screenshots/10-ops.png) |
| 단계마다 시작 시각과 소요 시간을 막대로 그립니다. 실패와 오류 코드, 다시 시도한 기록, 가장 오래 걸린 단계가 보이고, 몇 시간 쉰 구간은 접습니다. | 관리자는 실행 수, 다시 시도한 끝의 단계 실패율, AI 공급자 비율, 적발 있는 초안 비율, 결정 대기를 한 화면에서 봅니다. |
| **법안 레이더** | **AI 사용 기록** |
| ![법안 레이더](../../docs/screenshots/09-bill-radar.png) | ![AI 사용 기록](../../docs/screenshots/11-ai-usage.png) |
| 실무그룹이 지켜보는 법률의 국회 발의 개정안이 접수부터 의결까지 어디에 있는지 보입니다. | 검토 보조 요청마다 결과, 모델, 소요 시간, 가린 민감정보 종류와 건수만 남깁니다. 질문과 답변은 남기지 않습니다. |
| **다크 모드** | |
| ![다크 모드](../../docs/screenshots/12-dark-mode.png) | |
| 시스템 설정을 따르고 머리의 메뉴에서 밝게, 어둡게를 고릅니다. 두 테마 모두 색 대비를 테스트가 검사합니다. | |

### 3분 사용 가이드

처음 들어오면 승인 대기함 위에 **둘러보기 안내**가 뜹니다. 제품이 하는 일과 AI 초안의 한계를 한 문단으로 알리고, 확인 필요 초안 열기, 승인, 관리자 화면에서 작업 기록 보기의 세 단계를 해당 동작을 하면 완료로 표시합니다. 닫아도 머리의 "둘러보기" 버튼으로 다시 열 수 있습니다([명세](../../docs/features/first-visit-guide/spec.md), [외부 조사](../../docs/features/first-visit-guide/research.md)).

로그인 없이 오른쪽 위에서 "변호사로 보기", "파트너로 보기", "관리자로 보기"를 고릅니다. 데모 데이터는 매일 04:00에 초기화되며, 재현 예시와 채팅 할당량만 다시 만들고 실제 수집 결과는 그대로 둡니다.

1. **승인 대기함**: `재현` 라벨이 붙은 항목은 녹화를 다시 재생한 예시이고 법령 이름 앞에 `[재현 예시]`가 붙습니다.
2. **초안 상세**: 맨 위 "이 초안이 만들어진 과정"에서 어느 단계가 AI이고 어느 단계가 규칙인지 봅니다. "AI 초안", "AI 판정" 라벨을 누르면 쓴 모델과 한계가 뜹니다. 검토 보조에 근거에 관해 물으면 근거 안에서만 답하고, 근거 밖 질문은 거절합니다.
3. **실행 이력**: 실행 하나를 열면 단계마다 출처 라벨이 있고, "타임라인" 탭에서 단계별 소요 시간과 실패, 다시 시도한 기록을 막대로 봅니다.
4. **알림함**: 변호사로 승인하면 해당 그룹의 안내문이 생깁니다. 노동 그룹 예시처럼 적발을 확인하고 승인한 초안은 "파트너로 보기"에서 최종 승인해야 안내문이 생깁니다.
5. **법안 레이더**: 노동, 개인정보, 금융 그룹이 지켜보는 법률의 국회 발의 개정안이 접수부터 의결까지 어디에 있는지 보입니다. 공포되면 승인 대기함의 검토로 이어집니다.
6. **운영 현황**: "관리자로 보기"에서 최근 7, 14, 30일의 실행 수, 단계 실패율, AI 공급자 비율, 결정 대기를 봅니다.
7. **AI 사용 기록**: 검토 보조에 `한빛전자 대표 900101-1234567`처럼 물으면 AI로 보내기 전에 가려지고, "관리자로 보기"의 AI 사용 기록에 가린 종류와 건수만 남습니다.

<br>

## 📡 공포 전 법안 레이더

규제 자문에서는 공포 전에 무엇이 바뀔지가 더 중요할 때가 많습니다. 법안 레이더는 실무 그룹이 지켜보는 법률(근로기준법, 개인정보 보호법, 자본시장법 등 15개)의 국회 발의 개정안을 매일 모아 진행 단계를 보여 줍니다([명세](../../docs/features/bill-radar/spec.md), [설계](../../docs/features/bill-radar/design.md)).

- **출처**: 국회 열린국회정보 "국회의원 발의법률안" API입니다. 법안명 검색이 부분 일치라(`은행법`으로 찾으면 `한국은행법`도 온다) 법률명이 정확히 맞는 개정안만 받습니다.
- **단계**: 접수, 위원회 심사, 법사위 심사, 본회의 대기, 의결, 대안에 반영, 종료로 나눕니다. 여러 의원안이 위원장 대안으로 묶여 통과하면 원안은 "대안반영폐기"가 됩니다. 이를 종료로 보면 실제로 통과한 개정을 놓치므로 "대안에 반영"으로 따로 보입니다(실응답으로 확인).
- **실패 처리**: 법률 하나가 실패해도 나머지는 저장합니다. 외부 조회는 트랜잭션 밖에서 120초 안에 끝내고, 저장만 짧은 트랜잭션에서 합니다. 수집 기록으로 "최근 실패" 경고를 띄웁니다.
- **AI를 쓰지 않는 이유**: 공포 전 법안은 조문이 확정되지 않아 근거 대조가 성립하지 않습니다. 그래서 진행 단계만 참고용으로 보이고, 공포되면 기존 검토 흐름이 분석합니다. 의결된 법안에는 같은 법률의 공포 후보와 그 검토로 가는 링크가 붙습니다.

<br>

## 🛡️ AI 거버넌스

생성형 AI를 들인 로펌은 고객 정보가 AI로 넘어가지 않게 입력을 관리하고, AI 결과물을 변호사가 교차검토합니다. LexWatch도 같은 두 통제를 두고, AI를 어디에 썼는지 화면에 드러냅니다([명세](../../docs/features/ai-governance/spec.md), [설계](../../docs/features/ai-governance/design.md)).

| 통제 | 하는 일 | 위치 |
|---|---|---|
| 민감정보 입력 관리 | 검토 보조 질문에서 주민등록번호, 전화번호, 이메일, 카드번호(Luhn 검사), 사업자등록번호, 계좌번호, 여권번호, 등록된 고객사 이름을 찾아 `[주민등록번호]`처럼 가린 뒤 AI 서비스로 보냅니다. 조문번호, 날짜, 금액, 비율은 잡지 않도록 오탐 테스트를 둡니다 | .NET API (원문이 외부 모델 쪽으로 넘어가기 전) |
| AI 사용 기록 | 요청마다 시각, 결과(답변, 거절, 모델 없음, 실패), 공급자, 소요 시간, 가린 종류와 건수를 남깁니다. 질문, 답변, IP는 남기지 않고 90일 뒤 지웁니다 | `ai_usage_logs`, 관리자 화면 "AI 사용 기록" |
| 교차검토 | 승인 직전 재검사의 적발을 확인하고 승인한 초안은 `파트너 승인 대기`가 되고, 파트너가 최종 승인해야 알림이 나갑니다. 파트너가 돌려보낸 초안은 다시 승인해도 파트너를 거칩니다. 분석이 끝나지 않은 그룹은 아무도 결정할 수 없습니다 | 승인 API, 알림 본문에 두 결정 시각 |
| AI 사용 드러내기 | 초안 상세 위에 "이 초안이 만들어진 과정"을 AI, 규칙, 사람으로 나눠 보이고, AI가 만든 초안과 3단 판정과 채팅 답변에 "AI" 라벨을 붙입니다. 라벨을 누르면 쓴 모델, AI에 보낸 근거 수, 한계가 뜹니다. 키 없는 대체 구현은 AI로 표시하지 않습니다([명세](../../docs/features/ai-footprints/spec.md)) | 검토 상세 API `aiTrail`, 초안 화면 |

데모는 로그인이 없어 "다른 사람"을 역할로만 가릅니다. 실제 배포라면 SSO 신원을 승인 기록에 남겨 같은 사람의 두 번째 승인을 막아야 합니다. 규칙 기반이라 사람 이름과 주소는 가리지 못합니다.

<br>

## 🛠️ 기술 스택

### 웹

![Next.js](https://img.shields.io/badge/Next.js_16-000000?style=flat-square&logo=nextdotjs&logoColor=white)
![React](https://img.shields.io/badge/React_19-61DAFB?style=flat-square&logo=react&logoColor=black)
![TypeScript](https://img.shields.io/badge/TypeScript-3178C6?style=flat-square&logo=typescript&logoColor=white)
![Tailwind CSS](https://img.shields.io/badge/Tailwind_CSS_4-06B6D4?style=flat-square&logo=tailwindcss&logoColor=white)
![Base UI](https://img.shields.io/badge/Base_UI-111111?style=flat-square)
![Vitest](https://img.shields.io/badge/Vitest-6E9F18?style=flat-square&logo=vitest&logoColor=white)

### 백엔드

![.NET](https://img.shields.io/badge/.NET_10-512BD4?style=flat-square&logo=dotnet&logoColor=white)
![ASP.NET Core](https://img.shields.io/badge/ASP.NET_Core_Minimal_API-512BD4?style=flat-square&logo=dotnet&logoColor=white)
![EF Core](https://img.shields.io/badge/EF_Core_10-512BD4?style=flat-square)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL_+_pgvector-4169E1?style=flat-square&logo=postgresql&logoColor=white)
![OpenTelemetry](https://img.shields.io/badge/OpenTelemetry-000000?style=flat-square&logo=opentelemetry&logoColor=white)
![xUnit](https://img.shields.io/badge/xUnit_+_Testcontainers-5E1F87?style=flat-square)

### AI

![Python](https://img.shields.io/badge/Python_3.12-3776AB?style=flat-square&logo=python&logoColor=white)
![FastAPI](https://img.shields.io/badge/FastAPI-009688?style=flat-square&logo=fastapi&logoColor=white)
![NVIDIA](https://img.shields.io/badge/NVIDIA_NIM_Nemotron-76B900?style=flat-square&logo=nvidia&logoColor=white)
![Cloudflare](https://img.shields.io/badge/Cloudflare_Workers_AI-F38020?style=flat-square&logo=cloudflare&logoColor=white)
![uv](https://img.shields.io/badge/uv-DE5FE9?style=flat-square&logo=uv&logoColor=white)
![pytest](https://img.shields.io/badge/pytest-0A9EDC?style=flat-square&logo=pytest&logoColor=white)

### 인프라

![Netlify](https://img.shields.io/badge/Netlify-00C7B7?style=flat-square&logo=netlify&logoColor=white)
![Render](https://img.shields.io/badge/Render-000000?style=flat-square&logo=render&logoColor=white)
![Supabase](https://img.shields.io/badge/Supabase-3FCF8E?style=flat-square&logo=supabase&logoColor=white)
![Docker](https://img.shields.io/badge/Docker-2496ED?style=flat-square&logo=docker&logoColor=white)
![GitHub Actions](https://img.shields.io/badge/GitHub_Actions-2088FF?style=flat-square&logo=githubactions&logoColor=white)

<br>

## 🏗️ 시스템 구조

![시스템 구조](../../docs/images/architecture.webp)

- .NET Workflow가 업무 상태, 단계 재시도, 초안 저장, 사람 승인과 알림을 맡습니다. 워커는 `FOR UPDATE SKIP LOCKED`로 대기 단계를 가져오고, 결과를 저장할 때 해당 시도의 소유권을 확인합니다.
- Python 영향 분석의 기본값은 읽기 전용 도구를 쓰는 `legacy` 루프입니다. `AGENT_RUNTIME=langgraph`를 켜면 Python `/analyze`의 모델 판단, 원문 조회, 검증 노드를 PostgreSQL에 기록하고 완료한 노드부터 이어갑니다. 검토 채팅은 대화를 저장하지 않습니다. [활성화와 롤백 절차](../../docs/deploy.md#영향-분석-체크포인트-운영)
- 기존 코드는 횟수와 시간이 제한된 단일 도구 루프여서 별도 실행 프레임워크 없이 처리할 수 있었습니다. 처음 그 방식을 선택한 이유는 당시 문서에서 확인되지 않습니다. 이번 변경은 노드 재개를 추가하고, 원문 확보와 인용 검증은 두 분석 모드에 적용합니다. 검토 화면에서는 기존 발췌와 출처 링크 옆의 ‘추가 원문 보기’에서 저장된 구절을 확인할 수 있습니다. [설계와 검증 범위](../../docs/features/agent-reliability/design.md)
- 법제처가 `<P>…</P>`로 표시한 공식 변경 구간은 근거 본문과 따로 저장합니다. 크리틱 2단이 읽는 근거 본문에는 표시가 섞이지 않고, 화면은 이 구간으로 바뀐 글자를 강조합니다.
- AI 서비스는 .NET API만 부를 수 있습니다. 공유 토큰(`X-Ai-Token`)이 없으면 `/health` 말고는 401입니다. 공개 데모의 채팅 할당량과 키를 우회하지 못하게 하려는 것입니다.
- .NET의 AI 클라이언트는 FastAPI의 OpenAPI 문서에서 생성합니다. CI가 다시 생성해 커밋과 다르면 실패하므로 두 서비스의 계약이 어긋나면 빌드에서 걸립니다.

<br>

## 🌐 인프라 구조

![인프라 구조](../../docs/images/infrastructure.webp)

| 구성 | 위치 | 역할 |
| --- | --- | --- |
| 웹 (`lexwatch-web`) | Netlify | Next.js 화면 |
| AI 서비스 (`lexwatch-ai`) | Render free, Singapore, Docker | 분류, 영향 분석 에이전트, 크리틱 3단, 검토 보조 |
| API (`lexwatch-api`) | Render free, Singapore, Docker | Workflow 엔진, 크리틱 1단과 2단, 승인과 알림 |
| DB | Supabase PostgreSQL + pgvector, ap-southeast-1 | 세션 풀러로 연결 |
| 외부 | 국가법령정보센터 Open API, 국회 열린국회정보 API, NVIDIA NIM, Cloudflare Workers AI, Groq | 법령 수집, 국회 발의 법안 수집, 모델 호출(앞 공급자가 실패하면 다음으로) |

<br>

## 🚢 배포 프로세스

![배포 프로세스](../../docs/images/cicd.webp)

`main`에 머지하면 배포까지 자동으로 진행됩니다.

1. PR과 push마다 `ci` 워크플로가 다섯 가지를 검사합니다: .NET 테스트, Python 테스트, AI 클라이언트 계약 비교, 웹 타입 검사와 린트와 테스트와 빌드, Docker 이미지 세 종 빌드.
2. 다섯 검사가 모두 통과해야 배포가 시작됩니다. 테스트가 실패하면 웹, AI 서비스, API 어느 것도 배포하지 않습니다.
3. 웹은 `deploy-web` 잡이 Netlify CLI(`netlify deploy --build --prod`)로, API와 AI 서비스는 `deploy-render` 잡이 Render CLI(`render deploys create --commit --wait`)로 배포합니다. 2026-11-21 Vercel 팀이 같은 팀의 다른 프로젝트 사용량으로 공정 사용 한도에 걸려 멈춘 뒤 옮겼습니다([런북](../../docs/deploy.md)).
4. API는 기동하면서 DB 마이그레이션을 적용합니다. 각 잡은 공개 주소가 응답하는지(API는 `/health`가 새 커밋을 돌려주는지) 확인하고 끝납니다.

| 워크플로 | 시점 | 하는 일 |
| --- | --- | --- |
| `ci` | push, PR | 위 다섯 검사. `main` push에서 모두 통과하면 API 배포와 확인 |
| `collect` | 매일 07:13 KST 예약, 빠질 때를 대비해 09:13에 한 번 더(GitHub 예약 실행은 몇 시간 늦게 시작되기도 함) | 두 작업이 따로 돈다. `collect` 작업은 잠든 API와 AI 서비스를 깨우고(`POST /jobs/wake-ai`) `POST /jobs/collect`로 법령을 수집한 뒤, 수집이 만든 실행이 끝날 때까지 감시하고 실패하거나 25분 안에 끝나지 않으면 잡을 실패로 끝내고 `ops-alert` 이슈로 알린다. `bills` 작업은 `POST /jobs/collect-bills`로 국회 발의 법안을 모은다(서버 120초 상한, 다시 시도하지 않음) |
| `reset-demo` | 매일 04:00 KST | `POST /jobs/reset-demo`로 재현 예시와 채팅 할당량 재생성 |

토큰 교체, 시크릿 준비, 수동 배포 절차는 [배포 런북](../../docs/deploy.md)에 있습니다.

<br>

## 🔁 서비스 흐름과 실패 처리

![서비스 흐름](../../docs/images/user-flow.webp)

한 번의 수집이 개정 건마다 실행 하나를 만들고, 관련 실무그룹마다 승인 단위(그룹 검토)가 생깁니다.

| 단계 | 하는 일 | 실패 처리 |
|---|---|---|
| 1. 수집 | 기간 내 공포 법령 목록 조회, 원문 저장 | 지수 백오프 3회. 결과 0건이 사흘 이어지면 이상 신호 |
| 2. 중복 제거 | 법령 ID, 공포일, 시행일로 멱등 키 | |
| 3. 조문 확보 | 신구조문 또는 현행 조문과 개정 조문을 근거 저장소에 조문 단위로 저장. 법제처 변경 구간도 함께 저장 | 3회 재시도 후 실행 `failed`, 관리자 화면에서 다시 실행 |
| 4. 분류 | 그룹별 관련성과 신뢰도 | 429는 재시도 시각 뒤 재시도. 422는 1회 재시도 후에도 실패하면 실행 `failed`(오류 코드 `LLM_OUTPUT_INVALID`) |
| 5. 영향 분석 | 관련 그룹마다 에이전트가 초안 작성 | 120초 타임아웃. 근거가 부족하면 초안 없이 `needs_review`(반려만 가능) |
| 6. 크리틱 1단 | 인용 근거 ID가 근거 저장소에 있는가, 문장마다 인용이 있는가 | 표시 후 `needs_review` |
| 7. 크리틱 2단 | 조문번호, 날짜, 금액과 기간, 비율이 원문과 맞는가 | 표시 후 `needs_review` |
| 8. 크리틱 3단 | 결론이 근거를 넘었는가(과잉해석) | 규칙 ID와 문장 표시 후 `needs_review` |
| 9. 승인 대기 | 승인, 수정 후 승인, 반려. 승인자와 수정 전후를 기록 | 승인 직전에 크리틱 1단과 2단을 다시 돌린다. 적발이 있으면 변호사가 적발 수를 확인해야 승인되고, 확인한 수가 승인 기록에 남는다 |
| 10. 알림 | 승인된 그룹의 안내를 데모 알림함으로 발송 | 3회 재시도. 실패하면 관리자 알림을 남기고 실행 `failed`. 발송 실패가 승인을 되돌리지 않으며 알림만 다시 실행 |

분류 신뢰도가 높으면 다음 단계로, 중간이면 분석하되 검토 필요로 표시하고, 낮으면 그 그룹을 "관련 없음"으로 닫고 이유를 남깁니다.

<br>

### 실행 타임라인과 운영 현황

실패 처리가 실제로 어떻게 돌았는지 화면으로 봅니다([명세](../../docs/features/ops-visibility/spec.md)).

- **실행 타임라인**: 실행 상세의 "타임라인" 탭은 단계마다 시작 시각과 소요 시간으로 가로 막대를 그립니다(Temporal 타임라인, Langfuse 워터폴 참고). AI 단계와 규칙 단계를 색과 배지로 나누고, 실패는 빗금과 오류 코드로, 재시도는 "시도 N"으로 보입니다. 1분 넘게 쉰 구간은 접어서 몇 시간 뒤의 다시 실행도 한 화면에 들어옵니다.
- **운영 현황**(관리자): 최근 7, 14, 30일의 실행 수, 다시 시도한 끝의 단계 최종 실패율, 최종 공급자 기준 AI 처리와 규칙 대체, 적발 있는 초안 비율, 결정 대기를 한 화면에 둡니다. 표본이 작은 데모 데이터라 모든 비율과 소요 시간 옆에 분모와 표본 수를 적습니다.

<br>

## 🔍 크리틱 3단과 평가

![크리틱: AI 초안을 검사하는 자동 검수자](../../docs/images/critic.webp)

**크리틱은 AI가 쓴 초안을 변호사에게 넘기기 전에 자동으로 검사하는 단계입니다.** 로펌에서 시니어 변호사가 주니어 변호사의 초안을 검수하며 보는 세 가지를 차례로 확인합니다. 문장마다 근거가 달려 있는지, 숫자와 날짜가 원문과 같은지, 결론이 근거보다 앞서 나가지 않았는지입니다. AI 초안은 문장이 매끄러워도 근거에 없는 말을 하거나 금액을 틀릴 수 있어서 이 검사를 따로 둡니다.

크리틱은 초안을 고치거나 버리지 않습니다. 걸린 문장에 사유를 붙이고 초안을 "검토 필요"로 올려서, 변호사가 어디부터 의심해야 하는지 알려 줄 뿐입니다. 승인 직전에는 변호사가 고친 초안으로 1단과 2단을 한 번 더 돌립니다.

| 단 | 보는 것 | 모델 |
|---|---|---|
| 1단 결정 규칙 (.NET) | 문장마다 인용이 있고 인용 ID가 근거 저장소에 있는지 | 쓰지 않음 |
| 2단 원문 대조 (.NET) | 조문번호, 시행일, 공포일, 기간과 금액, 비율(`100분의 50` = `50%`)이 원문과 맞는지 | 쓰지 않음 |
| 3단 과잉해석 판정 (Python) | 근거와 숫자가 맞아도 결론이 근거를 넘었는지 | Nemotron, 여기서만 |

과잉해석 규칙은 다섯 개입니다. OC-01 경과규정 없이 시행일 이전 계약에 적용된다고 단정, OC-02 하위법령이 없는 위임 조항을 구체적 의무로 기술, OC-03 판례 하나를 일반 원칙처럼 기술, OC-04 "반드시", "모든"으로 범위 확장, OC-05 벌칙과 과태료 금액을 개정 전 조문에서 인용.

**평가 수치** (`eval/critic_cases.jsonl` 20건: 과잉해석 13, 정상 7. 결과는 `eval/results/`)

근거는 2026-11-19에 녹화한 실제 법령(근로기준법, 개인정보 보호법, 전자금융거래법, 동물보호법 신구조문)과 대법원 판례 두 건입니다(`fixtures/lawapi/recorded/current/`, 케이스 생성은 `scripts/build_critic_cases.py`). 과잉해석이 둘째나 셋째 문장에 있는 여러 문장 초안 3건을 포함합니다.

| 모드 | 적발 | 규칙 ID 정확 | 거짓 양성 |
|---|---|---|---|
| 규칙 있음 (패턴 대체 구현) | 11 / 13 | 11 / 13 | 정상 7건 중 0건 |
| Cloudflare 실호출, 규칙 있음 (gpt-oss-120b, [결과](../../eval/results/critic_rules_cloudflare-workers-ai_2026-11-20.json)) | 13 / 13 | 13 / 13 | 정상 7건 중 0건 |
| Cloudflare 실호출, 규칙 없음 ([결과](../../eval/results/critic_norules_cloudflare-workers-ai_2026-11-20.json)) | 11 / 13 | 해당 없음 | 정상 7건 중 2건 (3건) |
| NVIDIA 실호출 | 측정 예정 | | |

이 수치는 이렇게 읽어야 합니다.

- **패턴 규칙이 놓친 2건은 실제 데이터가 드러낸 약점입니다.** 동물보호법 제101조 개정은 과태료 단계가 한 칸씩 올라, 개정 전 금액(300만원, 50만원)이 개정 후 다른 항에 그대로 남습니다. "금액이 신조문에 없으면 적발"하는 규칙으로는 잡을 수 없어 모델 판정(3단)이 맡아야 합니다. 예시 조문으로 만든 이전 케이스에서는 보이지 않던 문제입니다. 실제로 Cloudflare 모델에 규칙을 주면 이 2건을 잡았고, 규칙 없이 판정하면 같은 2건을 놓쳤습니다.
- **규칙을 주지 않으면 정상 문장도 걸립니다.** 규칙 없음 모드는 정상 7건 중 2건에 거짓 양성을 냈습니다. 서비스가 규칙 있음 모드로 도는 이유입니다.
- 근거는 실제지만 초안 문장은 규칙을 만든 사람이 썼습니다. 일반화 성능을 뜻하지 않습니다.
- NVIDIA 실호출 결과는 키를 넣은 뒤 같은 케이스로 측정합니다. 예시 조문 16건으로 2026-11-17에 잰 이전 결과는 [규칙 있음](../../eval/results/critic_rules_nvidia-nim_2026-11-17.json) 10/10, [규칙 없음](../../eval/results/critic_norules_nvidia-nim_2026-11-17.json) 10/10(거짓 양성 1건)이었습니다.

**조문 하이브리드 검색** ([명세](../../docs/features/hybrid-rag/spec.md), [결과](../../eval/results/retrieval_bge-m3_2026-11-22.json))

분석 에이전트에 근거 전체(공개 데모 135건) 대신 변경 조문과 검색 상위 8건을 보냅니다. 검색은 PostgreSQL 한 쿼리 안에서 BM25(토큰 배열 집계, `ai/app/rag/lexical.py`와 점수까지 같음)와 pgvector 코사인(Cloudflare `bge-m3`)을 RRF로 합칩니다. 녹화 법령 3개에 대한 질의 36건으로 쟀습니다.

| 모드 | recall@5 | recall@10 | MRR | 실무자 표현(17건) recall@10 |
|---|---|---|---|---|
| BM25 | 0.79 | 0.86 | 0.74 | 0.74 |
| 벡터(bge-m3) | 0.96 | 0.99 | 0.91 | 1.00 |
| 하이브리드(RRF) | 0.92 | 0.96 | 0.92 | 0.94 |

- 하이브리드는 BM25보다 11건에서 낫고 1건에서 못합니다. 운영 기본값은 하이브리드입니다. 벡터만 쓰는 쪽이 재현율이 조금 높지만, 무료 한도 소진처럼 임베딩을 못 받으면 결과가 0건이 되고 하이브리드는 BM25로 계속 동작하기 때문입니다.
- 질의와 정답은 작성자가 녹화 법령을 보고 썼습니다. 일반 벤치마크가 아닙니다.

<br>

## 🟢 NVIDIA 연동과 검증 수준

| 연동 | 수준 |
|---|---|
| NIM 채팅 (Nemotron) | 실행 검증 |
| Cloudflare Workers AI 채팅 (gpt-oss-120b) | 실행 검증 (2026-11-20 크리틱 평가 20건 실호출) |
| 임베딩 (Nemotron Embed) | 실행 검증, 2,048차원 |
| 리랭커 (Nemotron Rerank) | 녹화 테스트 |
| NeMo Guardrails | 문서만 (실제로 도는 것은 결정적 입력 규칙) |
| 사내 NIM 배포 | 문서만 |
| 국가법령정보센터 수집 | 실행 검증 (2026-11-19부터 매일 실수집) |

- **실행 검증**: 실제 엔드포인트를 호출해 응답을 확인함.
- **녹화 테스트**: 재구성한 응답이나 가짜 전송 계층으로 우리 코드의 처리를 확인함.
- **문서만**: 절차나 설정을 적기만 했음.

AI 서비스는 값이 있는 NVIDIA NIM, Cloudflare Workers AI(무료 하루 10,000 Neurons), Groq(무료 등급)를 이 순서로 묶어, 앞 공급자가 한도 초과나 장애로 실패하면 같은 요청을 다음으로 넘깁니다. Cloudflare와 Groq는 같은 `gpt-oss-120b`라 넘어가도 판정 성향이 비슷합니다. 모두 없으면 대체 구현을 씁니다([교체 명세](../../docs/features/llm-failover/spec.md)). 화면의 출처 라벨은 "누가 만들었나"를 AI(보라), 규칙(청록), 사람(자주), 재현(점선) 네 종류로 보이고, AI 라벨 글자에 처리한 공급자(`AI NVIDIA`, `AI Cloudflare`, `AI Groq`)를 적어 다른 공급자를 NVIDIA라고 표시하지 않습니다. Cloudflare Workers AI는 처리한 고객 데이터를 학습에 쓰지 않는다고 공식 문서에 밝히고 있습니다([명세](../../docs/features/cloudflare-ai/spec.md)). 근거와 한계는 [docs/nvidia-integration.md](../../docs/nvidia-integration.md), 사내 배포 절차는 [docs/on-prem-nim.md](../../docs/on-prem-nim.md)(실행 검증하지 않음)에 있습니다.

<br>

## 🎨 디자인 시스템

![디자인 시스템](../../docs/screenshots/07-design-system.png)

로펌 직원이 긴 법령 문장을 오래 읽고, 근거를 확인한 뒤 승인하는 흐름에 맞춘 디자인 시스템입니다. v2(2026-11-25)에서 Harvey, Legora 같은 법률 AI 도구의 절제된 편집 디자인으로 바꾸고 다크 모드를 넣었습니다. 앱의 [`/design-system`](https://lexwatch-web.netlify.app/design-system) 화면에서 두 테마의 토큰과 부품을 나란히 볼 수 있습니다.

- **누가 썼나와 맞나를 나눈다**: 출처 라벨(AI, 규칙, 사람, 재현)은 상태 색을 쓰지 않는 분류이고, 문장별 검증 상태(검사 통과, 확인 필요, 검사 전)는 다른 부품입니다. "검사 통과는 맞다는 뜻이 아니에요"를 화면에 적습니다.
- **대비는 테스트가 지킨다**: 색 값은 `web/src/styles/tokens.css`의 밝은 블록과 어두운 블록에만 있고, 화면 코드는 테마를 모릅니다. 테스트가 두 테마의 색 쌍을 WCAG 2.2 AA로 검사하고, 빌드 뒤 최종 CSS도 다시 확인합니다.
- **문서처럼 읽힌다**: 제목은 Noto Serif KR, 본문은 Pretendard 17px과 줄높이 30px, 한 줄 최대 40em.
- **키보드로 반복 작업**: `j`/`k`, `]`/`[`, `a`, `e`, `r`, `?`, `⌘K` 명령 팔레트. 글자 키는 물리 키로 판정해 한글 입력기가 켜져 있어도 동작하고, 입력창과 한글 조합 중에는 무시합니다.
- **영어 상태값을 내보내지 않는다**: 백엔드 열거형을 한국어 라벨로 바꾸고, 테스트가 `Enums.cs`를 읽어 빠진 라벨을 잡습니다.

| <img src="../../web/public/mascot/lex-empty-queue.webp" width="120" alt=""> | <img src="../../web/public/mascot/lex-empty-inbox.webp" width="120" alt=""> | <img src="../../web/public/mascot/lex-waking.webp" width="120" alt=""> | <img src="../../web/public/mascot/lex-error.webp" width="120" alt=""> |
| :---: | :---: | :---: | :---: |
| 승인 대기 없음 | 알림 없음 | 서버 깨우는 중 | 불러오기 실패 |

마스코트 **렉스**는 매일 아침 개정을 지켜보는 부엉이입니다. v2부터 헤더는 평면 로고를 쓰고, 렉스는 빈 화면과 잠든 서버를 깨우는 대기 화면, 오류 화면에서만 120px 이하로 나옵니다. 서버가 깨어 있는데 응답이 늦으면 렉스 대신 스켈레톤을 보입니다. v2의 명세, 설계, 외부 조사, EGM 검토 기록은 [docs/features/design-system-v2/](../../docs/features/design-system-v2/)에, v1은 [docs/features/design-system/](../../docs/features/design-system/)에 있습니다.

<br>

## 🚀 로컬에서 시작하기

### 준비물

- Docker (compose v2)
- 테스트까지 돌리려면 .NET SDK 10, uv, pnpm

### 실행

키 없이 전체가 뜹니다. LLM은 대체 구현, 검색은 lexical, 재현 실행이 시드됩니다.

```bash
docker compose up --build          # 데이터 볼륨까지 지우려면 docker compose down -v
```

| 주소 | 용도 |
| --- | --- |
| `http://localhost:3000` | 웹 |
| `http://localhost:5080` | .NET API |

- 구형 Docker(20.10)라면 `export DOCKER_API_VERSION=1.41`이 필요할 수 있습니다. 이미지 조회가 멈추면 빈 `DOCKER_CONFIG` 디렉터리를 지정합니다([docs/deploy.md](../../docs/deploy.md) 참고).
- 실제 키를 쓰려면 저장소 루트 `.env`에 `NVIDIA_API_KEY`, `LAW_OC`를 적습니다(커밋하지 않습니다. 이름과 기본 모델은 `.env.example` 참고).

### 테스트

```bash
cd ai && uv run pytest                      # AI 서비스 124건
cd web && pnpm test                         # 화면 348건(두 테마 대비, 라벨, 출처, 신구 대조, 근거 연결, 단축키, 테마 스크립트 포함)
export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH
make test-backend                           # .NET 317건, Testcontainers라 Docker 필요
make eval-critic                            # 크리틱 평가, 결과를 eval/results에 저장
```

### 디렉터리 구조

```
lexwatch/
├── backend/    .NET 10 API, Workflow 엔진, 크리틱 1단과 2단
├── ai/         FastAPI AI 서비스, 분류, 에이전트, 크리틱 3단, 검토 보조
├── web/        Next.js 화면과 디자인 시스템
├── eval/       크리틱 평가 케이스와 결과
├── fixtures/   녹화한 외부 응답과 재현 데이터
├── scripts/    클라이언트 생성, 평가, 법령 API 녹화, 마스코트 처리
└── docs/       배포 런북, NVIDIA 연동 기록, 설계 문서, 기능별 명세(features/)
```

<br>

## 🚧 하지 않은 것과 향후 계획

- 입법예고 수집: 국민참여입법센터 API는 이용 승인이 필요해 아직 붙이지 않았습니다. 법안 레이더의 데이터 모델은 출처를 나눠 두어 승인 뒤 같은 화면에 붙일 수 있습니다. 본문이 첨부 파일(HWP, PDF)이라 근거 대조는 하지 않습니다.
- 정부 제출 법률안과 공포 전 법안의 AI 요약: 하지 않았습니다.
- 시행일 캘린더: 승인한 개정의 시행일을 그룹별 달력으로 보이고 Outlook 캘린더(.ics)로 내보내는 기능을 조사만 했습니다(Ogletree Deakins Compliance Calendar 참고).
- AI 표시 확대: 나가는 알림 본문에 "AI 초안, 변호사 검토 승인"을 적는 일(인공지능기본법의 결과물 표시)과 문장 단위로 AI 작성과 변호사 수정을 나누는 일은 하지 않았습니다.
- AI 호출 단위 기록: 운영 현황의 AI 처리는 단계 기록의 최종 공급자 기준이라, 대체 경로에서 실패한 앞선 시도와 에이전트 안의 여러 호출은 세지 않습니다.
- 사내 NIM 실배포: 문서만 있고 실행하지 않았습니다.
- OpenShell로 에이전트의 아웃바운드를 제한하는 구성: 하지 않았습니다.
- OC-05 패턴 규칙 보강: 과태료 단계가 바뀐 개정에서 개정 전 금액 인용을 잡도록 항 번호까지 대조할 예정입니다.
- 판례 전문 검색, 범용 법률 챗봇, 실제 사건이나 의뢰인 데이터, 회원 체계는 범위 밖입니다.

<br>

## 📚 출처

- ReRoute (NVIDIA Korea Agentic AI Hackathon 본선 진출 10팀 중 하나, 팀 저장소): NIM 어댑터의 재시도와 `Retry-After` 처리, 텍스트 도구 호출 파싱, 에이전트 가드레일 방식을 참고했습니다.
- FlyGate (팀 저장소): 크리틱 3단 설계를 참고했습니다. 법률 도메인에 맞게 새로 구현했고 코드는 옮기지 않았습니다.
- 법령 데이터는 국가법령정보센터 Open API에서 가져옵니다.
- 디자인 시스템은 IBM Carbon, GOV.UK, Atlassian, KRDS의 공개 지침을 참고했습니다([조사 기록](../../docs/features/design-system/research.md)).
- README의 배너와 구조도, 로펌 업무 위치도(`docs/images/`), 마스코트 렉스(`web/public/mascot/`)는 Codex CLI 내장 이미지 생성으로 만들었습니다. 마스코트 프롬프트는 [assets.md](../../docs/features/design-system/assets.md)에 있습니다.
- README 구성은 [우아한테크코스 팀 프로젝트](https://github.com/woowacourse-teams)들의 README를 참고했습니다.

<br>

## 👤 만든 사람

| <a href="https://github.com/hyunolike"><img src="https://github.com/hyunolike.png?size=160" width="100" height="100" alt="hyunolike GitHub 프로필"></a> |
| :---: |
| [hyunolike](https://github.com/hyunolike) |
| 백엔드, AI, 웹, 디자인 |
