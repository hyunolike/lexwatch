# 배포 런북 (Supabase + Render + Netlify + GitHub Actions)

## 대응 업무 관리

2026-12-14 로컬 구현과 격리 DB 검증을 마쳤다. 실제 운영 반영은
[main CI 배포 이력](https://github.com/hyunolike/lexwatch/actions/workflows/ci.yml?query=branch%3Amain)에서 해당 커밋의 성공 여부로 확인한다. 마이그레이션은 `20261214064441_AddResponseTasks`이며
ResponseTasks, ResponseTaskEvents, ResponseTaskNotices와 관련 인덱스·FK를 추가한다.
기존 시작 시 마이그레이션 적용 방식을 사용한다.

운영 반영을 별도로 승인받으면 API의 마이그레이션 적용을 먼저 확인한 뒤 웹을
반영한다. 기존 JOB_TOKEN과 API_BASE_URL을 사용하는
`.github/workflows/response-task-reminders.yml`은 KST 07:23·09:23에 API를 깨우고
`/jobs/response-task-reminders`를 호출한다. 새 비밀값이나 AI 키는 필요하지 않다.
부분 완료는 HTTP 503 `REMINDERS_INCOMPLETE`이며 다음 실행에서 처음부터 확인해도
알림 주기별 유일 제약으로 중복되지 않는다. 작업 지연 시 today는 기한 판정일이며
전체 검사 완료 시각을 의미하지 않는다.

업무와 이력·알림은 데모 초기화에서 삭제된다. 실제 수집 검토와 승인 상태, Gmail
개인 체험은 바꾸지 않는다. 코드 복귀 시 새 테이블은 그대로 두고 사용하지 않으며
다운 마이그레이션으로 데이터를 자동 삭제하지 않는다.
[검증과 남은 작업](features/response-tasks/reviews/validation.md)

## Gmail 개인 체험

기존 공개 `/api/intake`와 분리된 `/api/mail-trial/*`를 사용한다. 브라우저는 같은 출처의 Next.js 경유 경로만 호출하며, 경유 서버가 고정 Render API 주소에 서버 전용 키를 붙인다. 실제 주소와 보호된 Google 접근 토큰, 개인 접수와 알림은 API 프로세스 메모리에만 있고 최대 20분 뒤 정리된다. API가 재시작하면 연결이 끝난다. 여러 API 인스턴스의 세션 공유는 지원하지 않는다.

`MailTrialAttempts` 마이그레이션은 계정 HMAC, 요청 HMAC와 시도 시각만 저장한다. 현재 `MIGRATE_ON_STARTUP=true`로 반영한다. 계정 advisory lock과 복합 기본 키로 UTC 하루 10회 및 같은 요청의 24시간 재사용을 막는다. Google send는 장부 예약 뒤 한 번만 호출하며 실패한 시도도 한도에 포함한다. 공개 데모 초기화는 이 장부와 개인 메모리 세션을 건드리지 않는다.

| 환경변수 | Render API | Netlify 웹 서버 |
|---|---|---|
| `MAIL_TRIAL_ENABLED` | Google 설정 완료 뒤 `true` | 필요 없음 |
| `MAIL_TRIAL_ORIGIN` | `https://lexwatch-web.netlify.app` | 같은 값 |
| `MAIL_TRIAL_GATEWAY_KEY` | 32바이트 이상 랜덤 값의 Base64 | API와 같은 값. 함수 실행 환경에 비밀로 설정 |
| `MAIL_TRIAL_ACCOUNT_KEY` | 별도 32바이트 이상 랜덤 Base64 HMAC 키 | 넣지 않음 |
| `MAIL_TRIAL_GOOGLE_CLIENT_ID` | Google Web OAuth 클라이언트 ID | 넣지 않음 |
| `MAIL_TRIAL_GOOGLE_CLIENT_SECRET` | Google 클라이언트 비밀값 | 넣지 않음 |
| `MAIL_TRIAL_ALLOWED_EMAILS` | Google 테스트 사용자와 일치하는 본인 주소. 쉼표 구분 | 넣지 않음 |

이 값은 `NEXT_PUBLIC_*`, Git, 빌드 출력이나 채팅에 넣지 않는다. 키를 교체하면 기존 세션은 종료된다. HMAC 키를 바꾸면 기존 계정의 한도 연결도 달라지므로 하루 한도를 초기화하는 수단으로 교체하지 않는다. OAuth 토큰을 영속 쿠키에 넣지 않고 오프라인 refresh token도 요청하지 않는다.

### Google 설정 순서

1. 전용 프로젝트 `lexwatch-mail-trial-261209`를 사용한다. Gmail API 활성화까지 준비했으며 기존 다른 프로젝트나 과금 계정을 바꾸지 않았다.
2. Google Auth Platform에서 앱 이름과 지원 연락처를 설정한다. Audience는 External/Testing으로 두고 실제 연결할 본인 계정을 테스트 사용자에 등록한다. 일반 공개로 전환하거나 검증을 마쳤다고 표시하지 않는다.
3. Data Access에 `openid`, `email`, `https://www.googleapis.com/auth/gmail.send`, `https://www.googleapis.com/auth/gmail.readonly`를 설정한다. 읽기 권한은 넓은 범위이므로 동의 화면과 앱에서 이를 설명한다.
4. Web application OAuth 클라이언트를 만들고 리디렉션 URI를 정확히 `https://lexwatch-web.netlify.app/api/mail-trial/oauth/callback`로 등록한다. 로컬은 `http://localhost:3000/api/mail-trial/oauth/callback`를 별도로 추가한다. Render API 주소를 callback으로 등록하지 않는다.
5. 위 환경변수를 각 서비스의 비밀 환경변수에 설정한 뒤 배포한다. 필수 값이 비었으면 `/api/mail-trial/config`는 `ready:false`이고 연결은 닫힌다. 가상 체험은 계속 제공한다.
6. 실제 브라우저에서 Google로 연결한다. 최종 Google 계정 선택과 권한 동의는 계정 소유자가 수행한다. 고정 시험 메일 한 통의 발송, 해당 Message-ID·마커·본인 주소 및 INBOX 확인, 개인 접수와 알림을 구분해 검증 기록에 남긴다.

`gmail.readonly`는 제한된 범위이며 앱 유형과 사용 방식에 따라 Google 검증 및 추가 요구사항이 적용될 수 있다. 현재 테스트 사용자 제한을 유지한다. OAuth 관련 최신 절차와 근거는 [공식 자료 조사](features/gmail-experience/research.md)를 따른다. 원본 Gmail 메일과 Google grant는 체험 로그아웃 후에도 남으며, 권한 해제는 Google 계정의 연결 관리에서 별도로 수행한다.

### 로컬 확인과 장애 처리

API는 `MAIL_TRIAL_ORIGIN=http://localhost:3000` 및 승인된 Google 로컬 callback을 사용해 5080에서 실행한다. Next.js 개발 서버에도 같은 origin과 gateway 키를 넣는다. 개발 모드의 이 조합에서만 경유 대상이 `http://localhost:5080`이며 운영은 고정 Render 주소다. 운영 쿠키는 `__Host-lw-mail`, Secure, HttpOnly, SameSite=Lax이다. 로컬 HTTP loopback에는 별도 이름 `lw-mail-trial`을 사용한다.

발송 응답이 끊기면 같은 시험 메일을 자동으로 다시 보내지 않는다. 개인 체험함을 새로 조회한 뒤 해당 시험 메일의 수신을 확인한다. 새 메일이 필요하면 별도의 발송 확인을 거쳐 새 요청 ID로 보낸다. Gmail 필터로 INBOX에 없는 메일은 접수하지 않는다. 로그인 만료와 권한 거절은 재연결을 안내하고, 429는 발송 실패 또는 수신 확인 지연으로 표시한다.

애플리케이션 추적에서는 `/api/mail-trial`과 Gmail/OAuth 호출을 제외한다. 공급자 응답 원문이나 인증 예외를 로그로 넘기지 않는다. 호스팅 사업자의 접근 로그 및 Google 자체 기록은 앱 메모리 보관 정책과 별개이므로 운영 설정에서 확인한다. [구현과 실제 연결 검증 상태](features/gmail-experience/reviews/2026-12-09-validation.md)

## 업무지원 샘플 접수

`AddClientIntake` 마이그레이션은 가상 관계, 접수, 처리 이력과 알림 테이블 4개를 추가한다. 기존 `MIGRATE_ON_STARTUP=true`로 적용하며 레지스트리는 첫 접수 또는 데모 시드에서 준비한다. 새 외부 서비스 키나 메일 권한은 필요 없다. `/intake`는 고정 가상 사례만 받으며 실제 메일 본문을 POST할 수 없다. 역할 헤더는 시연용이다.

기존 `reset-demo` 예약은 가상 접수와 이력, 알림을 지우고 관계 레지스트리를 복원한다. 실제 법령 실행과 `agent_runtime` 분석 상태는 이 추가 기능에서 삭제하지 않는다. Google 연결은 위의 개인 체험 경로로 분리하며 실제 고객 자료 처리는 범위에 포함하지 않는다. [설계와 잠금 계약](features/client-intake/design.md)

배포에는 `backend/Dockerfile`, `ai/Dockerfile`, `render.yaml`, `web/netlify.toml`, `.github/workflows/{ci,collect,reset-demo}.yml`을 사용한다. `docker-compose.yml`과 Dockerfile 세 종으로 로컬에서 실행할 수 있다.
현재 구성은 Render의 API와 AI 서비스, Netlify 웹, Supabase PostgreSQL이다. Vercel에서 운영하던 시기의 설정은 날짜가 붙은 배포 기록에 남겨 두었다.

## 배포 기록 (2026-11-21) — Vercel에서 Render와 Netlify로 이전

Vercel Hobby 팀이 공정 사용 한도(Fluid Active CPU 5시간 28분)에 걸려 2026-12-21까지 모든 프로젝트가 멈췄다(`402 DEPLOYMENT_DISABLED`). 사용량의 95%는 같은 팀의 다른 프로젝트(`hanjeok` 3시간 39분, `hanjeok-api` 1시간 32분)였고 LexWatch는 44초였다. 팀 단위로 멈추므로 다른 무료 호스팅으로 옮겼다.

| 구성 | 이전 | 이후 | 확인 |
|---|---|---|---|
| AI 서비스 | Vercel `lexwatch-ai` | Render `lexwatch-ai`(`srv-dc0ihi6k1f9s7399c1m0`, free, Singapore, `ai/Dockerfile`) https://lexwatch-ai-xno4.onrender.com | `/health` 200, 토큰 전 다른 경로 503(`AI_REQUIRE_TOKEN=true`) |
| 웹 | Vercel `lexwatch-web` | Netlify `lexwatch-web`(사이트 `ef87905f-8288-4e53-93f0-4f67604f3415`, `web/netlify.toml`) https://lexwatch-web.netlify.app | `/`, `/inbox`, `/runs`, `/design-system` 200 |
| API 설정 | `AI_BASE_URL`=Vercel ai, `Web__Origins`=Vercel web | `AI_BASE_URL`=Render ai, `Web__Origins`=Netlify web(이전 주소도 남김) | Render API로 변경 뒤 재배포 |
| CI | `deploy-vercel`(web, ai), `deploy-api` | `deploy-web`(Netlify CLI, 시크릿 `NETLIFY_AUTH_TOKEN`), `deploy-render`(api, ai) | |

- Render AI 서비스의 비밀 환경변수(`AI_TOKEN`, `LAW_OC`, `CLOUDFLARE_API_TOKEN`, `GROQ_API_KEY`)는 작성자가 스크립트로 넣는다. API 서비스의 값을 복사하고 화면에 출력하지 않는다.
- Render 무료 인스턴스는 15분 동안 요청이 없으면 잠든다. API와 AI 서비스 모두 첫 요청에 약 1분이 걸린다(화면은 "깨우는 중"을 보인다). 웹(Netlify)은 잠들지 않는다.
- Netlify 배포는 `web` 폴더에서 실행해야 Next.js 런타임이 함수를 만든다. 저장소 루트에서 `--dir web/.next`로 올리면 모든 경로가 404였다.

## 배포 기록 (2026-11-19) — 법령 실수집 시작

국가법령정보센터 OC를 받아 실수집을 켰다.

| 항목 | 한 일과 확인한 것 |
|---|---|
| OPEN API 신청 | open.law.go.kr에서 신청 1건, 활용상태 "연결", 승인. 도메인은 "도메인 없음". 신청하면 자동 승인된다(활용목적이 비면 취소될 수 있다) |
| OC 값 | 마이페이지 → API인증키관리에서 정한 값이다. 가입 이메일의 `@` 앞부분이 아니어도 된다 |
| `LAW_OC` | Render(API로 `PUT /v1/services/<id>/env-vars/LAW_OC`)와 Vercel ai(`vercel env add LAW_OC production --sensitive`)에 넣었다. Vercel ai에는 `AI_TOKEN`이 먼저 걸려 있었다 |
| 실응답 녹화 | 로컬에서 `scripts/record_lawapi.py`로 녹화해 `fixtures/lawapi/recorded/`에 두었다. 파서가 추정한 형태와 달라 고쳤다(#4, 자세한 차이는 `docs/notes/2026-11-16-spike.md`) |
| 배포 | #4 머지(`468a7da`). Vercel ai는 push로 자동 배포됐다. Render는 `POST /v1/services/<id>/deploys`로 배포해 live, `/health` 200 |
| 수집 | `collect` 수동 실행 성공, `{"created":3,"skipped":0}`. Render에서 호출해도 IP 검증에 걸리지 않았다 |

수집된 실행 3건:

| 법령 | 근거 수 | 신구조문 | 분류 |
|---|---|---|---|
| 약사법 시행규칙 | 98 | `ok` | 세 그룹 모두 관련 없음 |
| 특별검사 임명 등에 관한 법률(제정) | 26 | `absent` | 세 그룹 모두 관련 없음 |
| 치료감호 등에 관한 법률 시행규칙 | 55 | `absent` | 세 그룹 모두 관련 없음 |

배포하면서 알게 된 것:
- 같은 날 오전 예약 `collect`는 Render에 `LAW_OC`가 없어 502로 실패했다. 런북의 설명대로 법제처 호출 실패다.
- Render 배포 API의 `commitId`는 전체 SHA여야 한다. 짧은 SHA를 넣으면 `does not have a commit`으로 거절된다.
- Vercel ai에 `NVIDIA_API_KEY`가 없어 분류가 `similarity-fallback`으로 돌았다(신뢰도 0.10~0.21). 이번 세 법령은 실제로도 세 그룹과 거리가 멀지만, 키를 넣기 전에는 실제 개정에서 초안이 만들어지지 않는다.
- 아직 확인하지 않은 것: 근거 본문에 항 내용까지 들어갔는지(실행 상세 API는 근거 개수만 보여 준다. 녹화본 테스트로만 확인), 실제 개정으로 초안과 크리틱까지 도는 한 바퀴(`NVIDIA_API_KEY` 필요).

## 배포 기록 (2026-11-16)

당시 초기 배포를 CLI(`supabase`, `vercel`, `render ea blueprints`, `gh`)로 실행했다.

| 구성 | 주소 | 확인한 것 |
|---|---|---|
| Supabase | 프로젝트 `lexwatch`, ap-southeast-1, 세션 풀러 | 첫 기동에서 마이그레이션이 적용되고 재현 검토가 시드됐다 |
| Vercel ai | https://lexwatch-ai.vercel.app (sin1, Fluid Compute) | `/health` 200, `/classify {}` 422 |
| Render api | https://lexwatch-api-qinh.onrender.com (singapore, free) | `/health` 200, 재현 검토 목록, 토큰 없는 `/jobs/reset-demo` 401, 토큰 있는 호출 200 |
| Vercel web | https://lexwatch-web.vercel.app (sin1) | CORS 사전 요청 204, 승인 대기함 표시, 재현 검토 승인 뒤 알림함 도착 |
| GitHub | 시크릿 `API_BASE_URL`, `JOB_TOKEN` 설정 | — |

배포하면서 고친 것과 알게 된 것:
- Render 서비스 이름은 블루프린트가 붙인 접미사 때문에 `lexwatch-api-qinh`다.
- `sync: false` 항목은 값이 비면 블루프린트 승인이 거부된다. 그래서 `LAW_OC`는 블루프린트에서 뺐고, 키를 받으면 따로 넣는다(아래 3단계).
- Vercel ai의 rewrite를 걷어냈다. FastAPI 경로 전체가 `/api/index`로 바뀌어 404가 났다.
- 예약 워크플로(`collect`, `reset-demo`)는 저장소의 **기본 브랜치**에서만 돈다. 처음 push한 `feat/mvp`가 기본 브랜치로 잡혀 있었고, `main`에 합친 뒤 기본 브랜치를 `main`으로 바꿨다. `reset-demo` 수동 실행으로 확인했다.
- CLI로 만든 Vercel 프로젝트는 Root Directory가 비어 있어서, 저장소 루트에서 빌드하는 Git 연동 배포가 실패했다(web: `NEXT_NO_VERSION`, ai: `FASTAPI_ENTRYPOINT_NOT_FOUND`). 두 프로젝트에 `web`, `ai`를 넣은 뒤 Git 연동 배포가 성공한다. 이제 `main`에 push하면 Vercel 두 곳은 자동으로 배포된다.
- Render 배포 브랜치는 `main`이다.
- Render 자동 배포가 push에 반응하지 않는다(저장소를 URL로 연결해 GitHub 앱 웹훅이 없다). 새 커밋은 `POST /v1/services/<id>/deploys`에 `commitId`(전체 SHA)를 넣거나 대시보드에서 배포한다. (2026-11-19부터 CI가 배포한다. 위 "자동 배포" 절)
- AI 토큰: 백엔드를 먼저 새 코드로 올리고(이전 ai는 헤더를 무시한다) 그다음 Vercel ai에 `AI_TOKEN`, `AI_REQUIRE_TOKEN=true`를 넣고 재배포했다. 토큰 없는 호출 401, `/docs`·`/openapi.json` 404, 백엔드 경유 채팅 200을 확인했다.
- 아직 확인하지 않은 것: 실제 `/analyze` 한 건의 응답 시간(키 필요), Render 메모리 추이, `CLIENT_IP_HEADER` 값(키가 없으면 채팅이 할당량을 쓰지 않아 실험할 수 없다), UptimeRobot.

## 자동 배포

`main`에 머지하면 `backend`, `ai`, `openapi-drift`, `web`, `docker` 다섯 잡이 모두 통과한 뒤 두 배포 잡이 실행된다.

| 대상 | 배포 방식 | 확인 |
|---|---|---|
| Netlify 웹 | `deploy-web`이 `web/`에서 `netlify deploy --build --prod` 실행 | 공개 주소 HTTP 200 |
| Render API와 AI | `deploy-render`가 서비스별로 `render deploys create <서비스 ID> --commit <전체 SHA> --wait` 실행 | API `/health`의 커밋 대조, AI `/health`의 HTTP 200 |

Render CLI는 2.36.0과 체크섬을 고정했다. `deploy-render`의 API와 AI는 병렬 매트릭스에서 배포된다. 서비스별 동시성 그룹은 같은 서비스의 배포만 직렬화한다. Render 자체 자동 배포는 `render.yaml`에서 끈다. 수동 배포가 필요하면 같은 CLI 명령이나 대시보드의 Manual Deploy를 사용한다.

Render는 저장소 시크릿 `RENDER_API_KEY`를 사용한다. 키는 Render의 Account Settings → API Keys에서 발급하고 `gh secret set RENDER_API_KEY`로 입력한다. Netlify는 저장소 시크릿 `NETLIFY_AUTH_TOKEN`과 `ci.yml`의 사이트 ID를 사용한다. `web/netlify.toml`에 빌드 명령과 공개 API 주소를 둔다.

## 구성과 순서

```text
GitHub Actions --X-Job-Token--> Render API
Netlify web (Next.js) --HTTPS--> Render API --HTTPS--> Render AI (FastAPI, Docker)
Render API --PostgreSQL(세션 풀러)--> Supabase (업무 DB, pgvector)
Render AI  --PostgreSQL(선택, 세션 연결)--> Supabase (agent_runtime)
```

신규 설치는 Supabase, Render AI, Render API, Netlify 웹 순서로 준비한다. 이어서 API의 `Web__Origins`, GitHub 시크릿과 모니터링을 설정한다.

## 0. 환경변수 전체 표

| 이름 | 어디서 | 용도 | 비고 |
|---|---|---|---|
| `DATABASE_URL` | Render | DB 연결. `Host=...;...` 형식 또는 `postgresql://` URI 모두 받는다 | 비밀. 코드가 URI를 Npgsql 형식으로 바꾼다 (`ConnectionStringNormalizer`) |
| `AI_BASE_URL` | Render | AI 서비스 주소 | `https://lexwatch-ai-xno4.onrender.com`(2026-11-21부터 Render) |
| `JOB_TOKEN` | Render, GitHub 시크릿 | `/jobs/*` 인증, 채팅 IP 해시 솔트 | 비밀. 비어 있으면 잡과 채팅이 닫힌다 |
| `AI_TOKEN` | Render API와 AI (같은 값) | Render → ai 호출의 `X-Ai-Token` 공유 토큰 | 비밀. 아래 "AI_TOKEN" 절. **`NVIDIA_API_KEY`·`LAW_OC`를 ai에 넣기 전에 먼저 설정** |
| `AI_REQUIRE_TOKEN` | Render AI | `true`면 `AI_TOKEN`이 비었을 때 ai가 503으로 닫힌다 | 배포에서는 `true` 권장. 로컬·테스트는 비워 둔다 |
| `CLIENT_IP_HEADER` | Render | 채팅 할당량이 클라이언트 IP를 읽을 헤더 하나(예: `True-Client-IP`) | 기본 비움. 아래 "클라이언트 IP" 절 먼저 읽을 것 |
| `LAW_OC` | Render API와 AI | 법제처 OPEN API 인증값 | 비밀. 없으면 수집이 실패하고 재현 실행만 동작. ai의 에이전트 도구(`ai/app/lawapi.py`)도 법제처를 직접 부르므로 두 곳 모두 넣는다. 2026-11-19 설정 |
| `ASSEMBLY_API_KEY` | Render (api) | 열린국회정보 OPEN API 인증키. 법안 레이더 수집(`/jobs/collect-bills`) | 비밀. 없으면 법률마다 최신 5건만 받고 실패로 표시되지 않는다. 있으면 100건. open.assembly.go.kr 마이페이지에서 즉시 발급. 블루프린트에는 두지 않고 `PUT /v1/services/<id>/env-vars/ASSEMBLY_API_KEY`로 넣은 뒤 재배포한다. 2026-11-24 설정, 첫 수집에서 신규 652건 |
| `Web__Origins` | Render | CORS 허용 오리진(쉼표 구분) | Netlify 웹 주소. 기본값은 `http://localhost:3000` |
| `MIGRATE_ON_STARTUP` | Render | 시작 시 EF 마이그레이션 적용 | `true` (render.yaml이 설정) |
| `DEMO_SEED_ON_STARTUP` | Render | 재현 실행이 하나도 없으면 시작 시 시드 | `true` (render.yaml이 설정) |
| `TRUST_FORWARDED_FOR` | Render | 채팅 할당량의 IP 출처 | 기본 `false`. 아래 "TRUST_FORWARDED_FOR" 절 먼저 읽을 것 |
| `PORT` | Render가 주입 | 수신 포트 | 없으면 8080 |
| `NVIDIA_API_KEY` | Render AI | NIM 호출 키 | 비밀. LLM은 등록된 다음 공급자를 사용한다. 사용 가능한 키가 없으면 mock LLM과 lexical 검색으로 동작한다 |
| `NIM_BASE_URL`, `NIM_MODEL`, `EMBED_MODEL`, `RERANK_MODEL`, `RERANK_URL` | Render AI | 모델·엔드포인트 | 기본값이 `.env.example`과 같다. 바꿀 때만 설정 |
| `CLOUDFLARE_ACCOUNT_ID` | Render AI | Cloudflare Workers AI 계정 | 비밀 아님. `96dc7e6d07c8cb414af597acfec30146` |
| `CLOUDFLARE_API_TOKEN` | Render AI | Workers AI 호출 토큰(Workers AI 읽기와 편집, 계정 하나, 2027-11-19 만료) | 비밀. NVIDIA 키가 없고 이 값과 계정 ID가 있으면 채팅이 Cloudflare로 간다 |
| `CLOUDFLARE_MODEL` | Render AI | Workers AI 모델 | 기본 `@cf/openai/gpt-oss-120b` |
| `CLOUDFLARE_REASONING_EFFORT` | Render AI | gpt-oss 추론 강도 전체 기본값(`low`, `medium`, `high`) | 비우면 모델 기본값. 분류는 이 값과 관계없이 `low` |
| `GROQ_API_KEY` | Render AI | Groq 호출 키(무료 등급) | 비밀. Cloudflare 한도 초과나 장애 때 자동으로 넘어가는 예비 공급자. Groq 콘솔 Data Controls에서 보관 끄기(ZDR)를 켠다 |
| `GROQ_MODEL` | Render AI | Groq 모델 | 기본 `openai/gpt-oss-120b` |
| `LLM_PROVIDER`, `RETRIEVER_PROVIDER` | Render AI | `LLM_PROVIDER`: `auto`(기본, 값이 있는 NVIDIA → Cloudflare → Groq를 묶어 한도 초과·장애 시 다음으로, 없으면 대체 구현), `nvidia`, `cloudflare`, `groq`, `mock`. `RETRIEVER_PROVIDER`: `auto`, `lexical` | 키가 있어도 mock으로 데모하려면 지정 |
| `AGENT_RUNTIME` | Render AI | Python 영향 분석 실행 모드 | 기본 `legacy`. 검증 후 `langgraph` 또는 `deepagents` 선택 |
| `AGENT_CHECKPOINT_DSN` | Render AI, 관리 명령 | `agent_runtime` PostgreSQL 연결 | 직접 연결 또는 세션 풀러. 기본 비움. 활성화할 때만 Render 대시보드에 비밀로 추가 |
| `NEXT_PUBLIC_API_BASE_URL` | Netlify 웹 | 브라우저가 부를 백엔드 주소 | **빌드 때 번들에 박힌다.** 바꾸면 재배포 |
| `NEXT_PUBLIC_AI_WAKE_URL` | Netlify web(`netlify.toml`) | 브라우저가 잠든 AI를 직접 깨우는 주소(AI의 `/health`). API를 거친 요청으로는 깨지 않는다([chat-wake](features/chat-wake/spec.md)) | 빌드 때 박힌다. AI 주소를 바꾸면 `collect.yml`의 `AI_PUBLIC_URL`도 함께 바꾼다 |

> Cloudflare 무료 한도(하루 10,000 Neurons)는 로컬 평가와 공개 데모가 함께 쓴다. `make eval-critic` 한 번이 약 3,000 Neurons다. 한도를 넘기면 UTC 자정까지 모든 호출이 429(`code 4006`)를 받는다.

비밀은 저장소에 두지 않는다. `render.yaml`의 필수 `sync: false` 항목은 대시보드에서 값을 넣는다. 선택 비밀은 사용하는 서비스에만 추가한다.

## 마이그레이션 방식

앱이 시작할 때 `MIGRATE_ON_STARTUP=true`이면 `Database.MigrateAsync()`를 실행한다. docker-compose와 Render가 같은 방식이다.
Render는 배포 중 헬스체크가 통과할 때까지 이전 인스턴스와 새 인스턴스가 잠시 겹칠 수 있다. 동시 시작의 안전은 EF Core `Migrate`의 Postgres advisory lock이 맡는다(Supabase 세션 풀러에서 동작 `[미검증]`). 또 그 사이 이전 인스턴스가 새 스키마를 보므로 마이그레이션은 하위 호환이어야 한다(컬럼 삭제·이름 변경은 두 단계로 나눈다).
마이그레이션은 `CREATE EXTENSION IF NOT EXISTS vector`도 포함한다(`Initial`) — 그래도 아래 1단계에서 먼저 켜 두면 권한 문제를 시작 전에 알 수 있다.

## 영향 분석 체크포인트 운영

기본값은 `AGENT_RUNTIME=legacy`다. `langgraph`는 키를 사용하는 Python `/analyze`의 노드 재개를 담당한다. .NET Workflow는 업무 단계, 재시도, 초안 저장과 승인 상태를 계속 관리한다. 키 없는 분석과 검토 채팅은 체크포인트 저장소를 사용하지 않는다.

2026-12-08 운영 Render AI는 `langgraph`로 전환했다. 아래 기본값과 절차는 새 환경 구성 및 롤백에도 사용한다. 전용 스키마와 제한된 역할, 실제 공급자 재시작 복구, .NET 자동 재시도 및 legacy 복귀를 확인한 [운영 전환 기록](features/agent-reliability/reviews/2026-12-08-production-activation.md)을 함께 본다.

### Deep Agents 실행 모드

`AGENT_RUNTIME=deepagents`는 실제 Deep Agents 하네스를 `deepagents-v1` namespace에서 실행한다. 기존 전용 DSN과 역할을 재사용하며 별도 업무 스키마 migration은 없다. `legacy`와 `langgraph`도 유지한다. 2026-12-09 초기 전환은 공급자 한도와 출력 오류로 보류했으나, native 제출 보완 후 실제 재시작과 단일 초안 저장, 복귀·재활성화를 통과했다. 현재 운영은 `deepagents`, 공급자는 기존 `groq`를 명시 선택한다. 자동 공급자 경로 복원은 Cloudflare 정상화 후 검증한다. [실제 운영 검증](features/deep-agents/reviews/2026-12-09-production-activation-v2.md)과 [진행 상태](features/deep-agents/tasks.md)를 기준으로 본다.

전환 전 CI, 잠금과 저장 권한, 실제 공급자 계획/위임, 자식 프로세스 재개와 512MiB 컨테이너를 확인한다. 수집과 데모 초기화 예약을 원래 상태와 함께 기록하고 전환 시간 동안 중지한다. Pending/Running/RetryScheduled 단계가 없어질 때까지 기다린 후 **AI의 실행 모드를 변경하고 필요한 기존 공급자 선택을 기록**하고 검증한 SHA로 재배포한다. health뿐 아니라 `/analyze`의 `analysis.runtime=deepagents`와 도구 이력을 확인한다. 원문 조회 저장 후 실제 AI 재시작, 같은 분석 ID 재개, .NET 자동 재시도의 입력 고정과 초안 1개 저장을 검사한다.

복귀는 진행 중 단계를 비운 뒤 `AGENT_RUNTIME=langgraph`로 같은 코드 SHA를 재배포한다. 분석 ID별 예산 장부와 기존 체크포인트는 지우지 않는다. 다른 모드의 완료 캐시는 사용하지 않으며 이전 모드로 돌아가면 대상 thread만 새로 시작한다. deepagents 재활성화 후 예약 상태를 원복한다. 저장소 장애 시 자동으로 다른 모드에 넘기지 않는다.

부모와 자식, 계획과 파일 도구가 같은 예산을 공유한다. 원문은 읽기 전용 `/evidence/`, 주 에이전트의 메모는 `/notes/`에만 존재한다. 호스트 파일이나 셸에 연결하지 않는다. 자동 요약과 암묵적 파일 offload는 비활성화했다. 현재 namespace의 최신 전체 상태와 pending writes를 합쳐 보수적으로 1MiB로 제한한다.

### 초기화와 권한

`AGENT_CHECKPOINT_DSN`은 PostgreSQL 직접 연결 또는 같은 PostgreSQL 세션을 유지하는 세션 풀러를 가리켜야 한다. transaction pooler는 세션 advisory lock과 호환되지 않는다. Python 인스턴스마다 풀 상한은 2개이고, 진행 중인 분석마다 잠금 전용 연결 1개가 추가로 열린다. 인스턴스 수와 동시 분석 수를 합산해 운영 DB의 연결 한도를 확인한다.

1. 관리 계정으로 대상 DB의 `CONNECT`, `CREATE` 권한을 확보한다. `agent_runtime`과 그 테이블의 소유자는 관리 계정이다. `ai/`에서 배포 코드와 같은 잠금 파일로 설치한 Python을 사용한다. 관리 DSN을 실행 환경에 주입한 뒤 초기화한다.

   ```bash
   .venv/bin/python -m app.agent.admin init
   ```

2. 서비스 로그인 역할에는 대상 DB의 `CONNECT`와 아래 권한을 부여한다. 예시의 `lexwatch_agent_runtime`은 생성한 역할 이름으로 바꾼다. `checkpoint_migrations`는 초기화 계정 전용이고, 업무 테이블에는 기존 .NET 역할을 사용한다. 체크포인터 버전을 올리면 새 테이블이나 권한이 필요한지 확인한다.

   ```sql
   GRANT USAGE ON SCHEMA agent_runtime TO lexwatch_agent_runtime;
   GRANT SELECT, INSERT, UPDATE ON agent_runtime.analyses TO lexwatch_agent_runtime;
   GRANT SELECT, INSERT, UPDATE, DELETE
     ON agent_runtime.checkpoints, agent_runtime.checkpoint_blobs, agent_runtime.checkpoint_writes
     TO lexwatch_agent_runtime;
   ```

3. 서비스 역할의 DSN으로 연결해 `SET search_path TO agent_runtime` 후 `current_schema()`가 `agent_runtime`인지 확인한다. Supabase 세션 풀러는 libpq 시작 옵션을 무시할 수 있으므로 시작 옵션만으로 스키마를 선택하지 않는다. 관리 초기화와 정리, 잠금 연결과 풀의 각 물리 연결은 SQL로 경로를 설정한다. `agent_runtime.analyses`와 체크포인터 테이블의 읽기·쓰기 권한, 별도 세션을 통한 잠금 획득과 해제도 검사한다. Render의 `lexwatch-ai`에는 서비스 역할의 `AGENT_CHECKPOINT_DSN`을 선택 비밀로 직접 추가한다. 빈 `sync: false` 항목을 블루프린트에 추가하면 승인할 수 없다.

시작 시점과 `/health`에서는 테이블을 만들지 않는다. 그래프 요청이 저장소에 연결할 수 없으면 503 `ANALYSIS_STORAGE`가 반환된다. 동일 분석 ID의 잠금이 사용 중이면 503 `ANALYSIS_BUSY`가 반환된다. `/health`의 200과 별도로 실제 그래프 분석 경로를 확인한다.

### 코드 배포와 legacy 검증

1. 배포 작업 시간 동안 GitHub Actions의 `collect` 예약 실행을 일시 중지하고 수동 수집과 관리자 재실행을 보류한다. 이미 시작한 수집을 마친 뒤 실행 상세에서 `Queued` 또는 `Running`인 실행, `Pending`·`Running`·`RetryScheduled` 단계와 `Analyzing` 그룹이 모두 사라졌는지 본다. 남은 작업이 있으면 배포 작업 시간을 옮긴다.
2. 코드 배포 중 AI는 `AGENT_RUNTIME=legacy`로 둔다. 일반 `main` 배포에서는 [자동 배포](#자동-배포)의 API와 AI 잡이 병렬로 진행된다. 두 버전이 섞인 동안 옛 AI 응답에는 새 검증과 원문 구절이 빠질 수 있다. 자동 배포를 보류한 수동 배포에서만 AI를 먼저 올리고, 이어서 API와 워커를 배포할 수 있다.
3. Render의 두 서비스 **배포 기록**에서 현재 운영 중인 배포의 전체 커밋 SHA가 각각 목표 SHA와 일치하는지 확인한다. API의 `/health`는 커밋도 돌려준다. AI의 `/health`는 상태만 돌려주므로 배포 기록으로 AI의 버전을 확인한다. 업무 DB의 `__EFMigrationsHistory`에서 `20261208033625_EvidenceProvenance`가 적용됐고 `Evidence.ProvenanceJson`이 nullable인지 확인한다. nullable `StepRuns.InputJson`은 기존 열이다.
4. 목표 커밋의 새 .NET API를 거치는 별도 검증 분석으로 워커의 자동 재시도를 확인한다. 같은 커밋을 올린 격리 환경에서 일시적 AI 오류를 재현하고 시도 번호가 증가해도 같은 `StepRun.Id`, `StepRuns.InputJson`과 요청 지문이 유지되는지 확인한다. 관리자 재실행은 새 단계 ID를 만드는 별도 동작이다. 운영 검증 분석에서는 240자 발췌 밖에서 쓰인 구절이 DB에 저장되고 검토 화면의 ‘추가 원문 보기’에 표시되는지 확인한다.
5. 두 SHA, 업무 DB 마이그레이션, 고정 입력의 자동 재시도와 원문 저장·표시 확인을 모두 마친 뒤 수집과 신규 업무 분석을 재개한다. 이 시점의 분석 모드는 `legacy`다.

### LangGraph 활성화

1. 코드 배포와 `legacy` 검증을 마친다. 격리 환경에서 `init`을 실행하고 런타임 권한과 세션 잠금을 확인한다. 이 환경에서 `AGENT_RUNTIME=langgraph`를 켜고 실제 공급자로 테스트해 체크포인트 생성, 프로세스 재시작 복구와 `legacy` 전환을 확인한다. 잠들었다 깨어난 뒤의 최초 분석 시간과 Render 메모리, 실제 `LAW_OC`로 판례·행정규칙 상세를 읽을 수 있는지도 측정한다.
2. 운영 대상 환경에서 두 서비스의 SHA와 `legacy` 검증 결과를 다시 대조한다. 같은 초기화와 접속 검사를 완료하고 런타임 DSN을 설정한 뒤 `AGENT_RUNTIME=langgraph`로 AI를 재배포한다. 도구 조회를 마친 분석을 재시작 후 재개해 완료한 노드의 조회가 반복되지 않는지와 초안이 한 버전만 저장되는지를 확인한다. 저장 전에 끝난 외부 호출은 재실행될 수 있다.

### 롤백과 정리

1. 새 수집과 관리자 재실행을 멈춘다. 진행 중인 분석을 마칠 시간을 준 뒤 워커를 호스팅하는 모든 API 인스턴스의 실행을 멈춰 대기·재시도 단계의 새 그래프 호출을 차단한다. 종료한 분석의 잠금 세션이 닫히고 마지막 저장 체크포인트가 남았는지 확인한다.
2. Render AI를 `AGENT_RUNTIME=legacy`로 재배포한다. 새 인스턴스의 응답과 테스트 분석을 확인한 뒤 API 워커와 수집을 다시 시작한다. 기존 단계는 워커의 소유권과 리스 정책에 따라 처리한다.
3. `agent_runtime` 스키마와 데이터, 업무 DB 열, `StepRuns.InputJson`을 유지한다. 롤백은 환경변수 전환으로 끝낸다. 재활성화할 때 서버 `GRAPH_VERSION`이 달라졌으면 새 체크포인트 이름으로 시작하고, 같은 분석 ID의 누적 예산은 유지한다.

재개 기한은 최초 시작 후 24시간이다. 체크포인트와 사용량 장부는 7일 보존한다. 관리 역할 DSN을 주입한 별도 정리 작업에서 다음 명령을 실행한다. 정리는 7일이 지난 분석을 지우며 잠긴 분석은 다음 실행까지 남겨 둔다. 업무 DB에 저장한 원문과 승인 기록은 이 정리 대상에서 제외된다.

현재 운영 정리는 Supabase `pg_cron`의 `lexwatch-agent-prune`가 매일 04:35 KST에 관리 역할로 수행한다. 전용 정리 함수는 각 분석의 잠금 획득 후 보존 기한을 다시 확인하며, 서비스 역할에는 함수 실행 권한을 주지 않았다. 아래 Python 명령은 관리자가 별도로 실행할 수 있는 경로다.

```bash
.venv/bin/python -m app.agent.admin prune
```

### 검증 범위

격리된 PostgreSQL에서 실제 프로세스 종료 후 재개, 세션 잠금, 동시 처리, 저장소 장애와 그래프 버전 전환을 검증했다. 초기 구현 검증에서는 Python 230개, .NET 367개, 웹 Vitest 367개와 CSS 검사 13개가 통과했고 Docker 이미지 세 종을 빌드했다. AI 이미지에서 네트워크 없이 `/health`와 키 없는 분석을 확인했다. [최종 검증 명령과 결과](features/agent-reliability/tasks.md#최종-리뷰-수정-후-검증)

이후 최종 Python 검사는 세션 풀러 회귀 사례를 포함해 271개가 통과했다. 운영 Supabase의 연결과 역할 권한, Render 실제 재시작 복구, 원문 상세 각 1건과 legacy 복귀를 확인했다. 메모리는 검증 구간의 1분 표본을 기록했다. 실제 모델의 법률 정확도, 다중 인스턴스 부하와 장시간 유휴 후 전체 기동 시간은 미측정이다. [운영 검증 범위와 한계](features/agent-reliability/reviews/2026-12-08-production-activation.md)

## 1. Supabase `[미검증]`

1. https://supabase.com 에서 프로젝트 생성. 리전은 Render 서비스와 가까운 곳(예: Singapore/Oregon 중 Render 리전과 맞춘다). DB 비밀번호를 기록한다.
2. SQL Editor에서 실행: `CREATE EXTENSION IF NOT EXISTS vector;`
3. 연결 문자열: Project Settings → Database → **Connection string → Session pooler**(포트 5432)를 쓴다.
   - 직접 연결(`db.<ref>.supabase.co`)은 IPv6 전용이라 Render에서 닿지 않을 수 있다.
   - Transaction pooler(포트 6543)는 쓰지 않는다. Npgsql의 준비된 문장과 맞지 않는다.
   - 사용자 이름은 `postgres.<project-ref>` 형식이다.
4. 예: `postgresql://postgres.<ref>:<비밀번호>@aws-0-<region>.pooler.supabase.com:5432/postgres?sslmode=require` — 이 값이 Render의 `DATABASE_URL`이다. 비밀번호에 특수문자가 있으면 URL 인코딩한다.
5. 마이그레이션은 Render 첫 기동 때 적용된다(3단계). 별도 수동 작업은 없다.

3단계 뒤 Table Editor에서 `LawChanges`, `WorkflowRuns`, `StepRuns`를 확인하고 `__EFMigrationsHistory`에서 배포 버전의 EF 마이그레이션이 모두 적용됐는지 본다.
주의: `sslmode=require`는 Npgsql 10에서 암호화만 요구하고 인증서는 검증하지 않는다.

## 2. Render — AI 서비스

1. `render.yaml`의 `lexwatch-ai`를 사용한다. 저장소 루트가 빌드 컨텍스트이고 `ai/Dockerfile`이 잠금 파일로 서비스 의존성을 설치한다.
2. API와 같은 `AI_TOKEN`을 넣고 `AI_REQUIRE_TOKEN=true`로 둔다. 실제 분석에 필요한 공급자 키와 `LAW_OC`는 AI 서비스에 추가한다. 기본 분석 모드는 `legacy`다.
3. AI 서비스 주소를 API의 `AI_BASE_URL`에 넣는다. 배포 뒤 `/health`가 200인지, 토큰 없는 `/classify`가 401인지, `/docs`가 404인지 확인한다. API를 거친 재현 실행으로 내부 호출도 확인한다.
4. Python 분석 요청의 한 시도는 최대 120초이며 .NET은 분석 응답을 최대 130초 기다린다. 실제 요청 시간과 메모리는 사용하는 공급자와 자료로 측정한다.

### AI_TOKEN

ai 서비스는 NVIDIA 크레딧과 `LAW_OC`를 쓰므로 공개 주소를 누구나 부르면 채팅 할당량을 우회하고 키를 소진할 수 있다. 그래서 `.NET API`만 부르게 한다.
- ai: `AI_TOKEN`이 있으면 `/health`를 뺀 모든 경로가 같은 값의 `X-Ai-Token` 헤더를 요구한다(상수 시간 비교, 틀리면 401). `/docs`, `/redoc`, `/openapi.json`은 404다.
- ai: `AI_TOKEN`이 비어 있으면 검사하지 않는다(로컬·테스트용). `AI_REQUIRE_TOKEN=true`이면 대신 503으로 닫힌다.
- Render: `AI_TOKEN`이 있으면 AI 호출마다 `X-Ai-Token`을 붙인다(`AiTokenHandler`). 계약 생성(`scripts/gen-ai-client.sh`)은 `app.openapi()`를 직접 부르므로 영향이 없다.
- 값: `openssl rand -hex 32`. Render의 AI와 API에 **같은 값**을 넣고 AI 재배포와 API 재시작을 연달아 한다. 사이에 들어온 AI 호출은 401이고, 백엔드는 이를 재시도하지 않고 단계 실패(응답 본문의 `AI_TOKEN_INVALID`)로 남긴다 — 실행 이력에서 관리자가 다시 실행한다. 수집이 없는 시간(07:00 KST 근처를 피해서)에 바꾼다. 로그에는 남기지 않는다.

실제 `/analyze` 한 건은 요청 본문이 크므로 `fixtures/` 아래 기록이나 `ai/openapi.json`의 `AnalyzeRequest` 스키마로 만들어 호출하고, 응답 시간을 기록한다.

## 3. Render — 백엔드 `[미검증]`

1. Render → New → Blueprint → 이 저장소 선택. `render.yaml`이 서비스 `lexwatch-api`(Docker, free, 헬스체크 `/health`, 빌드 컨텍스트는 저장소 루트)를 만든다.
2. `sync: false` 항목 입력: `DATABASE_URL`(1단계), `AI_BASE_URL`(2단계), `JOB_TOKEN`(예: `openssl rand -hex 32`), `AI_TOKEN`(AI 서비스와 같은 값), `Web__Origins`(4단계 주소를 알 때까지 임시로 `http://localhost:3000`). 실수집에 필요한 `LAW_OC`는 대시보드에서 별도 설정한다.
3. 첫 배포 로그에서 확인: `MigrateAsync` 적용, 데모 시드 실행, `Now listening on: http://0.0.0.0:<PORT>`.
4. **메모리 512MB 확인**: Render 대시보드 Metrics의 Memory가 512MB 아래에서 안정적인지 본다. 이미지는 힙을 256MB로 묶었다(`DOTNET_GCHeapHardLimit=10000000`, 16진수=256MiB), `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`, 워크스테이션 GC. OOM으로 재시작하면 `DOTNET_GCHeapHardLimit`을 `C000000`(192MiB)로 낮추고 이 문서에 기록한다.
   로컬(docker stats, 재현 승인 1건 뒤 유휴)에서는 api 78~93 MiB였다. 부하나 실제 분석 중 값은 측정하지 않았다.
5. 무료 플랜은 15분 무요청 시 잠들고 깨울 때 1분쯤 걸린다. 워크플로 `collect.yml`/`reset-demo.yml`이 먼저 `/health`를 재시도로 깨운다.

확인:
```bash
curl -s https://<render>.onrender.com/health                       # {"status":"ok"}
curl -s -H 'X-Demo-Role: lawyer' https://<render>.onrender.com/api/reviews   # 시드된 재현 검토 목록
```

### TRUST_FORWARDED_FOR

채팅 할당량(`POST /api/reviews/{id}/chat`)은 IP 해시로 센다. 기본은 연결의 원격 IP인데 Render 뒤에서는 프록시 IP 하나가 보이므로 모든 사용자가 한 버킷을 공유한다.
`TRUST_FORWARDED_FOR=true`로 바꾸면 `X-Forwarded-For`의 **마지막** 항목을 쓴다. 이것이 실제 클라이언트 IP일 때만 안전하다.
**켜기 전에 확인할 것** `[미검증]`: Render 프록시가 클라이언트 요청의 `X-Forwarded-For` 뒤에 실제 클라이언트 IP를 덧붙이는지(마지막 항목이 프록시가 본 연결 IP인지). 임시 엔드포인트나 로그로 서로 다른 두 IP에서 호출해 마지막 항목이 각각 다른지 확인한다.
확인하기 전까지는 `false`로 둔다 — 이때의 부작용은 데모 사용자 전체가 일일 10회 한도를 나눠 쓴다는 것뿐이다.
주의: Render 앞에 Cloudflare가 있다(응답 헤더 `server: cloudflare`, `cf-ray`). 그래서 XFF의 마지막 항목이 클라이언트가 아니라 프록시 홉일 수 있다. 이 경우 아래 `CLIENT_IP_HEADER`를 쓴다.

### 클라이언트 IP (`CLIENT_IP_HEADER`)

`CLIENT_IP_HEADER`에 헤더 이름 하나(예: `True-Client-IP` 또는 `CF-Connecting-IP`)를 넣으면 할당량은 그 헤더만 읽고, `TRUST_FORWARDED_FOR`는 무시된다.
값이 IP 주소 하나로 읽히지 않으면(빈 값, 쉼표 목록, 문자열) 연결의 원격 IP로 내려간다. 비어 있으면 위 `TRUST_FORWARDED_FOR`/원격 IP 규칙 그대로다.
**넣기 전에 확인할 것** `[미검증]`: Render(Cloudflare)가 그 헤더를 **덮어써서** 넘기는지(클라이언트가 보낸 같은 이름의 헤더를 지우는지). 서로 다른 두 네트워크에서 호출해 헤더 값이 달라지는지, 클라이언트가 임의 값을 보내면 그대로 통과하는지를 본다. 값 자체는 로그에 남기지 않는다(헤더가 있었는지, IP로 읽혔는지만 본다). 덮어쓰지 않는 헤더를 고르면 누구나 할당량을 우회할 수 있다.
`render.yaml`에는 넣지 않았다. 확인한 뒤 대시보드에서 넣는다.

## 4. Netlify — 웹

1. Netlify의 `lexwatch-web` 사이트를 사용한다. `web/`에서 실행하는 배포는 `web/netlify.toml`의 `pnpm build`와 `.next` 설정을 따른다.
2. `NEXT_PUBLIC_API_BASE_URL`과 `NEXT_PUBLIC_AI_WAKE_URL`은 빌드에 포함된다. 주소를 변경하면 웹을 다시 배포한다.
3. 웹 공개 주소를 API의 `Web__Origins`에 넣고 재시작한다. 브라우저에서 수신함을 열고 API 응답이 CORS 오류 없이 200인지 확인한다.

## 5. UptimeRobot, GitHub 시크릿, 수집 한 바퀴 `[미검증]`

### UptimeRobot (무료)
- New monitor → HTTP(s) → URL `https://<render>.onrender.com/health` → 간격 **10분**(무료 플랜 최소는 5분이므로 10분 설정 가능).
- 이것은 **API가 잠들지 않게 하는 핑**일 뿐이다. 수집·초기화 작업은 GitHub Actions가 한다. 모니터가 초록이어도 작업이 돌았다는 뜻은 아니다.
- `/health`는 추적과 로그에서 제외돼 있어 로그가 불어나지 않는다.
- 10분 핑은 무료 서비스를 사실상 항상 깨워 둔다. Render 무료 플랜의 월 750 인스턴스 시간(31일 = 744시간)을 거의 다 쓰므로, 같은 계정에 다른 무료 서비스가 있으면 한도를 함께 확인한다.

### GitHub Actions 시크릿
- 저장소 Settings → Secrets and variables → Actions → New repository secret:
  - `API_BASE_URL` = `https://<render>.onrender.com` (끝 슬래시 없음)
  - `JOB_TOKEN` = Render에 넣은 값과 **동일**
  - `HEALTHCHECK_URL`(선택) = 데드맨 스위치 모니터의 신호 주소(예: Healthchecks.io의 `https://hc-ping.com/<uuid>`). 모니터는 주기 1일, 유예 2시간으로 만든다. 수집이 성공할 때마다 신호를 보내므로, 예약이 빠지거나 실패가 이어지면 모니터가 메일을 보낸다. 없으면 이 단계는 건너뛴다([ops-process](features/ops-process/spec.md) OP-03)
- 수집이 실패하면 `alert` 작업이 `ops-alert` 라벨 이슈를 열거나 열린 이슈에 덧붙인다. 저장소 알림(Watch)을 켜 둬야 메일이 온다. 확인이 끝나면 이슈를 닫는다.
- CI 테스트 잡은 운영 시크릿 없이 실행한다. 배포 잡과 예약 작업은 각각의 시크릿을 사용한다.

### 수집 수동 실행
- Actions 탭 → `collect` → Run workflow. 단계: 깨우기(`/health`, 최대 약 3분 재시도) → `POST /jobs/collect` → 10분간 1분마다 `/health`(처리 중 잠들지 않게).
- 확인: 응답이 `{"created":N,"skipped":M}`이고(`LAW_OC`가 유효해야 한다. 502면 법제처 호출 실패), 웹 수신함에 새 실행이 생기며 `/runs/<id>`의 타임라인에서 단계가 진행된다.
  이후 분석은 Render AI를 호출한다. 공급자 키 없이 검사할 때는 재현 실행과 mock 분석을 이용한다.
- `reset-demo`도 한 번 수동 실행해 `{"reset":true}`를 확인한다.

## 로컬 개발의 LLM 키 (ops-process OP-04)

- 로컬 `.env`에는 운영과 **다른 계정**의 Cloudflare, Groq 키를 넣는다. 두 업체의 무료 한도(Cloudflare 하루 10,000 뉴런, Groq 분당 토큰)는 계정 단위라서, 키만 새로 만들고 계정이 같으면 한도를 함께 쓴다.
- 2026-11-25에 로컬 재현이 운영과 같은 Cloudflare 계정의 하루 한도를 다 써서, 운영 검토 보조가 Groq로 넘어가 실패했다.
- 개발 계정 키를 받기 전까지는 로컬에서 LLM을 여러 번 부르는 재현을 하지 않는다. 필요하면 테스트의 가짜 공급자(`MockLLMProvider`)나 녹화 응답을 쓴다.

## 로컬 compose 메모

`docker compose up --build` → http://localhost:3000. 키 없이 mock/lexical로 뜨고 재현 실행이 시드된다. 셸에 `AI_TOKEN`이 있으면 ai와 api에 같은 값으로 넘어간다.
compose의 `JOB_TOKEN` 기본값(`local-dev-job-token`)은 공개된 값이다. compose를 공개 주소로 열지 않는다(포트는 `127.0.0.1`에만 묶여 있다). Docker 20.10 + Compose v2.10 에서는 `export DOCKER_API_VERSION=1.41`이 필요할 수 있다.
첫 기동 로그에 `libgssapi_krb5.so.2` 경고와, 마이그레이션 이력 테이블이 아직 없어서 나는 `Failed executing DbCommand ... __EFMigrationsHistory` 오류 한 줄이 보인다. 둘 다 정상이다.
(작성 환경에서는 Docker Desktop의 자격 증명 도우미가 Docker Hub 이미지 조회에서 멈춰, 빈 `DOCKER_CONFIG` 디렉터리를 지정해 우회했다. 이 저장소와 무관한 로컬 문제다.)

## 추적과 로그

- 백엔드: Serilog 한 줄 JSON 로그(`@t`, `@m`, `trace_id`, `span_id`, 워커 단계는 `run_id`/`step`/`attempt`), OpenTelemetry span은 콘솔 출력. `WorkflowRun.TraceId`는 실행 생성 시 W3C trace id로 만들고 모든 단계 span이 이 trace를 잇는다. AI 서비스 호출에는 `traceparent`가 전파된다.
- AI: `traceparent`를 읽어 접근 로그에 `trace_id=`를 남긴다(메서드, 경로, 상태, 소요 시간만).
- 남기지 않는 것: 클라이언트 IP, 쿼리 문자열, UA, 채팅 질문, 비밀. 법제처 호출(쿼리에 OC)은 추적에서 제외한다. 서버 span의 IP·쿼리 태그는 내보내기 전에 지운다.
- Render는 API와 AI 서비스의 stdout을 수집한다. 한 실행을 따라가려면 `/runs/<id>`의 `traceId`로 두 서비스 로그를 검색한다.
