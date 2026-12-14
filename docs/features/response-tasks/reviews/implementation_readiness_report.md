# Stage 9: Implementation Readiness

- `/root/egm_readiness`: persona, implementation-readiness standard, 상세 계획과
  연결 계약 및 context 읽기 확인. Blocker/Major 없음. 정책·오류·검증 연결 확인.
- `/root/egm_codebase`: persona, standard, 대상과 기존 엔터티·DB·승인·알림·DI·CORS·
  작업 토큰·초기화·시험 기반·근거 처리·웹·워크플로 실제 읽기 확인. 중요 불일치 없음.
- `/root/egm_plan_style`: persona, 대상과 상태 자료 실제 읽기 확인.

## S9-1 Major: 승인과 검토 진행 상태가 이전 초안 상태로 남음

대상의 ‘현재 환경 확인과 남은 승인’은 아직 승인과 독립 검토 전이라고 적어
진행 문서와 다르게 읽힐 수 있었다. 실제 사용자 계획 승인과 Stage 5~8 완료,
Stage 9 진행 상태로 정정했다. 구현·기능 검증을 이미 마쳤다고 표시하지 않았다.

모든 reviewer는 fresh context에서 읽기 전용으로 검토했다. 파일 수정과 빌드 없음.

## 구현 주의

기존 apiFetch는 모든 503을 waking으로 처리한다. 대응 업무 fetch는 TASK_BUSY를
구분할 수 있도록 503의 JSON 코드를 먼저 해석한다.
