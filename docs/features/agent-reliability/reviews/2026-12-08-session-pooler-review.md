# 운영 세션 풀러 호환성 수정 검토

2026-12-08 LangGraph 운영 활성화 준비 중 발견한 문제다. 이 문서는 활성화 완료 기록이 아니다.

## 재현과 수정

1. Supabase 세션 풀러 포트 5432에서 `options=-csearch_path=agent_runtime`을 전달해도 `current_schema()`는 `public`이었다. 초기화가 만든 빈 테이블 5개는 전용 스키마로 옮겼다. 데이터 행은 없었고 체크포인터 마이그레이션 10개 기록만 있었다. 서비스 계정에는 업무 테이블 읽기, 전용 스키마 생성과 마이그레이션 테이블 읽기 권한이 없음을 확인했다.
2. 연결 직후 SQL `SET search_path TO agent_runtime`을 실행하도록 관리 초기화·정리, 소유권 잠금 연결과 풀의 각 물리 연결을 보완했다. 같은 세션의 별도 연결에서 자문 잠금 획득, 경합 거절, 해제 후 재획득을 확인했다.
3. 독립 코드 검토에서 `ConnectionInfo.backend_pid`가 풀러가 전달하는 프로토콜 PID라는 지적을 받았다. 운영 연결에서 SQL `pg_backend_pid()`와 일치하지 않음을 확인했다. 잠금 획득과 같은 SQL 문장에서 실제 PID를 받아 장부와 체크포인터 저장의 소유권 검증에 사용하도록 수정했다.

## 회귀 검사

`test_agent_session_schema.py`는 운영 DB와 연결하지 않는다. `AGENT_TEST_DSN`의 격리 PostgreSQL에서 일회용 DB를 만들고 검사 후 삭제한다.

- 시작 옵션을 비웠을 때 기존 코드는 `agent_runtime.analyses` 대신 `public.analyses`를 생성해 실패했다.
- 프로토콜 PID를 0으로 바꿨을 때 기존 코드는 첫 `owner.reserve()`에서 `ANALYSIS_LOCK_LOST`로 실패했다.
- 수정 후 전용 스키마 위치, 실제 PID, 장부 예약과 읽기, 체크포인터 읽기, 완료 저장, 풀 연결의 스키마와 오래된 분석 정리가 통과했다.
- 최종 Python 전체 271개가 8.83초에 통과했다. 실제 PostgreSQL 테스트를 포함하고 생략은 없었다.

## 독립 검토

`requesting-code-review` 절차의 독립 읽기 전용 검토자는 처음 프로토콜 PID 문제를 Important 1건으로 보고했다. 수정 후 재검토에서 지적 사항 없음, 전체 테스트 통과를 조건으로 병합 가능 판정을 받았다. 위 전체 테스트 결과로 그 조건을 충족했다.

검토자가 판단하지 않은 범위는 운영 풀러 설정과 배포 버전, 초기화 테이블의 운영 복구 조치였다. 이 범위는 운영자가 앞의 직접 접속과 카탈로그 검사로 별도 확인했다. 실제 모델 정확도와 운영 전환 후 복구는 이 코드 리뷰의 판정 범위에 포함하지 않는다.

참고: [Supavisor 클라이언트 핸들러](https://github.com/supabase/supavisor/blob/main/lib/supavisor/client_handler.ex), [프로토콜 구현](https://github.com/supabase/supavisor/blob/main/lib/supavisor/protocol/server.ex), [Supabase 연결 모드](https://supabase.com/docs/guides/database/connecting-to-postgres).
