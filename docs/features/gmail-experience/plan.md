# Gmail real and virtual experience implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 기존 가상 체험과 본인 Gmail로 실제 시험 메일을 발송·수신·개인 접수하는 20분 체험을 제공한다.

**Architecture:** .NET이 표준 Google OIDC, 메모리 임시 세션, Gmail API와 가상 관계 검사를 담당한다. Next.js 서버 경유 경로가 같은 출처 HttpOnly 쿠키와 요청 경계를 유지한다. 계정·요청의 HMAC와 시도 시각만 PostgreSQL 장부에 저장한다.

**Tech Stack:** .NET10, ASP.NET OpenID Connect10.0.16, EF/Npgsql10, Next.js16/React19, 기존 디자인 토큰과 PostgreSQL.

**Spec:** [spec.md](spec.md), [design.md](design.md)

## Global Constraints

- 본인 주소만, 고정 가상 메일 9개만. 임의 To/From/CC/BCC/본문/첨부 없음.
- 온라인 Google 권한 `openid email gmail.send gmail.readonly`. refresh token 요청 없음.
- 실제 세션은 20분 또는 접근 토큰 잔여 시간 중 짧은 쪽. 재시작은 연결 종료다.
- 이메일·Google 토큰·개인 접수는 메모리만, 공개 API와 모델 입력에 섞지 않는다.
- 서버별 메모리 세션 최대100개, 세션당 체험 최대20개, 계정별 UTC 하루 발송 시도10회. 같은 요청 해시는24시간 재사용 방지.
- 발송 자동 재시도 없음. 실제 INBOX와 저장한 마커 확인 전 접수 완료 금지.
- Google 동의와 실제 시험 발송은 마지막 연결 검증에서 수행한다. 실제 토큰이나 비밀값을 채팅·Git·로그에 쓰지 않는다.

## Review Focus

- 브라우저 두 개가 같은 계정으로 연결해도 세션 쿠키·CSRF·개인 접수 경계를 넘지 않는가: Task1/3 소유자·로그아웃 검사.
- Gmail이 보낸 편지 ID와 별도 수신본 ID를 반환하거나 필터가 INBOX를 제거해도 수신을 과장하지 않는가: Task1/2 마커와 수신 라벨 검사.
- send 성공 뒤 타임아웃, 중복 클릭, 로그아웃·재시작이 겹쳐도 자동 재발송이나 세션 부활이 없는가: Task2 장부 및 중단 검사.
- BFF의 인코딩 경로·Location·쿠키·응답 캐시나 OAuth 부분 동의가 개인 자료를 노출하지 않는가: Task3 실제 OIDC 및 프록시 검사.
- 실제 메일 발신 계정과 가상 기업의 관계 검사를 동일인 확인으로 오인하지 않는가: Task4 표시 계약과 브라우저 검사.

## Task 1: 임시 세션과 Gmail 전달 어댑터

**Files:** Create `backend/src/LexWatch.Api/MailTrial/{MailTrialOptions,MailTrialSessionStore,MailTrialMessage,GmailTrialGateway,MailTrialFailure}.cs`; Test `backend/tests/LexWatch.Tests/{MailTrialSessionTests,GmailTrialGatewayTests}.cs`.

**Interfaces:** `MailTrialOptions.From(IConfiguration)`; `MailTrialSessionStore.Create(subject,email,token,tokenExpiresAt)` returns session + opaque cookie; `.Resolve(cookie)`, `.Remove(cookie)`, `.Sweep()`; `MailTrialSession` has Id/AccountHash/Email/Csrf/ExpiresAt/Gate/Active/Token()/Runs. `IGmailTrialGateway.SendAsync(token,message,ct)` returns Google message ID, `FindInboxAsync(token,message,sentId,ct)` returns matched ID or null. `MailTrialMessage.Create(email,sample,id,marker,now)` owns MIME and expected headers. `MailTrialFailure(status,code,message,uncertain=false)` contains safe public errors only.

- [ ] Step1: 20분 만료·로그아웃·재시작 시 해제와 CSRF 독립성, 프로세스 보호 토큰, 100세션 상한을 C# 실패 검사로 작성한다. Gmail은 정확한 self To/From, base64 MIME, 한 번의 send, 고정 ID/Message-ID 조회, INBOX+마커+주소, 401/403/429/5xx/타임아웃을 검사한다.
- [ ] Step2: `dotnet test ... --filter 'FullyQualifiedName~MailTrialSessionTests|FullyQualifiedName~GmailTrialGatewayTests'`가 새 타입 부재로 실패함을 확인한다.
- [ ] Step3: `EphemeralDataProtectionProvider` 기반 세션과 고정 Gmail HTTP 주소의 어댑터를 구현한다. 네트워크에 사용자 토큰이 섞이지 않게 요청별 Authorization을 사용하고 예외의 공급자 원문은 버린다.
- [ ] Step4: 위 검사와 기존 백엔드 전체 `Category!=eval` 통과를 확인한다. Expected: 새 검사 및 전체 실패0·건너뜀0.
- [ ] Step5: 세션·Gmail 어댑터를 커밋한다.

