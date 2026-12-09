# Client intake and conflict review implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 고정 가상 메일로 고객·상대방 관계 확인, 신규 의뢰 심사와 제한, 기존 사건 연락 전달, 내부 알림을 시연한다.

**Architecture:** .NET typed 규칙과 버전 있는 가상 관계 레지스트리, 접수·이벤트·알림 4개 DB 테이블을 사용한다. Next.js의 기존 디자인 시스템에 업무지원 페이지를 추가한다. 실제 메일 수신, 외부 발송과 AI 판단은 추가하지 않는다.

**Tech Stack:** .NET 10, EF Core/Npgsql 10, PostgreSQL, Next.js 16, React 19, TypeScript, 기존 DS 토큰.

**Spec:** [spec.md](spec.md), [design.md](design.md)

## Global Constraints

- 고정 샘플 전용. 서버 fixture ID와 사유 코드, 샘플이 허용한 당사자 선택만 받는다.
- 기존 법령 분석과 승인, Deep Agents 설정 및 agent_runtime 데이터를 변경하지 않는다.
- 데모 역할은 lawyer/partner/admin. 실제 인증이나 고객정보 보호라고 주장하지 않는다.
- 같은 사건 반대편 등 제한 후보를 clear나 담당자 변경으로 해제하지 않는다.
- 관계 조회 실패와 입력 부족을 후보 미발견으로 바꾸지 않는다.
- request xmin, registry xmin과 트랜잭션 lock 7462001을 사용한다. 결정과 알림은 원자 저장한다.

## Review Focus

- 상대방 대리인의 기존 사건 연락을 신규 수임과 혼동하지 않는가: Task1/2의 role+matter 검증 검사.
- 정확한 신규 고객 요청의 상대방이 과거 고객·상담 당사자인 경우 누락하지 않는가: Task1의 양쪽 party 검사.
- 관계 변경과 오래된 UI 승인이 겹칠 때 이전 결과를 쓰지 않는가: Task2의 registry row lock과 stale 검사.
- 응답이나 역할 전환에서 미결정 상담 내용이 변호사 화면으로 새지 않는가: Task2 API 노출 검사, Task3 브라우저 역할 전환.
- 같은 메일 동시 접수와 두 번의 결정에서 알림과 이력이 중복되지 않는가: Task2의 실제 PG 동시성 검사.

## Task 1: 가상 관계와 결정적 검사

**Files:** Create `backend/src/LexWatch.Api/Intake/IntakeModels.cs`, `IntakePolicy.cs`, `IntakeSamples.cs`; Test `backend/tests/LexWatch.Tests/IntakePolicyTests.cs`.

**Interfaces:** `IntakeRegistryData`(Parties, Matters, Relationships, Consultations), `IntakeInput`, `IntakeCheck`(Status, Findings, Owner); `IntakePolicy.Check(IntakeInput input, IntakeRegistryData registry)`; `IntakeSamples.Registry`, `.All`와 `.Find(string id)`.

- [ ] Step1: 정상 기존 연락과 상대방 대리인 연락, 신규 의뢰, 양쪽 party의 현재·과거 관계, 동명이인·누락, 고정 ID를 대상으로 실패 검사를 작성한다.
- [ ] Step2: `dotnet test ... --filter FullyQualifiedName~IntakePolicyTests`가 새 타입/기능 부재로 실패함을 확인한다.
- [ ] Step3: 9개 이상 고정 샘플과 검사 규칙을 구현한다. 입력 ID만으로 상대방 이력이 확정되지 않으며 실제 registry 관계를 읽는다.
- [ ] Step4: 동일 검사 통과와 기존 백엔드 검사 통과를 확인한다.
- [ ] Step5: 도메인 검사 구현을 커밋한다.

## Task 2: 영속 접수와 심사 API

**Files:** Create `backend/src/LexWatch.Api/Intake/IntakeStorage.cs`, `IntakeContracts.cs`, `IntakeService.cs`, `IntakeEndpoints.cs`; Modify `Data/LexWatchDb.cs`, `Program.cs`, `Demo/DemoSeeder.cs`; generate migration/Designer/snapshot under `Data/Migrations/`; Test `backend/tests/LexWatch.Tests/IntakeTests.cs`, modify `PostgresFixture.cs` reset.

**Interfaces:** EF `IntakeRegistry/IntakeRequest/IntakeEvent/IntakeNotice`; `IntakeService` exposes receive/list/detail/registry/parties/recheck/decide/complete/read operations. DTOs follow design endpoint table; `IntakeFailure(int status,string code,string message)` maps public errors. New service uses `LexWatchDb` and `TimeProvider`.

