# 의뢰 접수와 이해충돌 확인 진행 상태

사용자가 흐름도를 확인한 뒤 기능 개발을 요청했다. 공개 데모에 맞춰 고정 샘플 메일을 먼저 구현한다고 알리고 진행했다. 메일 공급자 선택을 받은 것으로 간주하지 않았다.

- [x] 국내 수임 제한과 Clio, Intapp, Front 레퍼런스 조사
- [x] 명세와 저장·버전·역할 계약, 독립 설계 검토
- [x] 9개 가상 메일과 실제 관계 기반 검사
- [x] 접수, 결정, 이력과 내부 알림의 영속 저장
- [x] 중복 수신과 동시 결정, 오래된 요청·관계 버전 거절
- [x] 파트너 심사와 변호사 처리 화면, 업무지원 메뉴
- [x] 실제 PostgreSQL API 검사와 브라우저 연결 확인
- [x] README 이력 보관과 현재 흐름도·구조도 추가
- [x] 독립 최종 코드 검토와 주요 지적 수정
- [x] 최종 기능 커밋 CI의 backend/ai/openapi-drift/web/docker 통과

## 릴리스 확인

[PR #61](https://github.com/hyunolike/lexwatch/pull/61)을 `46e3bbc`로 병합하고 첫 운영 반영을 완료했다. [main CI 48239582639](https://github.com/hyunolike/lexwatch/actions/runs/48239582639)의 검사 5개와 웹·API·AI 배포가 모두 성공했다. API health와 Render 배포 커밋, 실제 운영 샘플과 역할별 화면도 확인했다. [운영 확인 상세](reviews/2026-12-09-validation.md#첫-운영-반영-결과)

후속 배포는 [main CI](https://github.com/hyunolike/lexwatch/actions/workflows/ci.yml?query=branch%3Amain)를 기준으로 확인한다.

현재 범위는 고정 가상 데이터다. 실제 Gmail·Outlook 수신과 OAuth, 사용자 인증, 실제 고객 자료 입력, 외부 회신은 구현하지 않았다. 기존 Deep Agents의 공개 법령 분석은 바꾸지 않았다.

[검증 기록](reviews/2026-12-09-validation.md), [실행 계획](plan.md), [명세](spec.md), [설계](design.md)