## Task 2: 발송 시도 장부와 개인 접수 상태

**Files:** Create `MailTrial/{MailTrialAttempt,MailTrialQuota,MailTrialRun,MailTrialService,MailTrialContracts}.cs`; modify `Data/LexWatchDb.cs`, generate `Data/Migrations/*MailTrialAttempts*`; Test `backend/tests/LexWatch.Tests/MailTrialServiceTests.cs`; modify `PostgresFixture.cs`.

**Interfaces:** `MailTrialQuota.ReserveAsync(accountHash,requestId,ct)` reserves once and returns remaining attempts, max10/day; `MailTrialService.SendAsync(session,requestId,scenarioId,ct)`, `.CheckAsync(session,id,ct)`, `.DecideAsync(session,id,version,action,reason,ct)`, `.PartiesAsync(...)`, `.CompleteAsync(...)`, `.ReadAsync(...)`, `.List(session)`/`.Detail(session,id)`. DTOs use strings for mail state (`Sending`, `Sent`, `SendUnknown`, `Failed`, `Received`), IntakeStatus for sample review, version, safe errors. No token serialization.

- [ ] Step1: 실제 PG에서 동시10회 상한, 같은 키 한 번, 재연결 후 재사용 거절, 24시간 정리를 먼저 실패시킨다. 서비스는 send 한 번, 응답 유실·재조회, 별도 수신본·미수신, 잘못된 마커, 다른 세션404, 로그아웃 중 send, 기존 공개 초기화 분리와 가상 심사 제한·보완·알림을 실패 검사로 고정한다.
- [ ] Step2: 계정·요청 HMAC와 시도 시각만 가진 `MailTrialAttempts` 테이블을 추가한다. 계정 advisory lock, 유일 키와 트랜잭션으로 예약한다. 사용자 메일·Google ID·토큰·메시지 ID는 넣지 않는다.
- [ ] Step3: 세션 안의 잠금과 상태 전이, 20체험 상한, 송신과 수신의 분리, 계정 한도10회와 자동 재발송 금지, 접수·알림 1회 생성을 구현한다. 가상 심사는 기존 `IntakePolicy`와 고정 registry만 사용한다.
- [ ] Step4: 실제 PG 백엔드 전체와 EF model drift 검사. Expected: 전체 실패0·건너뜀0, pending model changes 없음.
- [ ] Step5: 저장과 개인 접수 서비스를 커밋한다.

## Task 3: Google 인증과 같은 출처 서버 경유

**Files:** Create `MailTrial/{MailTrialAuth,MailTrialEndpoints,MailTrialBoundary,MailTrialCleanup}.cs`; modify `Program.cs`, `Observability/Telemetry.cs`, API csproj; Create `web/src/app/api/mail-trial/[...segments]/route.ts`, `web/src/lib/{mailTrialProxy,mailTrialProxy.test}.ts`; Test `backend/tests/LexWatch.Tests/{MailTrialAuthTests,MailTrialEndpointTests}.cs`.

**Interfaces:** `/api/mail-trial/config` readiness only; POST `/connect`; GET `/oauth/callback`, `/session`, `/runs`, `/runs/{id}`; POST `/send`, `/runs/{id}/{check,decisions,parties,complete,read}`, `/logout`. `MAIL_TRIAL_ENABLED/ORIGIN/GATEWAY_KEY/ACCOUNT_KEY/GOOGLE_CLIENT_ID/GOOGLE_CLIENT_SECRET/ALLOWED_EMAILS`. Configured test accounts only. BFF forwards fixed allowlisted paths, controlled cookies and Location, never arbitrary host or public demo role.

