<p align="center">
  <img src="docs/images/hero-deep-agents-2026-12-09.png" alt="LexWatch: 법령 개정에서 근거 있는 검토 초안까지. 원문을 읽는 부엉이와 .NET, Python, LangGraph, Deep Agents 기술 표시" width="100%">
</p>

# LexWatch

**법령 개정의 영향 분석과 의뢰 접수를 돕는 법률 업무지원 서비스입니다.**

법령이 바뀌면 AI가 공개 원문을 조사하고 영향 분석 초안을 준비합니다. 변호사는 초안과 근거를 대조해 수정하거나 승인 또는 반려합니다.

의뢰 접수는 **가상 메일 9개 사례**와 **본인 Gmail로 고정 시험 메일을 보내는 개인 체험**으로 나뉩니다. 기존 사건의 연락은 담당자에게 전달하고, 신규 의뢰는 의뢰인과 상대방의 수임·상담 관계를 확인해 보완과 심사로 연결합니다. 접수 자료를 법령 분석 AI에 전달하지 않습니다.

[**서비스 열기**](https://lexwatch-web.netlify.app) · [**업무지원 체험**](https://lexwatch-web.netlify.app/intake) · [36초 소개 영상](https://lexwatch-web.netlify.app/intro.mp4) · [개발 및 배포 이력](docs/history/README.md) · [이번 개편 전 README](docs/history/README-before-gmail-experience-2026-12-09.md)

## 현재 제공하는 기능

| 업무 | 자동으로 처리하는 일 | 사람이 확인하는 일 |
|---|---|---|
| 법령 개정 검토 | 공포 법령 수집, 관련 그룹 분류, 공개 원문 조사, 초안과 자동 검사 | 원문 대조, 수정, 승인과 반려. 추가 검토 대상은 파트너 최종 승인 |
| 의뢰 접수 체험 | 가상 사례의 관계 검사와 알림, Google 연결 후 본인에게 시험 메일 발송 및 INBOX 수신 확인 | 가상 심사와 보완, 과거 이력 검토, 제한 결정과 처리 완료 |
| 검색 비교 | 같은 질문에 대한 기존 토큰과 Kiwi, BM25와 저장 벡터 검색 결과 표시 | 정답 근거의 순위와 본문, 토큰 차이를 비교 |
| 대응 업무 관리 | 기한 임박·초과 분류와 내부 알림, 업무 변경 이력 저장 | 승인된 검토에서 업무 생성, 가상 담당자와 내부 기한 지정, 완료·취소·재개 |

**대응 업무 관리**는 `/response-tasks`에서 최종 승인된 검토를 업무로 연결합니다. 법령 대표 시행일,
사람이 확인한 적용일과 내부 기한을 따로 관리하고, 완료 근거와 변경 전후 값을
기록합니다. 생성 재전송과 동시 수정, 기한 알림 중복을 처리하며 공개 데모 업무는
일일 초기화 때 삭제됩니다. [명세와 설계](docs/features/response-tasks/design.md) ·
[검증 기록](docs/features/response-tasks/reviews/validation.md) ·
[main 검사와 배포 이력](https://github.com/hyunolike/lexwatch/actions/workflows/ci.yml?query=branch%3Amain)

법령 영향 분석은 **Deep Agents**로 운영하며 LangGraph의 완료 지점 저장과 재개를 사용합니다. 의뢰 접수는 **.NET의 관계 규칙과 사람 심사**로 처리합니다. 별도 `langgraph`와 `legacy` 분석 모드는 복귀 경로로 유지합니다.

업무지원은 [PR #61](https://github.com/hyunolike/lexwatch/pull/61)로 구현해 `46e3bbc`에서 처음 운영에 반영했습니다. [해당 배포 CI](https://github.com/hyunolike/lexwatch/actions/runs/48239582639)의 웹·API·AI 배포와 운영 샘플을 확인했습니다. Deep Agents는 기존 Groq 모델 선택을 유지했습니다. [분석 운영 전환 기록](docs/features/deep-agents/reviews/2026-12-09-production-activation-v2.md)

공개 데모는 로그인 없이 볼 수 있습니다. 실제 Gmail 체험은 Google 테스트 계정 연결이 필요하며 최대 20분 동안 개인 접수함을 제공합니다. **현재 구현과 로컬 검증을 마쳤으며 Google Web OAuth 설정과 실제 송수신 확인은 진행 중입니다.** 실제 고객 자료 입력과 임의 상대방 발송은 제공하지 않습니다.

[화면 둘러보기](#화면-둘러보기) · [시스템 구조](#시스템-구조) · [업무지원](#의뢰-접수와-관계-확인) · [에이전트의 변화](#에이전트의-변화) · [분석 실행과 복구](#분석-실행과-복구) · [검증 결과와 한계](#검증-결과와-한계) · [로컬 실행](#로컬에서-실행하기)

## 화면 둘러보기

로그인 없이 **변호사 / 파트너 / 관리자** 역할을 바꿔 볼 수 있습니다. 무료 서버의 첫 접속에는 약 1분이 걸릴 수 있습니다.

1. **승인 대기함에서 초안을 고릅니다.** 그룹별 검토 대상과 자동 검사에서 발견한 문제를 확인합니다.
2. **초안의 문장을 원문과 대조합니다.** 인용을 누르면 근거와 개정 전후 조문을 확인할 수 있습니다. 검토 보조 채팅에는 현재 검토 건에 관한 질문을 할 수 있습니다.
3. **승인 과정을 확인합니다.** 승인, 수정 후 승인, 반려를 기록합니다. 추가 검토 대상은 파트너 최종 승인을 거쳐 데모 알림함에 표시합니다.
4. **업무지원에서 샘플을 접수합니다.** 파트너로 관계를 심사한 뒤 변호사로 전환해 배정된 접수와 내부 알림을 확인합니다.

| 승인 대기함 | 초안과 근거 대조 |
|---|---|
| ![그룹별 초안과 검토 상태를 보여 주는 실제 승인 대기함 기록](docs/screenshots/01-approval-queue.png) | ![초안과 원문을 나란히 보여 주는 실제 검토 화면 기록](docs/screenshots/02-draft-detail.png) |

스크린샷은 기존 실제 화면 기록입니다. 관리자는 실행 이력에서 단계별 실패와 재시도, 소요 시간과 모델 공급자를 확인할 수 있습니다. **법안 레이더**에서는 관심 법률의 발의 개정안 진행 단계를 살펴볼 수 있으며, 공포 전 법안의 AI 영향 분석은 수행하지 않습니다. [전체 화면과 사용 가이드](docs/history/README-before-refresh-2026-12-08.md#3분-사용-가이드)

## 무료 검색 비교

[검색 비교 화면](https://lexwatch-web.netlify.app/search-lab)에서 법령과 질문 유형을 고르고 검색 방식을 바꿔 보세요. 상위 10개 근거의 정답 표시를 확인하고 조문을 누르면 실제 검색 청크 본문이 열립니다. 검색창은 준비된 질문 목록을 찾는 용도입니다.

공개 녹화 법령 3개와 작성자 질문 36개를 **Kiwi와 ir-measures**로 미리 계산했습니다. 저장된 BGE-M3 벡터를 재사용하므로 비교 화면에서 임베딩이나 LLM API를 호출하지 않습니다. 로컬 재계산에도 새 API 호출은 없으며, 도구 설치와 서버 운영에는 저장 공간과 실행 자원이 필요합니다.

| 검색 방식 | 정답 근거 회수율 Recall@10 | 순위 품질 nDCG@10 | 첫 정답 순위 MRR@10 |
|---|---:|---:|---:|
| BM25 / 기존 어절·바이그램 | 86.1% | 0.750 | 0.738 |
| BM25 / Kiwi 형태소 | 77.8% | 0.666 | 0.656 |
| Dense / 저장 벡터 | 98.6% | 0.911 | 0.907 |
| Hybrid / 기존 토큰 | 95.8% | 0.901 | 0.918 |
| Hybrid / Kiwi | 95.8% | 0.828 | 0.813 |

이번 질문셋에서는 Kiwi가 기존 검색보다 좋아지지 않았습니다. 운영 검색 기본값은 유지하고, 결과가 달라지는 질문과 근거를 확인하는 실험 기능으로 제공합니다. 같은 법령 안에서 검색하며 세 기본 경로는 운영 SQL과 36개 질문의 순위를 대조했습니다. 이 수치는 현행 법률의 정확도나 AI 답변 정확도를 뜻하지 않습니다. 예전 평가의 MRR과 이번 MRR@10은 집계 범위가 달라 그대로 비교하지 않습니다.

[명세와 범위](docs/features/free-retrieval-lab/spec.md) · [재계산 방법](ai/README.md) · [검증 기록](docs/features/free-retrieval-lab/reviews/2026-12-13-validation.md) · [전체 기술 조사와 개선안](docs/research/ai-pipeline-2026-12-12.md). 전체 개선안의 후보 기술 가운데 이번에 구현한 범위는 검색 비교와 Kiwi, ir-measures입니다.

## 의뢰 접수와 관계 확인

[업무지원](https://lexwatch-web.netlify.app/intake)에서 **가상 메일 9개 사례**로 접수부터 심사와 담당자 알림까지 살펴볼 수 있습니다. 고객의 메일이라고 바로 배정하면 상대방의 수임 관계를 놓칠 수 있습니다. 반대로 상대방이 보냈다는 이유만으로 차단하면 기존 사건의 업무 연락을 놓칩니다.

### 두 가지 체험 방식

![로그인 없는 가상 메일 체험과 Google 연결 뒤 본인 주소로 발송하고 INBOX 수신을 확인하는 개인 체험. 수신 전에는 접수를 만들지 않으며 관계 검사 자료는 모두 가상이다.](docs/images/gmail-experience-modes-2026-12-09.png)

| 구분 | 가상 메일 체험 | 실제 Gmail 체험 |
|---|---|---|
| 시작 | 로그인 없이 샘플 선택 | 등록된 테스트 계정으로 Google 연결 |
| 메일 | 고정 가상 사례 9개 | 같은 사례를 본인 Gmail 주소로 실제 발송 |
| 수신 확인 | 샘플 선택으로 접수 | 해당 시험 메일의 INBOX 라벨과 고유 식별자, 마커 및 본인 주소를 대조한 뒤 접수 |
| 접수와 알림 | 데모 이용자가 공유 | 이 브라우저의 임시 연결에서만 표시 |
| 심사 | 데모 역할을 바꿔 확인 | 개인 화면에서 가상 심사자와 담당자의 처리를 함께 체험 |
| 보관 | 데모 초기화 시 정리 | 최대 20분, 로그아웃 또는 서버 재시작 시 정리 |

실제 Gmail 체험은 **Google로 연결 → 고정 본문 확인 → 실제 발송 확인 → INBOX 확인 → 가상 심사** 순서입니다. 발송 응답만 받았을 때는 ‘수신 미확인’으로 표시합니다. 타임아웃으로 발송 결과가 불명확해도 자동 재발송하지 않습니다. 2분 동안 15초 간격으로 수신을 확인하고, 이후에는 연결이 유효한 동안 수동으로 확인할 수 있습니다.

Google 동의 화면의 `gmail.readonly`는 메일함 전체를 읽을 수 있는 권한입니다. 앱은 체험에서 만든 메시지 ID나 정확한 Message-ID로 시험 메일만 조회하며 다른 메일과 첨부를 가져오지 않습니다. 받는 주소와 본문을 자유 입력할 수 없고 Google에서 확인한 본인에게만 보냅니다. 계정별 UTC 하루 발송 시도는 10회이며 실패한 시도도 포함합니다.

실제 메일 주소와 임시 Google 토큰, 개인 접수는 서버 메모리에만 보관합니다. DB에는 계정과 요청의 HMAC 식별자 및 시도 시각만 24시간 남깁니다. 연결을 종료해도 Gmail 원본과 Google에 허용한 권한은 남으며, 권한은 Google 계정에서 별도로 해제할 수 있습니다. 공개 보기 역할은 개인 체험의 접근 권한에 영향을 주지 않습니다.

**연결 가능한 대상은 Google OAuth 테스트 사용자로 등록된 계정입니다.** 일반 공개 검증을 마쳤다고 표시하지 않으며 설정이 준비되지 않으면 가상 체험을 안내합니다. [명세와 권한 조사](docs/features/gmail-experience/spec.md) · [검증 상태](docs/features/gmail-experience/reviews/2026-12-09-validation.md) · [흐름도 원본](docs/diagrams/gmail-experience-modes.mmd) · [확대 SVG](docs/diagrams/gmail-experience-modes.svg)

### 가상 메일 체험 순서

1. **파트너로 전환하고 샘플을 접수합니다.** ‘충돌 후보 없는 신규 의뢰’를 선택해 접수 목록에서 메일과 당사자를 확인합니다.
2. **심사 결과를 기록합니다.** 진행할 경우 처리 사유에서 ‘현재 검사 범위 검토 후 진행’을 선택하고 ‘심사 결과 기록’을 누릅니다. 과거 이력이 있으면 해당 기록의 관련성을 확인하는 별도 사유가 필요합니다.
3. **변호사로 전환해 배정 결과를 확인합니다.** 내부 알림과 담당 접수를 열고 읽음 표시와 접수 처리 완료를 각각 기록합니다.

같은 샘플은 모든 데모 사용자가 공유합니다. 이미 결정된 샘플을 다시 접수해도 처음 상태로 돌아가지 않으며, 데이터는 매일 초기화됩니다.

### 연락의 종류에 따른 처리

![가상 메일 접수 흐름. 기존 사건 연락은 참여 관계 확인 후 담당자에게 배정하고, 신규 의뢰는 의뢰인과 상대방의 관계를 검사한다. 제한 후보는 자동 배정을 보류하며 외부 메일은 보내지 않는다.](docs/images/client-intake-workflow-2026-12-09.png)

| 들어온 연락 | 처리 방식 |
|---|---|
| 기존 고객의 진행 문의, 상대방 대리인의 서류 | 현재 사건과 발신자의 참여 관계를 확인해 기존 담당자에게 배정 |
| 현재 관계에서 충돌 후보가 없는 신규 의뢰 | 파트너가 검사 범위를 검토하고 진행 여부 기록 |
| 같은 사건 반대편 또는 현재 고객과 대립하는 새 요청 | 자동 배정을 보류하고 파트너에게 알림. 일반 진행으로 해제 금지 |
| 과거 고객이나 상담 이력이 관련된 요청 | 이력의 관련성 검토. 자동 수임 불가 확정과 구분 |
| 같은 이름의 새 주소, 상대방 정보 누락 | 정보 보완 후 재검사. 이름이나 도메인만으로 동일인 확정 금지 |

파트너는 일치한 당사자와 사건·상담 기록, 일치 방식을 확인합니다. 과거 관계가 발견돼도 자동으로 수임 불가를 확정하지 않습니다. 같은 사건 반대편 등 현재 제한 후보는 일반 진행으로 해제할 수 없습니다. 동명이인은 정해진 가상 보완 자료가 확인한 후보만 선택할 수 있습니다.

| 화면 상태 | 의미와 다음 처리 |
|---|---|
| 정보 보완 | 당사자 확인 자료가 부족함. 허용된 자료를 보완하고 재검사 |
| 접수 검토 | 현재 검사 범위에서 후보 미발견. 파트너가 진행 여부 확인 |
| 심사 보류 | 관계 후보 발견. 파트너가 근거를 확인하고 보완 또는 제한 결정 |
| 수임 제한 | 파트너가 제한으로 처리한 접수 |
| 담당자 배정 | 확인된 기존 사건 연락 또는 심사 후 배정된 신규 접수. 변호사가 확인 |
| 처리 완료 | 배정된 접수의 처리 표시. 수임 계약 체결이나 법률 업무 완료를 뜻하지 않음 |

변호사는 배정된 접수와 현재 당사자만 확인하며 내부 상담 근거와 심사 중 기록은 보지 않습니다. 알림 읽음과 접수 완료는 별도로 기록합니다. 중복 접수는 결정과 알림을 다시 만들지 않으며, 검사 뒤 관계 정보가 바뀌거나 다른 처리가 먼저 저장되면 오래된 화면의 결정을 거절합니다.

**관계 검사는 두 모드 모두 고정 가상 자료를 사용합니다.** Google 계정을 가상 기업의 실제 의뢰인으로 확정하지 않습니다. 역할 전환은 공개 시연용이며 개인 체험은 별도 Google 연결로 접근합니다. 실제 고객정보 입력이나 상대방 회신은 제공하지 않습니다. 최종 법률 판단이나 수임 계약 체결도 자동화하지 않습니다. [명세와 국내외 조사](docs/features/client-intake/spec.md) · [검증 기록](docs/features/client-intake/reviews/2026-12-09-validation.md) · [흐름도 편집 원본](docs/diagrams/client-intake-workflow.mmd)

## 수집에서 사람 승인까지

![법령 수집, 근거 조회와 초안, 자동 검사와 사람 검토, 최종 승인 후 데모 알림함의 3D 흐름도. 근거 부족은 초안 보류로 분기하며 Deep Agents 운영 상태를 표시한다.](docs/images/workflow-deep-agents-active-2026-12-09.png)

업무의 순서는 .NET 코드로 정하고, 분석 중 필요한 원문은 AI가 읽기 전용 도구로 조회합니다.

| 단계 | 처리하는 일 |
|---|---|
| 수집과 분류 | 국가법령정보센터의 공포 법령을 수집하고 노동, 개인정보, 금융 중 관련 그룹을 분류 |
| 검색과 분석 | 변경 조문과 관련 근거를 추리고 필요한 조문, 판례와 행정규칙 원문을 조회해 초안 작성 |
| 자동 검사 | 문장의 인용, 조문 번호와 숫자, 날짜, 근거를 벗어난 해석을 확인 |
| 사람 검토 | 변호사가 원문과 대조해 수정하거나 승인 또는 반려. 추가 검토 대상은 파트너가 최종 승인 |
| 안내 | 필요한 사람 승인을 모두 받은 뒤 데모 알림함에 안내문 생성 |

**유효한 원문과 인용을 확보하지 못하면 초안을 보류합니다.** 분류 점수는 그룹 관련성이고 초안 정확도 점수가 아닙니다. 자동 검사 통과도 법률적 정답을 보장하지 않으며, 최종 판단과 승인은 사람이 맡습니다. [업무 흐름 편집 원본](docs/diagrams/workflow-deep-agents-active.mmd)

## 시스템 구조

![현재 LexWatch 구조. Next.js 서버 경유 경로와 .NET의 Google 인증, Gmail API, 20분 임시 메모리 세션과 HMAC 한도 장부를 공개 데모 및 법령 분석 AI와 분리한다.](docs/images/system-gmail-experience-2026-12-09.png)

업무지원의 관계 검사는 .NET 규칙으로 처리합니다. 실제 Gmail 체험은 같은 출처의 Next.js 서버 경유 경로, 표준 Google OIDC, 개인 메모리 세션을 사용합니다. 실제 계정과 메일 자료를 공개 접수나 Deep Agents에 전달하지 않습니다. 아래 에이전트 설명은 공개 법령 분석에 해당합니다. [현재 구조도 원본](docs/diagrams/system-gmail-experience.mmd) · [확대 SVG](docs/diagrams/system-gmail-experience.svg) · [직전 가상 접수 구조](docs/images/system-client-intake-2026-12-09.png) · [기존 분석 상세 구조](docs/images/system-production-deep-agents-2026-12-09.png)

**.NET이 업무를 진행하고, Deep Agents가 필요한 원문을 조사해 초안을 준비합니다.** 부모 에이전트가 필요에 따라 계획을 세우거나 `source-researcher`에 원문 조사를 맡깁니다. LangGraph는 이 분석 내부의 완료 지점을 저장하고 재개하는 기반입니다. 별도 `langgraph` 모드는 문제가 생겼을 때 선택할 복귀 경로로 유지합니다.

| 구성 | 맡은 일 | 기술과 운영 위치 |
|---|---|---|
| 업무 화면 | 초안과 근거 대조, 승인, 실행 이력, 샘플 접수와 심사 | Next.js 16, React 19, TypeScript, Tailwind CSS 4, Base UI / Netlify |
| 업무 API와 워커 | 법령 수집과 승인, 접수 관계 검사와 심사·배정·내부 알림 | .NET 10, ASP.NET Core, EF Core, OpenTelemetry / Render |
| AI 서비스 | 분류, 원문 조회, 영향 분석, 과잉해석 검사와 검토 보조 | Python 3.12, FastAPI, Deep Agents와 LangGraph / Render |
| 운영 모델 | 기존 모델로 도구 선택과 초안 작성, 검사 | Groq `openai/gpt-oss-120b` 명시 선택 |
| 데이터 저장소 | 법령 업무와 검색 색인, 가상 관계·접수·알림, 분석 상태 | PostgreSQL, pgvector / Supabase |
| 검사와 배포 | 테스트, API 계약 검사, Docker 빌드와 배포 | GitHub Actions, Docker, Render CLI, Netlify CLI |

브라우저는 .NET API를 직접 호출합니다. Python의 분석 결과는 .NET을 거쳐 업무 데이터로 저장합니다. 분석 체크포인트와 누적 예산은 **같은 DB 서버의 별도 `agent_runtime` 스키마**에 두고 서비스 역할의 권한을 제한했습니다. 모델에는 업무 저장이나 승인 도구를 제공하지 않습니다. [현재 구조도 편집 원본](docs/diagrams/system-client-intake.mmd) · [확대 SVG](docs/diagrams/system-client-intake.svg)

### 역할을 이렇게 나눈 이유

**.NET은 업무 상태, Python은 분석 내부의 판단을 담당합니다.** 모델이 승인이나 알림을 실행하지 않도록 경계를 뒀습니다. .NET 워커가 처리할 단계를 가져오고 재시도하며, 최종 결과 저장 전에 실행 소유권과 근거 충돌을 재확인합니다.

**검색은 키워드와 의미 검색을 함께 사용합니다.** 조문 번호와 법률 용어는 BM25로, 다른 표현은 벡터 검색으로 찾고 순위를 합칩니다(RRF). 변경 조문과 선택한 근거를 모델에 제공하는 RAG 방식이며, 임베딩을 사용할 수 없으면 키워드 검색으로 동작합니다. [검색 명세와 평가](docs/features/hybrid-rag/spec.md)

**원문과 생성된 설명을 구분합니다.** 검색 목록은 실제 본문을 확보한 근거와 다르게 취급합니다. 본문의 자료 ID, 공개 주소, 원문 해시와 사용 구절을 보존하고, 하위 에이전트의 요약이나 가상 메모는 인용 근거로 채택하지 않습니다.

**실제 모델과 대체 실행을 구분합니다.** 코드는 NVIDIA → Cloudflare → Groq 자동 공급자 경로와 명시 선택을 지원합니다. 현재 운영은 Cloudflare 일일 무료 한도 소진에 따라 이미 연결된 Groq를 선택했으며 기존 모델과 키, 과금은 바꾸지 않았습니다. 자동 경로 복원은 Cloudflare 정상화 후 다시 검증합니다. 키가 없을 때 사용하는 대체 구현도 화면과 기록에 표시합니다. 검토 보조 채팅은 민감정보를 가리고 질문과 답변 본문을 서버에 저장하지 않습니다.

## 에이전트의 변화

![Python 루프, LangGraph, Deep Agents의 내부 구조를 세 단계로 비교한다. 단일 도구 루프에서 노드별 상태 저장과 재개를 추가하고, 현재는 LangGraph 위에 부모와 원문 조사 담당을 배치한다. 조사 결과는 부모로 돌아오며 공통 검증 뒤 .NET 저장과 사람 승인을 거친다.](docs/images/agent-evolution-structure-2026-12-09.png)

### Python 루프에서 조사 역할 분리까지

처음에는 **하나의 Python 에이전트가 도구 선택과 원문 조회, 초안 작성을 반복**했습니다. 서버가 중단되면 .NET이 해당 분석 단계를 다시 시도했습니다.

LangGraph를 도입하면서 판단과 도구 실행, 검증과 보완을 그래프 노드로 나누고 완료한 상태를 DB에 저장했습니다. 조사 주체는 여전히 하나지만, 같은 분석을 다시 요청하면 **저장된 완료 지점 다음부터 이어갈 수 있게 됐습니다.**

현재 Deep Agents는 이 LangGraph 기반 위에서 실행합니다. 부모 에이전트가 조사 방향과 후보 작성을 맡고, 필요한 원문 확보를 `source-researcher`에 맡길 수 있습니다. **복구 기능을 유지하면서 조사 역할을 나눈 구조**이며, 부모가 직접 조회하는 경로도 남아 있습니다. [구조도 편집 원본](docs/diagrams/agent-evolution-structure.mmd) · [확대 SVG](docs/diagrams/agent-evolution-structure.svg)

### 현재 에이전트가 자료를 주고받는 방식

1. **부모가 조사할 내용을 정합니다.** .NET이 보낸 고정 입력과 이미 확보한 근거를 바탕으로 필요한 경우 계획을 세웁니다. 분석별 가상 메모는 부모만 수정할 수 있습니다.
2. **조사 담당은 원문을 확보해 부모에게 돌려줍니다.** `source-researcher`는 허용된 읽기 전용 도구를 사용하며 다른 에이전트로 재위임하지 않습니다. 실제 확보한 근거와 호출 기록을 반환하고, 근거 ID와 원문 버전을 확인해 상태에 합칩니다. 조사 요약이나 메모는 인용 근거로 사용하지 않습니다.
3. **부모의 후보를 별도로 검증합니다.** 부모가 작성한 최종 후보는 공통 원문·인용 검증과 필요한 경우 한 번의 보완을 거칩니다. 조사 담당이 직접 최종 초안을 저장하거나 승인하지 않습니다.
4. **업무 처리는 .NET과 사람이 이어갑니다.** .NET이 검증 결과와 근거를 확인해 초안을 저장하고 후속 크리틱 검사를 진행합니다. 변호사는 초안과 원문을 대조해 수정하거나 승인 또는 반려합니다.

부모와 자식은 같은 분석의 모델·도구·원문 호출 예산을 공유합니다. 각자의 완료 상태는 체크포인트로 저장하므로, 저장을 마친 원문 도구 결과를 재개 때 다시 사용할 수 있습니다. 외부 호출 직후 저장 전에 종료되면 해당 호출은 반복될 수 있습니다.

### LangGraph와 Deep Agents 비교

**계획과 위임은 선택입니다.** 짧은 분석에서는 부모가 직접 처리하며, 위임을 쓰는 경우에도 같은 호출 예산과 원문 검증을 적용합니다.

| 비교 항목 | 이전 운영: LangGraph | 현재 운영: Deep Agents |
|---|---|---|
| 조사 흐름 | 한 에이전트가 도구 선택과 원문 조회를 반복 | 같은 원문 도구에 조사 계획과 한 단계 위임 추가 |
| 원문 조사 | 주 에이전트가 허용된 조회 도구 실행 | 주 에이전트가 직접 조회하거나 `source-researcher`에 위임. 자식의 재위임은 금지 |
| 자료 정리 | 근거 목록과 도구 호출 기록을 상태로 저장 | 읽기 전용 `/evidence/`와 부모만 수정하는 `/notes/` 가상 경로 추가 |
| 중단 후 재개 | 저장한 그래프의 완료 지점 재사용 | 부모와 조사 에이전트의 완료 지점을 LangGraph 체크포인트로 재사용 |
| 최종 후보 | 모델의 JSON 본문을 공통 검증에 전달 | JSON 본문 또는 부모 전용 `JSON` 제출 도구를 거쳐 같은 공통 검증에 전달 |
| 호출 제한 | 같은 분석 ID의 누적 예산 적용 | 부모와 자식, 계획과 위임, 파일과 후보 제출까지 같은 예산에 합산 |
| 초안 저장과 승인 | .NET이 최종 저장, 사람이 검토하고 승인 | 같은 저장 및 승인 경계 유지 |
| 현재 역할 | 별도 복귀 모드와 Deep Agents 내부 복구 기반 | 운영 분석 모드 |

실제 운영에서는 서버를 재시작한 뒤 같은 분석을 완료했고, 이미 저장한 원문 HTTP 요청은 **1회로 유지**됐습니다. .NET 자동 재시도에서도 고정 입력을 유지하며 **초안이 1건만 저장**됐습니다. 이 수치는 해당 검증 실행의 결과이며 전체 운영의 정확도나 평균 속도를 뜻하지 않습니다. [실제 운영 검증](docs/features/deep-agents/reviews/2026-12-09-production-activation-v2.md)

**계획과 위임이 추가된 만큼 예산 관리와 상태 저장도 복잡해집니다.** 모든 요청에 위임을 강제하지 않고 도구와 모델 호출을 제한합니다. Deep Agents 도입으로 법률 정확도나 속도가 좋아졌다는 비교 결과는 아직 없습니다. 최종 후보 제출 후에도 원문과 인용 검증을 통과해야 초안으로 저장할 수 있습니다.

LangChain은 모델과 도구를 연결하는 구성요소를, LangGraph는 상태를 가진 실행 흐름과 재개를, Deep Agents는 그 위에서 계획과 하위 에이전트, 자료 정리를 제공합니다. Deep Agents는 별도 AI 모델이 아니며 기존 Groq 모델에 연결했습니다.

Python 루프에서 LangGraph까지의 초기 변화와 당시 수치는 [개발 이력](docs/history/README.md)에 보존했습니다. [직전 2열 비교 그림](docs/images/langgraph-vs-deep-agents-production-2026-12-09.png) · [이전 세 단계 개요](docs/images/evolution-deep-agents-active-2026-12-09.png) · [2열 비교도 편집 원본](docs/diagrams/langgraph-vs-deep-agents-production.mmd) · [확대 SVG](docs/diagrams/langgraph-vs-deep-agents-production.svg) · [Deep Agents 설계](docs/features/deep-agents/design.md)

## 분석 실행과 복구

![.NET의 고정 입력 아래 현재 Deep Agents와 LangGraph 복귀 경로의 실행 구조를 구분하고 모드별 체크포인트 및 공유 예산을 설명한 3D 그림](docs/images/runtime-deep-agents-active-2026-12-09.png)

운영 Deep Agents는 필요한 조사 계획과 읽기 전용 조회, 한 단계 원문 조사 위임을 수행한 뒤 공통 인용 검증과 필요한 경우 한 번의 보완을 거칩니다. 별도 LangGraph 모드는 복귀 경로로 유지합니다. .NET의 같은 업무 단계(`StepRun`) 재시도는 같은 분석 ID를 사용합니다. 관리자가 새 업무 단계를 만들면 새 분석입니다. 그래프 버전이 바뀌면 대상 모드의 노드를 새로 시작하며, 입력이 바뀐 같은 분석 요청은 거절합니다.

Deep Agents 모드에는 실제 `deepagents==0.7.46` 하네스를 연결했습니다. 계획과 위임은 필요한 경우 사용하며, 자식은 다시 위임하거나 메모를 쓸 수 없습니다. 주 에이전트만 `/notes/`를 수정하고 `/evidence/`는 읽기 전용입니다. 이 경로는 분석 상태 안의 가상 파일이며 호스트 파일이나 셸에 연결하지 않습니다.

| 분석 한 건의 제한 | 적용 범위 |
|---|---|
| 모델 6회, 물리 공급자 요청 12회 | 부모와 자식, 후보 제출과 공급자 재시도가 누적 장부 공유 |
| 도구 8회, 원문 HTTP 12회 | 계획과 위임, 가상 파일 및 후보 제출 도구를 포함 |
| 보완 최대 1회 | 공통 인용 검증 뒤 필요한 경우에만 수행 |
| 요청 120초, 누적 360초 | 같은 분석의 재시도와 재개에 적용 |
| 상태 1MiB | 부모와 자식 namespace의 최신 상태와 pending writes를 보수적으로 합산 |

한 모델 응답에서 도구를 여러 개 요청하면 실행 전에 거절합니다. 자동 요약과 암묵적 파일 offload는 비활성화했습니다. **같은 분석 ID와 고정 입력**으로 완료 지점을 재사용하지만, 외부 호출 직후 저장 전에 종료되면 해당 호출은 반복될 수 있습니다. 저장소 장애 때 다른 모드로 조용히 넘기지 않습니다.

재개 기한은 24시간이며 7일이 지난 분석은 예약 정리합니다. 모드를 전환해도 분석 ID의 누적 호출 예산을 초기화하지 않습니다. [세부 실행 구조](docs/diagrams/runtime-deep-agents-active.mmd) · [활성화와 복귀 런북](docs/deploy.md#영향-분석-체크포인트-운영)

### 초안 작성 뒤의 검사

분석 내부의 원문 검증을 마쳐 초안이 생기면 별도의 ‘크리틱 3단’을 적용합니다. 승인 직전에는 수정된 초안으로 1·2단을 다시 검사합니다.

| 검사 | 확인하는 것 | 실행 위치 |
|---|---|---|
| 1단 | 문장에 인용이 있고 저장된 근거 ID에 존재하는지 | .NET 규칙 |
| 2단 | 조문 번호, 숫자와 날짜가 원문과 맞는지 | .NET 규칙 |
| 3단 | 결론이 근거에서 말하는 범위를 벗어나는지 | Python과 모델 |

## 검증 결과와 한계

### Gmail 체험 구현 후 확인한 결과

| 확인 범위 | 결과 |
|---|---|
| 자동 검사 | .NET 455개, Python 315개, 웹 Vitest 400개와 CSS 13개 통과 |
| 인증과 경계 | 가짜 discovery와 서명 키로 정상 OIDC, state·nonce·PKCE, 위조·만료·잘못된 계정·부분 권한 거절 검사 |
| 발송과 수신 | 동시 한도 10회, 요청 키 중복 방지, 결과 불명확 시 재발송 금지, INBOX·주소·마커 대조와 별도 수신본 확인 검사 |
| 개인 접수 | 다른 세션 접근 거절, 공개 초기화 분리, 로그아웃 중 발송의 세션 부활 방지, 가상 심사·보완·읽음·완료 검사 |
| 브라우저 | 로컬 가짜 공급자로 미연결·발송·수신 지연·개인 심사·만료, 390px 다크 모드와 키보드 확인 |
| 실제 Google 연결 | 전용 프로젝트와 Gmail API 준비. Web OAuth 설정과 최종 동의 및 실제 메일 1건 검증은 진행 중 |

가짜 공급자 검사는 실제 Gmail 도착 증거가 아닙니다. [현재 검증 기록](docs/features/gmail-experience/reviews/2026-12-09-validation.md)에 구현 검사와 실제 계정 연결 결과를 구분합니다.

### 앞서 확인한 가상 접수 결과

| 확인 범위 | 결과 |
|---|---|
| 자동 검사 | .NET 406개, Python 315개, 웹 Vitest 374개와 CSS 13개 통과 |
| 관계와 결정 | 중복·동시 접수, 동시 결정, 관계 버전 변경과 오래된 결정 거절 검사 |
| 역할별 화면 | 두 탭의 역할 요청 분리, 담당자 응답에서 내부 이력 제외, 파트너의 일치 근거 표시 확인 |
| 운영 연결 | 샘플 9개, 중복 접수 동일 ID, 제한 후보 진행 409, 기존 사건 담당자 배정, 임의 메일 본문 거절 확인 |
| 배포 | `46e3bbc`의 Netlify 웹과 Render API·AI 배포 성공. 기존 Deep Agents/Groq와 보존 예약 유지 |

[구현 및 검증 기록](docs/features/client-intake/reviews/2026-12-09-validation.md) · [독립 검토와 수정](docs/features/client-intake/reviews/2026-12-09-final-review.md) · [운영 반영 PR](https://github.com/hyunolike/lexwatch/pull/61) · [배포 CI](https://github.com/hyunolike/lexwatch/actions/runs/48239582639)

관계 레지스트리 갱신과 결정이 서로 다른 DB 연결에서 겹치는 추가 잠금 검사는 후속으로 남겼습니다. 현재 검사는 커밋된 관계 변경과 동시 접수·결정을 확인합니다.

### 앞서 확인한 Deep Agents 결과

아래는 **2026-12-09 Deep Agents 구현과 운영 검증 기록**입니다. [구현 검증](docs/features/deep-agents/tasks.md) · [운영 검증](docs/features/deep-agents/reviews/2026-12-09-production-activation-v2.md) · [병합 이후 CI와 배포](https://github.com/hyunolike/lexwatch/actions/runs/48208263287)

| 확인한 범위 | 결과와 해석 |
|---|---|
| 자동 검사 | Python 315개(실제 PostgreSQL, 생략 0), .NET 371개(생략 0), 웹 Vitest 368개와 CSS 13개 통과 |
| 연결과 빌드 | API 계약 재생성 일치, 웹 타입 검사와 린트, Docker 이미지 3종 빌드, 웹/API/AI 배포 성공 |
| 로컬 복구 | 실제 자식 프로세스 강제 종료 후 새 프로세스가 원문 HTTP 1회를 유지하며 초안 완료. 완료 응답 재사용 확인 |
| 고정 계약 평가 v3 | 같은 40개 사례에서 legacy, langgraph, deepagents 각각 40/40. 실제 모델 정확도 측정은 아님 |
| 실제 모델 격리 검증 | Groq에서 계획, 조사 위임, 원문과 후보 제출 및 검증 후 초안 완료. 모델 6회, 공급자 시도 9회, 도구 4회, 원문 HTTP 1회, 단일 실행 50.63초 |
| 제한 컨테이너 | Linux 512MiB 제한에서 health, 키 없는 분석, 고정 공급자와 DB 분석 및 완료 응답 재사용 확인. native 제출을 포함한 마지막 실행 최대 RSS 약 109MiB |
| 실제 운영 재시작 | 새 인스턴스가 같은 분석을 재개해 초안 완료. 모델 6회, 공급자 시도 6회, 도구 4회, 원문 HTTP 1회 유지. 완료 응답 재사용 확인 |
| .NET 저장과 복귀 | 같은 단계의 자동 재시도 2회째 성공, 고정 입력 유지와 초안 1건 저장. 크리틱 3단계 성공. 실제 LangGraph 복귀 후 Deep Agents 재활성화와 누적 장부 보존 확인 |

초기 운영 검증은 공급자 한도와 등록되지 않은 `JSON` 도구 호출로 실패했습니다. 출력 스키마가 있는 후보 제출 도구를 부모에만 등록해 공통 검증으로 넘기도록 보완한 뒤 전환 조건을 통과했습니다. 제출 자체가 검증이나 승인을 뜻하지는 않습니다. [초기 실패 기록](docs/features/deep-agents/reviews/2026-12-09-production-activation.md)과 [보완 후 실제 운영 검증](docs/features/deep-agents/reviews/2026-12-09-production-activation-v2.md), [기존 LangGraph 운영 검증](docs/features/agent-reliability/reviews/2026-12-08-production-activation.md)을 구분해 보존합니다.

40/40은 개발자 작성 사례와 고정 응답을 사용하는 계약 검사입니다. v3는 원문 문자 일치로 지원 여부를 판정하며, 예상 정답을 공급자 입력에 넣지 않습니다. v2와 검증 공급자 조건이 다르므로 정확도 개선 수치로 비교하지 않습니다. [Deep Agents 결과](eval/results/deepagents_contract_v3_submission_2026-12-09.json) · [LangGraph](eval/results/langgraph_contract_v3_2026-12-09.json) · [legacy](eval/results/legacy_contract_v3_2026-12-09.json)

남은 검증은 변호사 검수 정답을 사용한 실제 모델의 법률 정확도, 다중 인스턴스 부하와 장기 유휴 응답입니다. 무료 서비스의 한도와 공급자 오류로 분석이 보류될 수 있습니다. 공식 웹의 초기 로딩에서 React #418 오류도 관찰됐으며 원인은 확정하지 못했습니다. [발견 당시 기록](docs/history/README.md#확인하지-않은-것과-후속-사항)

조직 SSO, 실제 의뢰인 문서 처리, 임의 상대방에게 보내는 메일과 범용 법률 상담은 현재 범위에 포함하지 않습니다. 불완전하게 수집했던 과거 원문을 일괄 덮어쓰지 않으므로 정확한 원문이 필요하면 새 실행에서 수집해야 합니다.

## 로컬에서 실행하기

Docker와 Compose v2가 있으면 API 키 없이 실행할 수 있습니다.

```bash
docker compose up --build
```

| 주소 | 용도 |
|---|---|
| `http://localhost:3000` | 법령 검토 화면 |
| `http://localhost:3000/intake` | 샘플 의뢰 접수와 심사 |
| `http://localhost:3000/search-lab` | API 호출 없는 검색 결과 비교 |
| `http://localhost:5080` | .NET API |
| `http://localhost:8000/health` | AI 상태 |

키가 없으면 별도로 표시된 모델 대체 구현, 키워드 검색과 재현 데이터를 사용합니다. 실제 모델과 법령 API는 [.env.example](.env.example)을 참고해 설정합니다. 기본 분석 모드는 `legacy`이며 `langgraph`와 `deepagents`는 초기화된 체크포인트 DB와 연결 설정이 필요합니다. [Compose](docker-compose.yml) · [설정과 운영 절차](docs/deploy.md#영향-분석-체크포인트-운영)

개발에는 .NET SDK 10, Python 3.12와 uv, Node.js 22와 pnpm을 사용합니다. Python의 DB 통합 테스트는 별도 `AGENT_TEST_DSN`이 필요하며 CI에는 구성돼 있습니다. [검증 재현 절차](docs/features/deep-agents/tasks.md)

## 문서와 이전 이력

README에는 현재 구조와 확인된 상태를 유지합니다. 예전 설명과 수치는 삭제하지 않고 해당 시점의 기록으로 연결합니다.

| 내용 | 링크 |
|---|---|
| 이번 수정 전 전체 내용 | [업무지원 사용 안내 개편 전](docs/history/README-before-intake-guide-2026-12-09.md), [업무지원 추가 전](docs/history/README-before-client-intake-2026-12-09.md) |
| 이전 에이전트 설명 | [에이전트 구조 개편 전 README](docs/history/README-before-agent-structure-2026-12-09.md), [운영 비교 개편 전 README](docs/history/README-before-production-comparison-2026-12-09.md), [활성화 반영 전 README](docs/history/README-before-deep-agents-activation-2026-12-09.md), [그림 개편 전 README](docs/history/README-before-deep-agents-visual-refresh-2026-12-09.md) |
| 변경과 배포의 시간순 기록 | [개발 및 배포 이력](docs/history/README.md), [README Git 이력](https://github.com/hyunolike/lexwatch/commits/main/README.md) |
| 더 이전 README | [독자 구성 개편 전](docs/history/README-before-audience-refresh-2026-12-09.md), [초기 보관본](docs/history/README-before-refresh-2026-12-08.md) |
| Gmail 실제 송수신 체험 | [명세](docs/features/gmail-experience/spec.md), [설계](docs/features/gmail-experience/design.md), [권한 조사](docs/features/gmail-experience/research.md), [검증](docs/features/gmail-experience/reviews/2026-12-09-validation.md) |
| 의뢰 접수와 관계 확인 | [명세](docs/features/client-intake/spec.md), [설계](docs/features/client-intake/design.md), [국내외 조사](docs/features/client-intake/research.md), [검증](docs/features/client-intake/reviews/2026-12-09-validation.md) |
| Deep Agents 구현 | [명세](docs/features/deep-agents/spec.md), [설계](docs/features/deep-agents/design.md), [검토 수정](docs/features/deep-agents/reviews/2026-12-09-code-review.md) |
| 원문 검증과 LangGraph 복구 | [명세](docs/features/agent-reliability/spec.md), [설계](docs/features/agent-reliability/design.md), [기존 운영 전환](docs/features/agent-reliability/reviews/2026-12-08-production-activation.md) |
| 국내외 참고 자료 | [전처리부터 색인·검색·평가까지의 기술 조사](docs/research/ai-pipeline-2026-12-12.md), [에이전트 고도화 조사](docs/features/agent-reliability/research.md), [Deep Agents SDK 확인](docs/features/deep-agents/research.md) |
| 검색과 데이터 보호 | [하이브리드 검색](docs/features/hybrid-rag/spec.md), [AI 거버넌스](docs/features/ai-governance/spec.md) |
| 운영 절차 | [배포와 예약 작업, 복귀 런북](docs/deploy.md) |
| 그림과 편집 자료 | [새 그림과 Mermaid 원본](docs/diagrams/README.md), [새 에이전트 구조도 제작 기록](docs/diagrams/agent-evolution-structure.md), [시스템 구조도 제작 기록](docs/diagrams/production-deep-agents-illustrations.md) |

코드는 `backend/`, `ai/`, `web/`로 나뉩니다. `eval/`에는 평가 사례와 결과, `fixtures/`에는 재현 데이터, `docs/`에는 명세와 검증 기록을 보관합니다.

업무지원의 접수 흐름과 현재 시스템 구조는 Mermaid로 직접 그렸고 PNG와 SVG를 함께 보관했습니다. 에이전트 변화와 기존 3D 그림은 내장 이미지 생성 도구로 제작한 개요 그림입니다. 실제 화면 기록과 구분하며, 이전 그림도 [이력](docs/history/README.md)에 그대로 남겼습니다.

만든 사람: [hyunolike](https://github.com/hyunolike)