- [ ] Step1: 실제 PG로 중복·동시 접수, stale request/registry, 제한 우회, 승인+알림 원자성, 역할별 GET/POST와 notice 읽음, 초기화 검사를 먼저 작성하고 실패 확인.
- [ ] Step2: 4개 EF 테이블과 유일 제약, JSONB, xmin 및 관계를 설정하고 EF migration을 생성한다. 현재 PG 빈 테스트 DB에 적용한다.
- [ ] Step3: 모든 mutation에서 트랜잭션 advisory lock과 registry FOR SHARE, 버전 대조를 구현한다. 미결정만 재검사·수정 가능, 기존 수신의 재요청은 원래 상태 유지.
- [ ] Step4: 경로와 필터, 파트너/변호사 DTO 경계를 구현한다. 샘플 접수는 임의 본문을 거절하고 고정 자료만 사용한다. 기존 데모 reset과 초기화 안전성을 검증한다.
- [ ] Step5: 실제 PG 백엔드 전체 `Category!=eval` 통과와 migration model drift 검사 후 커밋한다.

## Task 3: 업무지원 화면

**Files:** Create `web/src/lib/intake.ts`, `intake.test.ts`, `web/src/app/intake/page.tsx`, `web/src/components/intake/IntakeWorkspace.tsx`, `IntakeDetail.tsx`; Modify `web/src/components/ds/AppHeader.tsx`, `web/src/components/CommandPalette.tsx`.

**Interfaces:** backend DTO를 TypeScript로 정의한다. 기존 `apiFetch`, `useRole`, `WakeGate`, Button/Callout/EmptyState/DS tokens를 재사용한다. `/intake` 메뉴, 고정 샘플 접수, 역할별 목록·상세, 허용 party 선택, 사유별 심사와 재검사, 읽음·완료를 제공한다.

- [ ] Step1: stale 409/실패 시 UI가 사용하는 공개 오류와 사유 선택, 결과 제목 표시의 계약 검사를 작성하고 실패 확인.
- [ ] Step2: 설치된 Next.js의 client/page 문서를 읽고 화면을 구현한다. role 변경은 컴포넌트를 remount하며 민감 상세는 서버 허용 응답만 표시.
- [ ] Step3: 키보드 라벨·focus·중복 클릭 방지, 390px 한 열 배치와 다크 모드를 확인한다. 승인·제한 전 확인 절차를 사용한다.
- [ ] Step4: `pnpm test`, 타입 검사와 lint, `pnpm build`를 실행한다.
- [ ] Step5: 화면과 메뉴를 커밋한다.

## Task 4: 연결 검증과 공개 문서

**Files:** Modify root `README.md`, `docs/features/client-intake/{spec,design,tasks}.md`; Create `reviews/2026-12-09-validation.md`와 독립 검토 기록. 필요한 배포 문서는 `docs/deploy.md`에 샘플 전용 범위를 추가한다.

**Interfaces:** 새 `/intake` 화면에서 실제 API/격리 PG를 사용한다. 역할별 API 응답과 UI 결정을 함께 대조한다.

- [ ] Step1: 실제 API를 격리 DB로 띄워 정상 신규 심사→배정→알림 읽음→완료, 제한 후보 clear 거절, 기존 상대방 서류, 정보 보완과 재검사를 브라우저로 확인한다.
- [ ] Step2: .NET 전체, 웹 test/type/lint/build, API 계약 drift, Docker build를 변경에 맞게 실행한다. Python은 API 계약과 기존 회귀를 확인한다.
- [ ] Step3: fresh-context whole-branch review 후 material finding을 실패 재현→수정→전체 검사로 해결한다.
- [ ] Step4: 현재 README에 샘플 기능과 범위를 설명하고 예전 README는 보관 링크로 연결한다. 실제 메일/AI 수임판단으로 표현하지 않는다.
- [ ] Step5: 승인된 PR·병합·자동 배포 경로를 완료하고 운영 샘플 API와 `/health` SHA, Deep Agents 설정 유지, 예약 상태를 확인한다.

## 검증 명령

로컬 SDK는 `/Users/hyuno/.dotnet/dotnet` 10.0.404다. `LEXWATCH_TEST_DATABASE`는 loopback 55441의 `lexwatch_intake_test`만 사용한다. 기존 프로젝트와 무관한 Docker 컨테이너나 실제 DB는 정리하지 않는다. 테스트 명령은 ledger에 기록한다.