- [ ] Step1: 표준 OIDC를 가짜 discovery/signing keys/backchannel로 검사해 state·nonce·PKCE·재사용·audience/issuer/만료·부분 권한 동의·허용 이메일을 먼저 실패시킨다. 비로그인/가짜 역할/잘못된 gateway·Origin·CSRF와 logout, no-store, token 부재, encoded path/외부 Location/쿠키·헤더 전달을 검사한다.
- [ ] Step2: OpenID Connect10.0.16을 설치하고 `ResponseType=code`, `ResponseMode=query`, `UsePkce=true`, nonce/상관 쿠키 Lax를 설정한다. 고정 공개 callback URI를 인가·코드 교환 양쪽에 사용한다. 완성된 ticket에서만 메모리 세션을 만들고 provider token을 로그인 쿠키에 넣지 않는다.
- [ ] Step3: gateway 경계 → authentication → endpoints 순서, Origin·CSRF, 보호 쿠키와 서버 경유를 구현한다. 경로·헤더·Location을 allowlist하고 응답은 no-store. Gmail/OAuth 요청의 PII 추적과 예외 로그를 차단한다. 설정이 없으면 실제 모드 준비 안 됨을 반환하며 기존 앱은 정상 시작한다.
- [ ] Step4: backend 전체와 proxy Vitest, web 타입·lint 검사. Expected: 실패0, 공개 데모 회귀 없음.
- [ ] Step5: 인증·경유 경계를 커밋한다.

## Task 4: 실제·가상 체험 화면

**Files:** Modify `web/src/app/intake/page.tsx`; Create `web/src/components/mail-trial/{MailTrialWorkspace,MailTrialDetail}.tsx`, `web/src/lib/{mailTrial,mailTrial.test}.ts`; reuse existing public IntakeWorkspace unchanged.

**Interfaces:** `mailTrialFetch` same-origin only, session/CSRF and endpoint DTOs from Task2/3. Actual mail state is distinct from virtual IntakeStatus. OAuth returns `/intake?mode=real` with safe error code only.

- [ ] Step1: 실제 송수신과 가상 관계 라벨, 불명확 전송 재시도 금지, 만료/401 시 개인 상태 삭제와 재연결, CSRF·오류 계약 검사를 먼저 실패시킨다.
- [ ] Step2: Next.js 로컬 docs를 읽고 두 모드, 권한 안내, 본인 주소와 고정 본문 미리보기·발송 확인 창, 2분 수신 확인 및 수동 확인, 개인 심사·보완·알림·완료·로그아웃을 구현한다. 실제 모드에서 공개 역할 쿠키로 권한을 판단하지 않는다.
- [ ] Step3: 브라우저로 가상 모드 회귀와 비연결/연결/전송/미수신/개인 심사/만료를 확인한다. 고정 provider 연결 검증은 실제 Google 송수신으로 보고하지 않는다. 390px·다크·키보드와 요청 중복을 확인한다.
- [ ] Step4: web 전체 test/type/lint/build. Expected: 모두 통과.
- [ ] Step5: UI를 커밋한다.

## Task 5: 실제 설정·검토·운영 반영

**Files:** Update `.env.example`, `docs/deploy.md`, README/history, feature docs and `reviews/2026-12-09-validation.md`; add current mode flow diagram under `docs/diagrams` and raster under `docs/images`.

- [ ] Step1: 기존 다른 프로젝트를 바꾸지 않고 LexWatch용 Google Cloud/Web OAuth 설정과 테스트 사용자를 준비한다. 비밀값은 운영 환경변수에만 넣고 프로바이더 과금·일반 공개 검증을 임의 활성화하지 않는다. 계정 로그인·Google 최종 권한 동의는 필요 시 사용자 takeover로 완료한다.
- [ ] Step2: backend/web 전체, AI 회귀·계약, API/Web Docker를 검증하고 fresh-context whole-branch review를 수행한다. 중요한 지적은 실패 재현 후 한 번의 수정 작업과 전체 검사로 해결한다.
- [ ] Step3: 승인된 PR·병합·자동 배포를 수행한다. 실제 Google 동의 뒤 본인 주소 시험 메일1건의 Gmail 발송, INBOX 수신과 개인 접수·알림을 확인한다. 실제 토큰·주소·원문이 공개 조회/로그/AI에 없음을 확인한다.
- [ ] Step4: README 이전 이력과 두 모드/실제 검증 범위/20분·재시작 제약/Google 테스트 계정 제한을 정확히 기록한다. 실제 계정 단계가 미완료면 미완료로 남기며 성공을 주장하지 않는다.
- [ ] Step5: 검증과 운영 상태를 기록하고 로컬 검증 프로세스를 정리한다.

## 실행 환경

.NET은 `DOTNET_ROOT=/Users/hyuno/.dotnet`와 `/Users/hyuno/.dotnet/dotnet`을 사용한다. PG는 전용 loopback55441 컨테이너의 `lexwatch_gmail_test`를 사용하고 실제 운영 DB를 테스트에 쓰지 않는다. 기존 공개 접수와 Deep Agents 설정·수집·보존 예약을 바꾸지 않는다.
