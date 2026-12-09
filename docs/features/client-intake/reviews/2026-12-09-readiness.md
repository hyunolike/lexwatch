# Client intake 구현 준비성 검토

- 검토일: 2026-12-09
- 방식: fresh-context builder readiness check. 구현 전에 중요한 추측이 필요한 부분만 검토했다.
- 범위: 샘플 접수의 상태 전이, 요청·레지스트리 버전과 동시성, 기존 사건 상대방의 업무 연락, 데모 역할별 응답 경계.
- 한계: 코드 구현이나 실행 검증을 하지 않았다. 법률 의견 또는 EGM 전체 5단계 검토가 아니다. 자격 증명, 운영 시스템, 다른 에이전트의 기록과 부모 대화는 읽지 않았다.

## 중요한 미정 사항

### 1. `request_information`은 보완 후 다시 심사할 수 있는가?

`design.md`는 심사 action에 `request_information`을 포함하면서 “결정한 요청은 입력 수정·재심사로 되돌리지 않는다”라고 규정한다. `plan.md` Task 2도 미결정 상태만 수정·재검사할 수 있게 한다. 이 문구대로 모든 심사 action을 최종 결정으로 처리하면 정보 보완을 요청한 접수는 당사자를 보완하거나 재검사할 수 없다. 반면 대표 시나리오와 Task 4는 정보 보완 뒤 재검사를 요구한다.

**질문:** `request_information`은 `NeedsInformation`으로 되돌리는 비최종 조치이고, 수정·재검사를 막는 최종 결정은 `clear`와 `decline`만인가?

이 구분은 서버의 허용 상태 전이, 결정 이벤트 의미, 보완 화면의 동작과 회귀 검사에 직접 영향을 준다. 의도대로 보완할 수 있게 하려면 최종 여부를 action 또는 상태로 명시해야 한다.

그 밖에 지정된 검토 범위에서 구현 전에 별도 판단이 필요한 중요한 공백은 발견하지 못했다. 특히 제한 후보의 일반 clear 금지, 기존 사건 연락의 발신자 참여 관계 확인, 역할별 DTO 분리, 트랜잭션 advisory lock과 레지스트리 공유 행 잠금, 요청·레지스트리 버전 충돌 응답은 구현 방향을 정할 만큼 명시되어 있다.

## 실제 읽은 파일

- `/Users/hyuno/.codex/plugins/cache/claude-plugins-official/superpowers/7.0.2/skills/brainstorming/builder-check-prompt.md`
- `docs/features/client-intake/spec.md`
- `docs/features/client-intake/design.md`
- `docs/features/client-intake/plan.md`
- `backend/src/LexWatch.Api/Data/LexWatchDb.cs`
- `backend/src/LexWatch.Api/Demo/DemoSeeder.cs`
- `backend/src/LexWatch.Api/Program.cs`
- `backend/tests/LexWatch.Tests/PostgresFixture.cs`
