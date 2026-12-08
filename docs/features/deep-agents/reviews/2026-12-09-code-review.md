# Deep Agents 전체 브랜치 검토와 수정

기준 `5edc0ae..c843dc6`. 독립 검토자는 실제 SDK 연결, 원문과 생성 메모 분리, PostgreSQL 자식 복구를 확인했다. 최초 판정은 Important 5건으로 병합 보류였다. Critical과 Minor는 없었다. 전체 5단계 EGM 검토 완료를 뜻하지 않는다.

| 발견한 문제 | 수정과 재현 검사 |
|---|---|
| `edit_file`이 크기를 검사하기 전에 문자열을 증폭할 수 있음 | UTF-8 예상 크기를 SDK 치환 전에 검사. `test_note_edit_checks_projected_size_before_sdk_replacement` |
| 부모와 자식 공급자가 같은 tool call ID를 만들면 이력 충돌 | wire ID는 유지하고 업무 호출 ID에 그래프 namespace 해시를 포함. `test_provider_ids_can_repeat_between_parent_and_child` |
| 입력 또는 자식이 확보한 원문의 동일 ID 충돌이 안전한 보류로 변환되지 않음 | 알려진 `EVIDENCE_CONFLICT`만 안전하게 변환. initial/child source conflict 검사 |
| 공급자 인수 파싱 예외와 배열 인수가 밖으로 전파됨 | bridge에서 `OutputInvalid`와 잘못된 인수를 `INVALID_MODEL_OUTPUT`으로 변환. 원문 오류 제외 검사 |
| 복원 codec이 태그 없는 배열, NaN, 잘못된 envelope를 허용하거나 타입 오류 발생 | 닫힌 envelope 형태와 유한 숫자만 허용. 잘못된 값 네 종류는 `UNSAFE_SOURCE_DATA` |

수정 전 회귀 검사 8개가 실패하는 것을 확인했고 수정 후 통과했다. 자식 원문 충돌, 부모/자식 pending writes 동시 크기 경쟁, 비밀정보 차단과 모드 복귀 예산 보존도 추가했다. 최종 Python 전체 308개 통과, DB 검사 생략 없음.

자동 요약과 SDK 암묵적 파일 offload 비활성화는 승인 범위의 제한으로 유지한다. 중단된 부모 task가 재진입하면 도구 시도 예산은 다시 차감하지만 완료한 자식 원문 조회는 재사용한다. 운영 검증은 별도 [진행 상태](../tasks.md)로 추적한다.
