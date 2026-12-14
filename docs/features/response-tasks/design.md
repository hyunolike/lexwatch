# 시행일 기반 대응 업무 관리 설계 초안

- 작성: hh.jang
- 날짜: 2026-12-14
- 상태: 독립 설계 검토와 구현·로컬 검증 완료. 운영 상태는 main CI 배포 이력 참조.
- 요구사항: [spec.md](spec.md)
- 진행 상태: [tasks.md](tasks.md)

## 개요

승인된 법령 검토를 담당자가 처리할 업무로 연결한다. 사용자는 검토 결과에서
대응 업무를 만들고, 담당자와 내부 기한을 지정한 뒤 진행과 완료를 기록한다.
기한이 다가오거나 지난 미완료 업무를 확인하고 원래 검토와 근거로 돌아갈 수 있다.

## 해결할 문제

현재 LexWatch는 공포 법령을 수집하고 그룹별 영향 분석 초안을 준비한다.
변호사가 초안과 근거를 확인해 승인하면 필요한 파트너 승인 뒤 데모 알림을 만든다.
그러나 안내를 읽은 뒤 실제 대응 업무를 누가 맡았는지, 시행 전 무엇을 마쳐야
하는지와 아직 끝나지 않은 일이 무엇인지는 확인할 수 없다.

알림 발송과 업무 완료는 서로 다르다. 업무를 완료하더라도 법령 준수 전체가
확인됐다고 표현하지 않는다. 법령의 대표 시행일도 조문별 적용 시점이나 내부
업무 마감일을 대신할 수 없다.

## 목표

1. 최종 승인된 검토에서 사람이 대응 업무를 생성한다. AI 분석과 근거를 참고하되
   담당자, 기한과 업무 내용은 사람이 확인한다. RT-01~03.
2. 법령의 시행일, 사람이 확인한 적용일과 내부 업무 기한을 구분한다.
   날짜가 불명확하면 확인 필요 상태를 보인다. RT-04~05.
3. 진행 상태, 지연 업무와 기한 알림을 통해 남은 일을 확인한다. RT-06~07, RT-10.
4. 변경 이력과 원래 검토의 연결을 보존한다. 재전송과 동시 수정으로 결정이
   사라지거나 중복 업무가 생기지 않도록 한다. RT-08~09.
5. 기존 공개 데모의 가상 자료와 역할 경계를 유지하고, 작은 화면과 키보드에서도
   같은 흐름을 체험할 수 있게 한다. RT-11~12.

## 제외 범위

고객별 영향 분류, 보고서 출력과 사내 규정 검토는 후속 후보로 남긴다.
이번에는 실제 고객 자료나 파일을 받지 않고 외부 메시지를 보내지 않는다.
새 AI 호출을 추가하거나 법적 적용 여부와 준수 여부를 자동 확정하지 않는다.
인증과 조직별 권한 체계 전환도 별도 작업이다.

## 핵심 사용자 흐름

### 승인된 분석에서 업무 만들기

- 전제: 검토가 최종 승인됐고 사용자가 승인된 초안과 근거를 확인했다.
- 행동: 업무 내용, 가상 담당자와 내부 기한을 확인하고 생성한다.
- 결과: 업무가 검토와 연결되며, 생성 이력과 함께 목록에서 확인된다.
  같은 요청을 다시 보내도 별도 업무를 만들지 않는다.

### 기한과 적용 시점 구분하기

- 전제: 법령의 대표 시행일은 있지만 특정 조문의 적용 시점은 추가 확인이 필요하다.
- 행동: 적용 시점 확인 필요를 표시하고 내부 검토 기한을 지정한다.
- 결과: 업무 기한을 법적 시행일로 잘못 표시하지 않는다. 이후 적용일을 확인하면
  해당 근거와 변경 이력이 남는다.

### 지연 업무 처리하기

- 전제: 내부 기한이 지난 미완료 업무가 있다.
- 행동: 목록과 내부 알림에서 해당 업무를 열고 완료 근거를 기록한다.
- 결과: 완료 이력은 남으며 미완료와 지연 집계에서 제외된다.
  법령 검토의 승인이나 알림 상태를 바꾸지는 않는다.

## 기술 설계

### 기존 시스템과 연결

업무의 생성과 변경, 날짜 판정과 알림은 기존 .NET API와 PostgreSQL이 처리한다.
Next.js에는 `/response-tasks` 목록과 상세 영역을 추가하고 검토 상세에서 해당
검토의 업무로 연결한다. Python 분석 서비스와 AI 계약은 변경하지 않는다.

```mermaid
flowchart TD
  approved[최종 승인된 검토] --> context[승인 초안과 근거 확인]
  context --> human[사람이 업무 내용과 담당자 및 내부 기한 확정]
  human --> save[업무와 생성 이력 저장]
  save --> list[대응 업무 목록과 상세]
  list --> update[담당자 및 날짜 수정 또는 상태 변경]
  update --> history[업무와 변경 이력 함께 저장]
  clock[예약 실행] --> reconcile[기한 알림 정리와 생성]
  history --> reconcile
  reconcile --> notices[현재 유효한 내부 알림]
  notices --> list
```

분석 승인과 업무 완료는 별개다. 업무를 바꿔도 `GroupReview`, `Approval`,
기존 `Notification`과 분석 `StepRun`은 수정하지 않는다. 대응 업무 알림은
업무 목록에서 표시하며 기존 개정 안내 알림함에 섞지 않는다.

### 역할과 담당자

기존 `X-Demo-Role` 헤더를 재사용한다. 알려지지 않은 역할과 헤더 누락은 403이다.

| 동작 | 변호사 | 파트너 | 관리자 |
|---|---|---|---|
| 업무 목록, 상세와 가상 담당자 조회 | 허용 | 허용 | 허용 |
| 승인된 검토의 업무 작성 자료 조회 | 허용 | 허용 | 허용 |
| 업무 생성, 담당자와 기한 변경 | 허용 | 허용 | 금지 |
| 시작, 완료, 취소와 재개 | 허용 | 허용 | 금지 |
| 대응 업무 알림 읽음 | 허용 | 허용 | 금지 |
| 기한 알림 예약 작업 실행 | 역할 헤더로 실행 불가 | 역할 헤더로 실행 불가 | 역할 헤더로 실행 불가 |

예약 작업은 기존 `X-Job-Token`을 검사한다. 관리자 역할은 작업 토큰을 대신하지
않는다. 화면에서 버튼을 숨기는 것과 별도로 API에서도 역할을 검사한다.

담당자는 이 기능의 고정 가상 목록 세 명이다. ID는 `demo-labor`,
`demo-privacy`, `demo-finance`, 표시는 각각 ‘가상 노동 담당자’, ‘가상 개인정보
담당자’, ‘가상 금융 담당자’다. null은 미배정이다. 담당자는 작업 책임을 보여 주는
표시이며 로그인 주체나 열람 권한이 아니다. 접수의 사건 담당자나 실제 Gmail
계정을 가져오지 않는다. 변경 이력은 담당자와 별도로 조작한 데모 역할을 남긴다.

### 승인 검토와 근거

업무 작성 자료 조회와 생성 모두 검토가 `Approved` 또는 `Notified`인지 확인한다.
승인 이후 남을 수 있는 `notify` 단계는 생성을 막지 않는다. 해당 검토 실행에서
해당 그룹에 속한 `notify` 이외의 분석·검사 단계가 Pending, Running 또는
RetryScheduled이면 생성을 거절한다. 다른 그룹의 진행 상태는 차단 조건이 아니다.
최신 승인 초안이 없으면 생성하지 않는다.

업무는 생성 시점의 초안 버전과 선택한 근거를 고정한다. 입력으로 받은 근거 ID는
그 검토 실행에 속하고 실제 본문이 있는 법령 또는 신구조문이어야 한다.
발견 목록만 있는 판례나 행정규칙은 근거 선택지에서 제외한다. 본문은 기존
`EvidenceContent.Read`와 `Text`로 읽어 원문 출처 정보가 있는 경우 함께 표시한다.
재현 자료는 원문 연결이 없어도 본문을 볼 수 있지만 ‘재현 근거’로 표시한다.

생성에 필요한 참조 근거는 1~5개다. 검토에 선택 가능한 근거가 없으면 생성
버튼을 비활성화하고 서버도 `EVIDENCE_REQUIRED`로 거절한다. 승인 초안 문장을
복사해 작성할 수 있지만 모델이 내용을 새로 작성하거나 법률적 의무로 확정하지
않는다. 저장하는 근거 본문과 해시는 서버가 조회하며 브라우저가 보낸 본문을
신뢰하지 않는다. 근거 ID는 기존 `EvidenceContent.Key`와 같은 정규화 규칙을 쓴다.

### 저장 모델

기존 EF Core 마이그레이션으로 다음 세 테이블을 추가한다. 런타임 DDL이나
새 저장소를 도입하지 않는다.

| 테이블 | 저장할 정보와 제약 |
|---|---|
| `ResponseTasks` | GUID ID, `GroupReviewId` FK, 유일한 생성 요청 UUID, 생성 요청의 정규화 해시와 생성 역할, 제목과 설명, 담당자 ID, 내부 기한 `date?`, 적용일 `date?`와 확인 메모 및 근거 ID, 상태, 완료 메모와 링크, 승인 초안 버전과 근거 스냅샷 JSONB, 알림 주기 번호, 이벤트 순번, 생성·수정·완료 시각과 PostgreSQL `xmin` 버전 |
| `ResponseTaskEvents` | GUID ID, 업무 FK, 업무별 증가 Sequence, 종류, 이전·이후 값 JSONB, 사유, 조작한 데모 역할과 시각. 업무 생성과 모든 실질 변경에서 추가하며 사용자 수정·삭제 API 없음 |
| `ResponseTaskNotices` | GUID ID, 업무 FK, 생성 당시 기한과 알림 주기 번호, 종류 `due_soon` 또는 `overdue`, 생성·읽음·무효화 시각. `(TaskId, ReminderCycle, Kind)` 유일 제약 |

업무와 검토, 이력·알림과 업무는 각각 cascade FK로 연결한다. 근거 스냅샷에는
근거 ID, 종류, 제목, 공개 URL, 본문, 수집 시각과 본문 해시를 저장한다.
초안과 근거 테이블을 가리키는 별도 FK는 만들지 않는다. 근거 전체 크기는
UTF-8 128 KiB까지이며 넘으면 잘라 저장하지 않고 `EVIDENCE_TOO_LARGE`로 거절한다.
API가 스냅샷 값을 클라이언트에 입력받는 경로는 없다.

최신 상태와 날짜에 목록 조회용 인덱스를 둔다. 목록은 업무와 검토의 법령명,
그룹과 대표 시행일을 함께 조회한다. 상세의 근거는 생성 시점 스냅샷을 보여 준다.
대표 시행일은 현재 법령에서 읽는 참조 정보이며 업무 기한을 자동 변경하지 않는다.

### 입력과 날짜

- 제목은 trim 후 1~160자, 설명은 0~2000자다. 근거는 고유한 ID 1~5개다.
- 내부 기한은 선택 사항이다. API는 `YYYY-MM-DD` 날짜 또는 null만 받는다.
  이미 지난 기한도 허용해 미처리 업무를 등록할 수 있다.
- 적용일 null은 ‘적용 시점 확인 필요’다. 대표 시행일이 있어도 처음에는 null이다.
  적용일을 입력하면 1~1000자의 확인 메모와 선택 근거 중 하나가 필요하다.
  이 표시는 사람의 확인 기록이며 시스템이 법률 해석을 검증했다는 뜻이 아니다.
- 적용일을 다시 null로 바꿀 때 확인 메모와 적용일 근거도 비우고 변경 사유를 남긴다.
- 날짜의 년도는 1900~9999 범위만 받는다. 시간이나 타임존을 날짜 입력에 섞지 않는다.
- 서버의 `TimeProvider`를 한국 시간으로 변환한 `DateOnly`를 ‘오늘’로 사용한다.
  기한 당일은 임박이며 다음 날부터 초과다. 브라우저 시각으로 지연을 판정하지 않는다.
- 완료에는 1~1000자 메모 또는 최대 2000자의 절대 HTTPS 링크 중 하나가 필요하다.
  링크는 사용자 정보, 제어문자와 공백이 없는 형식만 허용하고 서버에서 열지 않는다.
  화면에서는 `rel="noopener noreferrer"`로 연다. 파일 업로드는 없다.

### 상태 전이

| 현재 상태 | 가능한 전이 | 조건 |
|---|---|---|
| `Todo` | `InProgress`, `Completed`, `Cancelled` | 완료에는 완료 근거, 취소에는 사유 필요 |
| `InProgress` | `Todo`, `Completed`, `Cancelled` | 되돌림과 취소에는 사유, 완료에는 완료 근거 필요 |
| `Completed` | `Todo` | 재개 사유 필요. 이전 완료 근거는 이력에 보존하고 현재 완료 필드와 시각은 비움 |
| `Cancelled` | `Todo` | 재개 사유 필요 |

제목, 설명, 담당자, 기한과 적용일 편집은 Todo와 InProgress에서만 허용한다.
완료 근거의 정정은 완료 업무를 사유와 함께 재개한 뒤 다시 완료한다.
동일 상태로 전이하거나 동일한 값만 저장하는 요청은 `NO_CHANGE`로 거절해
이력이 불필요하게 늘어나지 않게 한다. 생성 상태는 항상 Todo다.

### 트랜잭션과 재전송

업무 생성·수정·상태 전이와 알림 정리는 트랜잭션 안에서 기존 데모 초기화와
같은 advisory lock `7461001`을 획득한다. 잠금을 먼저 얻은 뒤 필요한 행을
조회한다. 기존 `DemoSeeder`도 이 잠금을 사용하므로 초기화와 업무 저장이
겹치지 않는다. 읽기 API는 업무와 이력·알림의 조회를 read-only Repeatable Read
트랜잭션으로 묶어 서로 다른 상태가 섞이지 않도록 한다.

생성 요청 UUID는 브라우저가 제출 시작 시 한 번 만들며 통신 결과가 불명확한
동안 재사용한다. 서버는 검토 ID, 초안·작성 자료 버전, 제목·설명, 담당자, 날짜, 근거와 생성 역할을
정규화한 해시를 저장한다. 같은 UUID와 같은 값이면 기존 ID를 돌려준다.
같은 UUID에 다른 값이나 역할이면 `CREATE_REQUEST_CONFLICT`다. 이 비교는
현재 업무의 수정된 값이 아닌 원래 생성 요청 해시를 기준으로 한다.

생성 폼은 작성 자료의 초안 버전과 근거 변경 감지용 contextVersion을 함께 보낸다.
서버가 최신 승인 초안·근거와 대조해 다르면 `SOURCE_CHANGED`로 거절한다.
생성 UUID의 동일 요청 재전송 확인은
새 생성의 초안 버전 검사보다 먼저 하며 기존 업무를 다시 만들지 않는다.

모든 수정과 상태 전이는 `version`을 필수로 받는다. 잠금 뒤 현재 `xmin`과
비교해 다르면 `TASK_CHANGED`다. 업무와 이벤트, 필요한 알림 변경은 한 번의
트랜잭션으로 저장한다. 저장 후 최신 버전을 반환한다. 요청 취소나 DB 오류로
커밋되지 않으면 세 종류의 변경 모두 롤백한다. 초기화된 업무는 404를 반환한다.

이 잠금은 공개 데모의 쓰기를 순차 처리하므로 대규모 조직용 방식은 아니다.
작업 토큰의 예약 호출은 30초 상한과 1000개 업무 단위의 트랜잭션 배치를 사용한다.
배치마다 잠금을 해제하고 커서를 유지하며 다음 업무를 처리한다.
잠금 대기는 트랜잭션에서 `lock_timeout=5s`로 제한하고 초과하면
`TASK_BUSY`를 반환한다. 사용자 저장은 자동 재시도하지 않으며 읽기부터 갱신한다.

### 기한 알림

내부 기한까지 0~7일이면 `due_soon`, 기한이 오늘보다 이전이면 `overdue`다.
Todo와 InProgress만 대상이며 담당자 미배정도 같은 목록에서 알린다.
기한이 없거나 완료·취소인 업무에는 현재 알림이 없다.

알림은 생성과 관련 변경 직후 해당 업무에 대해 정리하고, 별도 예약 호출에서
전체 업무를 다시 정리한다. 조회 API는 알림을 생성하지 않는다. 처음 확인할 때
이미 기한을 넘겼으면 overdue만 생성한다. 과거 due_soon을 뒤늦게 만들지 않는다.

기한이 바뀌거나 완료·취소 업무를 재개하면 `ReminderCycle`을 1 증가시킨다.
같은 주기에는 같은 종류를 한 번만 만든다. 기한이 바뀌었거나 상태가 종료되면
이전 알림에 무효화 시각을 기록한다. 주기가 같아도 오늘 기준에 맞지 않는
due_soon은 현재 알림에서 제외하며 overdue 전환 시 무효화한다.
담당자 변경은 주기를 늘리거나 알림을 다시 만들지 않는다.

목록 조회 때도 현재 업무 상태, 기한, 주기와 서버의 오늘을 대조해 유효한 알림만
보인다. 예약 실행이 늦어져도 완료된 일이나 과거 기한의 알림을 현재 할 일로
보여 주지 않는다. 읽음은 공유 데모 표시이며 업무 완료가 아니다.

`POST /jobs/response-task-reminders`는 기존 작업 토큰 검사 후 실행한다.
성공 응답은 `{ checked, created, invalidated, completed }`이고,
시간 상한으로 일부만 처리하면 503 `REMINDERS_INCOMPLETE`와 처리 건수를 반환한다.
시각과 시간 상한은 주입한 `TimeProvider`와 요청 취소 토큰으로 검증한다.
실행 커서는 호출 단위이며 다음 호출은 전체를 다시 확인해 유일 제약으로 중복을 막는다.

예약은 별도 GitHub Actions 워크플로에서 KST 07:23과 09:23에 호출한다.
법령 수집의 실패나 AI 서비스 응답과 관계없이 API만 깨우고 실행한다.
중복 실행은 안전하며 이 워크플로에서 외부 메시지나 이슈를 생성하지 않는다.
마지막 전체 알림 검사 시각은 저장·제공·표시하지 않는다. 목록의 today는
기한 판정일이며 알림 검사 완료를 뜻하지 않는다. 전체 작업의 완료·미완료는
작업 HTTP 응답과 예약 워크플로 실행 결과로 확인한다.

### API 계약

JSON은 기존 웹 계약과 같은 camelCase, 상태는 위 문자열, 날짜는 ISO 날짜,
시각은 UTC ISO 8601, 버전은 양의 uint다. 목록과 상세는 `Cache-Control: no-store`다.

| 메서드와 경로 | 입력과 응답 |
|---|---|
| GET `/api/response-tasks/options` | 고정 가상 담당자 목록과 허용된 상태·동작 반환 |
| GET `/api/response-tasks/sources` | `group?`, `offset=0`, `limit=20`(최대 50). Approved/Notified 검토를 최신 승인 시각, 검토 ID 순으로 반환. 검토 ID, 법령명, 그룹, 대표 시행일, 재현 여부와 전체 건수 포함 |
| GET `/api/response-tasks/context/{reviewId}` | 승인 상태, 초안 버전과 문장, contextVersion, 선택 가능한 근거, 대표 시행일, 재현 여부 반환. 생성과 같은 상태·근거 검증 적용 |
| GET `/api/response-tasks` | `reviewId?`, `group?`, `state?`, `due=all\|overdue\|soon\|undated`, `offset=0`, `limit=50`(최대 100). 서버 오늘, 필터 적용 전체 건수, 업무 배열, 현재 알림 반환 |
| GET `/api/response-tasks/{id}` | 현재 업무와 버전, 생성 시점 근거 스냅샷, 발생 순서 이벤트 배열, 현재 알림과 허용 동작 반환 |
| POST `/api/response-tasks` | `{ requestId, reviewId, draftVersion, contextVersion, title, description, assigneeId?, dueOn?, applicationOn?, applicationNote?, applicationEvidenceId?, evidenceIds }`. 신규 201 또는 동일 요청 재전송 200 `{ id, created }` |
| POST `/api/response-tasks/{id}/update` | `{ version, title, description, assigneeId?, dueOn?, applicationOn?, applicationNote?, applicationEvidenceId?, reason? }`. 성공 `{ id, version }` |
| POST `/api/response-tasks/{id}/transition` | `{ version, state, reason?, completionNote?, completionUrl? }`. 성공 `{ id, version }` |
| POST `/api/response-tasks/notices/{id}/read` | 본문 없음. 유효한 업무 알림만 읽음 표시. 이미 읽었으면 200. 읽음 변경은 업무 버전을 바꾸지 않음 |

목록 정렬은 진행 중인 업무 먼저, 기한이 있는 업무는 기한 오름차순,
기한 없는 업무는 뒤로 보내고 동률은 생성 시각과 ID로 결정한다.
완료·취소 업무는 그 뒤에 둔다. 페이지 단위 일관성만 제공하며 동시 변경 사이에
서로 다른 페이지의 스냅샷을 고정한다고 보장하지 않는다.
현재 알림은 해당 필터와 페이지의 업무에 한정하고 전체 알림 수로 표시하지 않는다.

일반 오류는 `{ code, message, field? }`다. 잘못된 enum, 날짜, ID와 입력 길이는
400, 권한은 403, 없는 검토·업무·알림은 404, 상태·버전 충돌은 409,
잠금 대기는 503이다. 알려진 상세 코드는 `INVALID_INPUT`, `UNKNOWN_ASSIGNEE`,
`EVIDENCE_REQUIRED`, `EVIDENCE_INVALID`, `EVIDENCE_TOO_LARGE`,
`REVIEW_NOT_APPROVED`, `NO_DRAFT`, `ANALYSIS_IN_PROGRESS`, `SOURCE_CHANGED`,
`CREATE_REQUEST_CONFLICT`, `TASK_CHANGED`, `INVALID_TRANSITION`,
`TASK_CLOSED`, `NO_CHANGE`, `TASK_BUSY`다.

### 화면

머리 메뉴와 명령 팔레트에 ‘대응 업무’를 추가한다. 목록은 전체, 기한 초과,
7일 이내와 기한 미지정을 구분하고 그룹·상태를 필터링한다. 첫 화면이 비어 있으면
최종 승인된 검토에서 업무를 만드는 방법을 안내하고 승인 대기함으로 연결한다.
현재 재현 fixture에는 승인된 검토가 없으므로 초기부터 가짜 승인 업무를 심지 않는다.

검토 상세의 Approved/Notified 상태에 ‘대응 업무 만들기’ 링크를 둔다.
이 링크는 `/response-tasks?reviewId=...&create=1`로 연결한다.
목록에서 생성할 때는 승인 검토 선택기를 사용한다. 생성 폼에는 승인 초안과 근거,
업무 제목·설명, 가상 담당자, 내부 기한과 적용 시점 확인을 구분해 배치한다.
기한을 시행일에서 자동 입력하거나 날짜 간 대소를 법적 오류로 표시하지 않는다.

상세에서는 법령 대표 시행일, 사람이 확인한 적용일과 내부 기한을 각각 표시한다.
완료·취소·재개에는 확인 절차와 필요한 사유 입력을 제공한다. 이력에는 날짜와
담당자 및 상태의 이전·이후 값, 조작 역할을 보여 준다. 본문은 React 텍스트로
출력하고 사용자 HTML을 실행하지 않는다.

화면의 요청은 마운트한 역할에 고정한다. 역할 또는 검토가 바뀌면 폼을 재생성하고
이전 조회는 취소하거나 무시한다. 생성 중복 클릭을 막고 통신 결과가 불명확하면
같은 requestId와 같은 입력으로만 재시도한다. 내용을 바꿔 새 요청을 보내기 전에
기존 제출 결과를 먼저 확인한다. 409는 새 상태를 불러오고 저장되지 않은 입력을
보존해 다시 확인하게 한다. 404는 초기화 안내와 목록 이동을 제공한다.

375px에서는 목록과 상세를 한 열로 배치한다. 필드 라벨, 오류 설명과 포커스 이동을
제공하며 키보드로 생성과 상태 변경을 수행할 수 있어야 한다. 관리자에게는 읽기
화면만 제공하고 담당자 이름을 현재 접속자 이름처럼 표시하지 않는다.

### 데모 초기화와 운영 경계

`DemoSeeder.ResetAsync`가 기존 잠금을 획득한 뒤 모든 대응 업무를 먼저 지운다.
이력과 알림은 cascade로 함께 지워진다. 실제 수집 법령에 연결된 업무도 공개 데모
업무이므로 초기화 대상이다. 실제 법령·승인 기록과 개인 Gmail 체험은 변경하지
않는다. 뒤이어 기존 재현 실행 초기화를 진행한다. 이 순서로 근거 스냅샷과 FK가
기존 초안·근거 삭제를 막지 않게 한다.

`SeedIfEmptyAsync`는 빈 대응 업무를 임의로 만들지 않는다. 첫 사용자는 기존
검토를 승인한 뒤 직접 업무를 만든다. 초기화 일정이 하루에 두 번 실행될 수 있는
현재 운영에서는 업무가 장기 보관되지 않는다는 사실을 화면에 알린다.

마이그레이션은 새 테이블과 인덱스만 추가하며 기존 데이터와 상태를 바꾸지 않는다.
현재 시작 시 마이그레이션 적용 방식을 재사용한다. 기능 되돌림은 이전 앱으로
복귀해 새 테이블을 사용하지 않는 방식이며, 데이터를 지우는 다운 마이그레이션을
자동 실행하지 않는다. 배포와 원격 데이터 조작은 별도 승인 없이 실행하지 않는다.

### 기술 검증 방향

RT-01~12의 API·저장 통합 검증은 기존 Testcontainers PostgreSQL fixture를 쓴다.
역할, 승인 상태와 분석 진행 여부, 다른 실행의 근거, 생성 UUID의 재전송,
동시 변경, 초기화와 저장의 경합, 업무와 이력의 롤백을 확인한다.
고정 `TimeProvider`로 한국 시간 자정 전후, 기한 당일과 다음 날, 기한 변경,
완료·취소·재개, 예약 실행 반복과 시간 상한을 검증한다.

웹에서는 생성 요청 ID의 유지, 충돌 응답, 역할 전환과 오래된 응답 방지,
상태·기한 필터를 검증한다. 실제 API를 연결한 브라우저에서 검토 승인부터 생성,
완료와 재개까지 수행하고 375px 및 키보드 흐름을 확인한다.
구체적인 변경 파일 목록과 실행 명령은 상세 구현 계획 단계에서 작성한다.

## 대안 검토

사용자는 위 기술 설계를 확인한 뒤 대안 검토와 구현 계획 작성을 승인했다.
아래는 승인된 기술 설계와 다른 방법의 차이를 기록한 것이다. 다른 방안을
사용자가 별도로 평가하거나 거절했다고 주장하지 않는다.

### 저장과 이력

| 방안 | 처리 방식 | 얻는 것과 비용 | 이번 선택 |
|---|---|---|---|
| 기존 PostgreSQL에 업무·이력·알림 저장 | EF 마이그레이션과 FK, 트랜잭션으로 검토와 연결 | 업무와 이력을 함께 저장하고 기존 초기화와 동기화 가능. 쓰기 잠금 경합을 검증해야 함 | 승인된 기술 설계의 선택 |
| 브라우저 저장소에만 저장 | 검토 ID와 업무를 localStorage 등에 보관 | 서버 변경은 작지만 브라우저 간 상태 공유, 서버 알림과 동시 수정 검증을 충족하지 못함 | RT-08~10을 충족하지 못해 채택하지 않음 |
| 별도 외부 업무 관리 서비스와 연동 | 검토 링크를 외부 티켓으로 전달 | 기존 업무 도구를 활용할 수 있으나 새로운 계정·권한·외부 API와 장애 경계가 필요 | 현재 데모 범위를 넘으므로 채택하지 않음 |

### 기한 알림 실행

| 방안 | 처리 방식 | 얻는 것과 비용 | 이번 선택 |
|---|---|---|---|
| 변경 직후 정리와 예약 API 병행 | 저장 때 해당 업무 알림을 정리하고 정기 작업이 날짜 변화를 반영 | 완료와 기한 변경을 즉시 반영하며 무료 서버가 잠들어도 예약 호출로 재확인 가능. 지연 실행 가능성을 화면과 조회 조건에 반영해야 함 | 승인된 기술 설계의 선택 |
| 브라우저를 열 때만 생성 | 조회에 알림 쓰기를 포함 | 간단하지만 접속하지 않으면 날짜 변화가 반영되지 않고 조회가 쓰기 작업이 됨 | RT-10의 예약 검증과 조회·쓰기 분리를 충족하지 못해 채택하지 않음 |
| API 상주 타이머 | 프로세스 안의 주기 작업이 날짜를 검사 | 외부 스케줄은 줄지만 무료 인스턴스 중지 중에는 실행되지 않음 | 현재 배포 환경의 실행 보장을 제공하지 못해 채택하지 않음 |

### 업무 작성과 적용일

승인된 분석과 근거를 사람이 보고 업무를 확정한다. 모델이 업무를 새로 생성하거나
법령 대표 시행일을 모든 업무의 적용일·기한으로 자동 복사하는 방식은 추가하지
않는다. 첫 방식은 새 AI 호출 없이 기존 근거를 재사용하고, 후자는 조문별 적용
시점과 내부 준비 기한을 섞어 표시할 수 있다. 승인된 개요와 RT-02, RT-04~05를
유지하는 선택이다. 사용자가 요구하지 않은 별도 모델과 캘린더 의존성은 없다.

## 확인한 기존 구조

- [법령과 검토 엔터티](../../../backend/src/LexWatch.Api/Data/Entities/Entities.cs):
  법령 시행일, 초안 버전과 승인 이력이 있다. 대응 업무 모델은 없다.
- [승인 API](../../../backend/src/LexWatch.Api/Reviews/ReviewEndpoints.cs):
  파트너 승인 대기와 최종 승인 상태가 구분된다.
- [알림 단계](../../../backend/src/LexWatch.Api/Workflow/Steps/NotifyStep.cs):
  최종 승인 뒤 알림이 완료되면 검토 상태는 `Notified`가 된다.
- [기존 업무지원 설계](../client-intake/design.md):
  가상 자료와 데모 역할의 한계, 중복 요청과 변경 충돌 처리 사례를 참고한다.

## 상세 구현 계획

이 절은 구현 승인 후 따라갈 작업 순서다. 아래 파일은 계획 대상이며 아직
생성하거나 수정한 구현 파일을 뜻하지 않는다. 코드 예시는 포함하지 않는다.
독립 검토가 실제로 완료되기 전에는 구현 준비 검토 통과로 표시하지 않는다.

### 1. 계약과 순수 규칙

다음 파일을 새로 만든다. 대응 업무의 모델과 계약은 `ResponseTasks` 폴더에 모으고
기존 법령·분석 엔터티 파일을 크게 늘리지 않는다.

| 파일 | 구현할 내용과 이유 |
|---|---|
| `backend/src/LexWatch.Api/ResponseTasks/ResponseTaskModels.cs` (생성) | 업무·이력·알림 엔터티, 상태 enum, 고정 가상 담당자와 요청·응답 record를 정의한다. 업무는 다른 검토나 접수 상태를 재사용하지 않는다. 이벤트에는 업무별 증가 `Sequence`를 두어 시각이 같아도 변경 순서를 정한다. 업무에는 이벤트 순번을 저장한다. |
| `backend/src/LexWatch.Api/ResponseTasks/ResponseTaskPolicy.cs` (생성) | 입력 정규화, ISO 날짜 파싱과 적용일·완료 근거 조건, 허용 상태 전이, KST 오늘과 기한 분류, 현재 알림 유효성, 생성 요청 해시를 처리한다. 날짜·상태 규칙을 UI와 DB 코드 안에 흩어 두지 않는다. |
| `backend/tests/LexWatch.Tests/ResponseTaskPolicyTests.cs` (생성) | 기한 8일/7일/당일/전날, KST 자정 양쪽, 적용일과 메모·근거 조합, 완료·취소·재개 조건 및 링크·enum 검증을 테스트한다. |

생성 해시는 서버가 정규화한 요청을 고정 필드 순서로 직렬화한 SHA-256이다.
근거 ID는 정규화 후 고유화하고 ordinal 순서로 정렬한다. 문자열은 trim과
개행 정규화를 적용하지만 의미가 바뀌는 중간 공백 삭제는 하지 않는다.
생성 요청 UUID는 비어 있는 GUID를 거절한다. 날짜 입력에 시각과 오프셋,
숫자형 enum을 허용하지 않는다. 적용일 근거는 선택된 근거 스냅샷에 있어야 한다.

### 2. 저장과 마이그레이션

| 파일 | 구현할 내용과 이유 |
|---|---|
| `backend/src/LexWatch.Api/ResponseTasks/ResponseTaskStorage.cs` (생성) | `ConfigureResponseTasks` 확장으로 세 테이블, 길이·JSONB·enum 변환, `xmin`, FK와 인덱스를 등록한다. 잠금 키 `7461001`과 잠금 제한을 이 기능의 저장 처리에서 재사용한다. |
| `backend/src/LexWatch.Api/Data/LexWatchDb.cs` (수정) | 대응 업무 DbSet과 모델 설정 호출을 추가한다. 기존 분석·접수 모델 설정을 바꾸지 않는다. |
| `backend/src/LexWatch.Api/Data/Migrations/20261214064441_AddResponseTasks.cs` (생성) | EF 도구로 세 테이블과 FK·인덱스의 Up/Down을 생성한다. 기존 테이블 데이터 변경이 없는지 생성 SQL을 검토한다. |
| `backend/src/LexWatch.Api/Data/Migrations/20261214064441_AddResponseTasks.Designer.cs` (생성) | 위 마이그레이션과 같은 도구 실행에서 생성되는 모델 메타데이터다. |
| `backend/src/LexWatch.Api/Data/Migrations/LexWatchDbModelSnapshot.cs` (수정) | 새 모델과 마이그레이션의 일치 여부를 검증할 수 있도록 EF가 갱신한다. |
| `backend/tests/LexWatch.Tests/PostgresFixture.cs` (수정) | 테스트 초기화 대상에 세 테이블을 명시한다. 테스트끼리 업무·알림이 남지 않도록 한다. |
| `backend/tests/LexWatch.Tests/ResponseTaskStorageTests.cs` (생성) | 마이그레이션 적용, 생성 UUID·이벤트 순번·알림 주기 유일 제약, cascade 삭제와 `xmin` 충돌을 실제 PostgreSQL에서 검증한다. |

`20261214064441`는 EF가 생성할 마이그레이션 ID 접두사다. 실제 파일 이름은 생성
직후 이 문서와 tasks에 기록하며 수동으로 기존 마이그레이션 ID를 바꾸지 않는다.
`(TaskId, Sequence)` 유일 인덱스와 목록용 `(State, DueOn, CreatedAt, Id)` 및
`GroupReviewId` 인덱스를 둔다. 생성·변경 트랜잭션이 이벤트 순번을 증가시킨다.
새 알림 테이블의 상태 변경은 업무의 버전을 증가시키지 않는다.

기존 SDK 경로의 기본 `dotnet`은 9.0만 가리키므로 명령은 아래 사용자 설치 경로를
사용한다. 이 경로에서 SDK 10.0.404와 EF 도구 10.0.0을 확인했다.
EF 도구를 새로 설치하거나 SDK 설정을 낮추지 않는다.

```bash
# 저장소 루트에서, 구현 후 실행. 연결 문자열은 격리된 로컬 검증 DB만 사용한다.
DOTNET_ROOT=/Users/hyuno/.dotnet PATH=/Users/hyuno/.dotnet:$PATH /Users/hyuno/.dotnet/tools/dotnet-ef migrations add AddResponseTasks --project backend/src/LexWatch.Api --startup-project backend/src/LexWatch.Api
DOTNET_ROOT=/Users/hyuno/.dotnet PATH=/Users/hyuno/.dotnet:$PATH /Users/hyuno/.dotnet/tools/dotnet-ef migrations has-pending-model-changes --project backend/src/LexWatch.Api --startup-project backend/src/LexWatch.Api
DOTNET_ROOT=/Users/hyuno/.dotnet PATH=/Users/hyuno/.dotnet:$PATH /Users/hyuno/.dotnet/tools/dotnet-ef migrations script --idempotent --project backend/src/LexWatch.Api --startup-project backend/src/LexWatch.Api --output /private/tmp/lexwatch-response-tasks-migration.sql
```

### 3. 업무 서비스와 API

| 파일 | 구현할 내용과 이유 |
|---|---|
| `backend/src/LexWatch.Api/ResponseTasks/ResponseTaskService.cs` (생성) | 승인 검토 조회, 작성 자료, 업무 생성·수정·상태 전이, 목록·상세와 알림 읽음을 담당한다. 근거 조회와 스냅샷 크기 검사, 트랜잭션·잠금·생성 멱등성·버전 검사를 이 경계에서 적용한다. |
| `backend/src/LexWatch.Api/ResponseTasks/ResponseTaskEndpoints.cs` (생성) | 기술 설계의 `/api/response-tasks` 경로를 매핑한다. 역할 필터, DTO 검증, 상태 코드와 no-store를 적용하고 내부 DB 오류를 응답에 내보내지 않는다. |
| `backend/src/LexWatch.Api/Program.cs` (수정) | scoped 서비스와 새 엔드포인트를 등록한다. 기존 CORS의 GET/POST와 Content-Type·역할 헤더를 그대로 사용하며 새로운 브라우저 인증 경로를 만들지 않는다. |
| `backend/tests/LexWatch.Tests/ResponseTaskTests.cs` (생성) | API 역할, 승인 상태, 없는 ID, 초안 버전 변경, 타 검토의 근거, 중복 생성과 동시 수정, 상태 전이, 필터·페이지·정렬, 이력과 초기화의 경합을 검증한다. |

생성과 수정의 처리 순서는 역할 확인, 입력 정규화, 트랜잭션 시작, 잠금,
현재 자료 조회, 생성 멱등성 또는 버전 검사, 정책 검사, 업무·이벤트·알림 저장,
커밋이다. 생성 멱등성 검사는 역할이 허용됐고 UUID와 필수 형식이 올바른 요청에
대해서만 실행한다. 동일 UUID의 재전송 응답은 기존 ID와 created=false이며,
다른 역할 또는 내용에는 기존 업무 정보를 반환하지 않는다.

작성 자료와 생성은 법령·신구조문의 실제 본문만 선택지로 제공한다. 동일한
선택지 판정을 공유하고 근거 스냅샷은 생성 시 서버가 다시 조회한다. 초안 버전
외에 최신 근거 ID·본문 해시를 포함한 `contextVersion`도 작성 자료에서 발급한다.
생성 요청은 이를 함께 보내며 바뀌면 `SOURCE_CHANGED`로 거절한다.
이 토큰은 신원을 증명하는 서명이 아니라 작성 자료 변경 감지용 해시다.
생성 해시에도 contextVersion을 포함해 다른 작성 자료로 재전송하지 못하게 한다.

목록·상세 응답의 필드를 명시적으로 구성해 생성 요청 해시나 서버 내부 예외를
노출하지 않는다. 잘못된 enum과 음수 offset, 범위를 벗어난 limit는 400이다.
검토가 없는 경우는 404, 존재하지만 승인 전이면 409다.
잠금 시간 초과와 `DbUpdateConcurrencyException`은 각각 TASK_BUSY와
TASK_CHANGED로 변환하고 실패한 DbContext를 후속 저장에 재사용하지 않는다.

조회에는 현재 검토 상태를 다시 승인한 것처럼 표현하지 않고 생성 당시
초안 버전·근거와 현재 법령 대표 시행일을 구분한다. 이벤트 정렬은 Sequence다.
기한 알림 읽음은 현재 유효성 확인과 함께 같은 잠금 아래 처리하되 이미 읽은
유효 알림에는 200으로 답한다. 무효화되거나 초기화된 알림에는 404다.

### 4. 기한 알림과 초기화

| 파일 | 구현할 내용과 이유 |
|---|---|
| `backend/src/LexWatch.Api/ResponseTasks/ResponseTaskReminders.cs` (생성) | 해당 업무의 알림 정리와 전체 업무 배치 스캔을 구현한다. 변경 후 정리는 업무 저장 트랜잭션 안에서 실행하며 예약 작업은 별도 배치 트랜잭션을 쓴다. |
| `backend/src/LexWatch.Api/Jobs/JobEndpoints.cs` (수정) | 기존 TokenOk 검사로 `/jobs/response-task-reminders`를 추가한다. 일반 역할 헤더로 예약 API가 실행되지 않게 한다. |
| `backend/src/LexWatch.Api/Demo/DemoSeeder.cs` (수정) | ResetAsync의 잠금 직후 대응 업무 전체를 삭제하고 기존 재현 초기화를 이어 간다. SeedIfEmptyAsync는 기존 업무를 지우거나 가짜 승인 업무를 만들지 않는다. |
| `.github/workflows/response-task-reminders.yml` (생성) | KST 07:23·09:23 예약과 수동 실행, 단일 concurrency group, API 깨우기와 토큰 요청을 추가한다. secrets는 기존 API_BASE_URL과 JOB_TOKEN만 쓰고 외부 알림을 발송하지 않는다. |
| `backend/tests/LexWatch.Tests/ResponseTaskReminderTests.cs` (생성) | 동일 주기 중복, 기한 변경·재개 새 주기, 읽음과 완료 분리, 종료 업무 제외, 페이지에 속하지 않은 알림 제외와 날짜 변화 후 과거 알림 숨김을 검증한다. |
| `backend/tests/LexWatch.Tests/ResponseTaskJobTests.cs` (생성) | 토큰 누락·오류, 일반 역할 위장, 반복 실행, 1000개 배치와 30초 상한, 중간 취소의 처리 건수 및 오류 계약을 검증한다. |

신규 저장 이후 알림 정리는 아직 커밋되지 않은 현재 업무 값으로 수행한다.
예약 작업은 업무 UUID 오름차순의 keyset 배치를 사용하고, 실행 시작 때 최대
업무 ID를 고정해 그 이후 생성된 업무는 다음 실행에 맡긴다. UUID가 더 작게
생성돼 이미 지난 커서 앞에 놓인 업무도 다음 실행에서 확인되며 생성 직후 정리가
첫 알림을 처리한다. 각각의 배치는 현재 업무를 잠금 뒤 다시 읽는다.

30초 상한에는 배치 처리와 커밋을 포함한다. 취소되거나 상한에 도달한 배치는
롤백하고 앞에서 커밋된 배치의 건수만 반환한다. 호출자가 연결을 끊으면 그
요청에 응답을 보장할 수 없으므로, 다음 실행에서 처음부터 다시 확인한다.
이미 커밋된 알림은 주기별 유일 제약으로 중복 생성되지 않는다.
완료·취소 업무도 무효화할 알림이 있으면 스캔에 포함한다.

Docker 데몬 20.10.17이 확인됐다. 테스트 실행 때 환경변수
DOCKER_API_VERSION=1.41을 사용하고 저장소나 CI에 이 버전을 고정하지 않는다.
실제 반복·경합 테스트는 Mock DB 대신 기존 PostgresFixture를 사용한다.

### 5. 웹 계약과 화면

| 파일 | 구현할 내용과 이유 |
|---|---|
| `web/src/lib/responseTasks.ts` (생성) | .NET 응답과 요청 타입, 역할 고정 fetch, 필터 URL 처리, 에러의 사용자 메시지와 생성 요청 보관 함수를 구현한다. 날짜 분류는 서버 결과를 사용한다. |
| `web/src/lib/responseTasks.test.ts` (생성) | 요청 헤더의 역할 고정, 생성 UUID·본문의 재시도 유지, 409/404/503 처리, 내부 예외 메시지 비노출과 필터 URL 인코딩을 검증한다. |
| `web/src/components/response-tasks/ResponseTaskWorkspace.tsx` (생성) | 필터·페이지·현재 알림과 목록·선택 상세를 연결한다. role과 query를 key에 포함하고 최신 요청만 반영한다. |
| `web/src/components/response-tasks/ResponseTaskForm.tsx` (생성) | 승인 검토 선택과 작성 자료 조회, 근거 선택, 세 종류 날짜 구분, 가상 담당자와 생성·수정 폼을 제공한다. 생성 중 입력을 고정하고 결과 불명확 시 재시도만 허용한다. |
| `web/src/components/response-tasks/ResponseTaskDetail.tsx` (생성) | 업무 정보, 고정 근거, 순서 있는 이력, 완료·취소·재개 확인과 완료 근거 입력을 제공한다. 링크는 검증된 HTTPS만 렌더링한다. |
| `web/src/app/response-tasks/page.tsx` (생성) | Suspense 안의 클라이언트 화면에서 useSearchParams와 useRole을 읽고 WakeGate로 API 연결 상태를 처리한다. reviewId와 create 질의로 검토 상세에서의 진입을 지원한다. |
| `web/src/components/ds/AppHeader.tsx` (수정) | 모든 데모 역할의 주 메뉴에 대응 업무 링크를 추가한다. 기존 메뉴 overflow와 관리자 메뉴를 유지한다. |
| `web/src/components/CommandPalette.tsx` (수정) | 이동 묶음에 대응 업무를 추가한다. 새 단축키 체계를 만들지 않는다. |
| `web/src/app/reviews/[id]/ReviewClient.tsx` (수정) | Approved/Notified 상세에 업무 목록 링크와 변호사·파트너의 생성 링크를 추가한다. 관리자에는 생성 링크를 보이지 않는다. |

web/AGENTS.md에 따라 설치된 Next.js의 useSearchParams 안내를 확인했다.
프로덕션 빌드에서도 동작하도록 query를 읽는 클라이언트 경계에 Suspense를 둔다.
기존 Button, ConfirmDialog, Callout과 디자인 토큰을 재사용하고 CSS 프레임워크나
폼 라이브러리를 추가하지 않는다. node 환경의 Vitest에 DOM 패키지를 추가하지
않고 상호작용과 응답 경합은 실제 브라우저 검증으로 확인한다.

통신 결과가 불명확한 생성은 UUID와 제출 본문을 동일 탭의 sessionStorage에
서버 확인 전까지 보관한다. 보관 항목에는 요청 UUID, 역할, reviewId,
contextVersion과 제출 본문만 포함하고 날짜·역할·검토가 바뀌어도 묵시적으로
새 UUID로 재제출하지 않는다. 앱 화면에 가상 업무만 입력하도록 알리고
Gmail 토큰이나 메일·상담 자료를 저장하지 않는다.

보관된 요청은 역할과 검토가 일치할 때만 복구 안내를 제공한다. 결과 불명확 상태의
내용 수정과 새 제출은 막고, 같은 본문 재시도로 결과를 먼저 확인한다. 성공 뒤
저장 항목을 삭제한다. 서버가 확실히 거절한 400/403/409/404 응답을 받은 경우는
해당 실패를 표시하고 기존 제출을 종료한 뒤에만 새 제출 UUID를 만들 수 있다.
초기화 후 삭제된 검토의 재시도는 404로 종료된다. sessionStorage를 사용할 수
없으면 메모리에서 같은 계약을 유지하며 새로고침 시 복구되지 않음을 안내한다.

### 6. 문서와 실제 검증 기록

| 파일 | 구현할 내용과 이유 |
|---|---|
| `docs/features/response-tasks/spec.md` (수정) | 구현 준비 검토에서 확정한 요청·응답과 요구사항 변경을 반영한다. |
| `docs/features/response-tasks/design_draft.md` (수정) | 이번 대안과 구현 계획, 검토로 인한 정정 사항을 기록한다. |
| `docs/features/response-tasks/design.md` (수정) | 사용자 확인 뒤 확정 설계를 보관한다. 명세와 작업 문서에서 이 파일로 연결한다. |
| `docs/features/response-tasks/tasks.md` (수정) | 승인, 실제 검토 단계, 구현 진척, 실제 명령과 통과·실패 결과 및 다음 작업을 기록한다. |
| `docs/features/response-tasks/reviews/zoom_out_report.md` (수정) | 실제 독립 초기 범위 검토가 실행되면 결과를 기록한다. |
| `docs/features/response-tasks/reviews/comprehension_report.md` (수정) | 실제 독립 이해 검토의 원문 설명과 지적을 기록한다. |
| `docs/features/response-tasks/reviews/critic_report.md` (수정) | 실제 독립 설계 검토와 지적을 기록한다. |
| `docs/features/response-tasks/reviews/intermediate_zoom_out_report.md` (생성) | 실제 독립 중간 범위 검토 결과를 기록한다. |
| `docs/features/response-tasks/reviews/implementation_readiness_report.md` (생성) | 실제 독립 구현 준비 검토 결과를 기록한다. |
| `docs/features/response-tasks/reviews/consolidated_review_report.md` (생성) | 전체 검토 실행 시 원 지적과 대응 항목의 연결을 기록한다. 미실행 단계는 미실행으로 남긴다. |
| `docs/features/response-tasks/reviews/final-review.md` (생성) | 구현 뒤 실제 독립 코드 검토와 조치 결과를 기록한다. |
| `docs/features/response-tasks/reviews/validation.md` (생성) | API·DB·웹·브라우저 확인의 실행 명령, 결과와 제한을 기록한다. |
| `README.md` | 검증을 마친 뒤 현재 제공 기능과 사용 흐름에 대응 업무를 추가한다. 구현 전 제공한다고 표시하지 않는다. |
| `backend/README.md` (수정) | 대응 업무 API·격리된 검증 방법과 실제 코드 기준 초기화 범위를 설명한다. |
| `docs/deploy.md` (수정) | 새 마이그레이션과 알림 예약의 검증·운영 확인 방법을 추가한다. 원격에 실제 적용했다고 표시하지 않는다. |

계획에 없는 기존 미추적 `docs/blog/`는 건드리지 않는다. AI 모델, Python 의존성과
OpenAPI·생성 C# AI 클라이언트, Gmail 권한·토큰, 기존 수집·초기화 예약 일정은
수정 대상이 아니다. 새 마이그레이션은 로컬 격리 DB에서만 적용해 검증한다.

### 7. 요구사항별 검증 연결

| 요구사항 | 실행할 검증 |
|---|---|
| RT-01~02 | ResponseTaskTests에서 모든 검토 상태, notify만 남은 승인 상태, 진행 중 분석·검사, 승인 초안 부재와 작성 자료 변경을 검사한다. 브라우저에서 승인 후 생성 진입을 확인한다. |
| RT-03 | PolicyTests와 API에서 세 가상 담당자·미배정·알 수 없는 ID를 검사하고, 이력의 조작 역할과 담당자 표시가 분리되는지 확인한다. |
| RT-04~05 | 날짜·메모·근거 조합, 대표 시행일과 별도 적용일·업무 기한, 다른 검토의 근거와 본문 없는 목록 근거, 재현 표시를 검사한다. |
| RT-06 | 각 상태의 허용·금지 전이와 사유·완료 근거 누락, 재개 뒤 현재 완료 필드 비움과 이전 이력 보존을 검사한다. |
| RT-07 | 고정 시간에서 기한 8일·7일·당일·초과·미지정·완료·취소를 검사하고 목록의 건수·정렬·페이지를 확인한다. |
| RT-08~09 | UUID 재전송·역할 변경·본문 변경, UUID를 유지한 동시 생성, 같은 버전으로 두 동시 변경, 이력 저장 실패의 전체 롤백과 동일 시각 이벤트 순서를 검사한다. |
| RT-10 | 알림 반복, 읽음 뒤 재실행, 기한 변경, 완료·취소·재개, 날짜가 지난 임박 알림 숨김, 1000개 이상 배치와 부분 실패 재실행을 검사한다. |
| RT-11 | 관리자 쓰기와 알 수 없는 역할 차단, 역할 전환 직후 과거 요청 응답 무시, 실제 접수·Gmail 필드 미포함을 확인한다. |
| RT-12 | 초기화와 저장·알림의 경합, 실제 수집 법령·승인 보존과 업무 cascade 삭제를 검사하고 375px·키보드로 생성·상태 변경·검토 복귀를 수행한다. |

테스트는 해당 기능을 검사한 뒤 backend 전체 비평가 테스트와 웹의 타입·린트·테스트·
프로덕션 빌드를 한 차례 수행한다. 실패가 없다면 같은 검사를 불필요하게 반복하지
않는다. 실제 브라우저는 격리 로컬 DB와 키 없는 기존 재현 자료로 확인한다.
원격 법령 수집이나 유료 모델 호출은 필요하지 않다.

```bash
# 저장소 루트: 새 테스트를 먼저 실행
DOTNET_ROOT=/Users/hyuno/.dotnet DOCKER_API_VERSION=1.41 /Users/hyuno/.dotnet/dotnet test backend/LexWatch.sln --nologo --filter 'FullyQualifiedName~ResponseTask'
# 기능 검사 통과 뒤 기존 backend 회귀
DOTNET_ROOT=/Users/hyuno/.dotnet DOCKER_API_VERSION=1.41 /Users/hyuno/.dotnet/dotnet test backend/LexWatch.sln --nologo --filter 'Category!=eval'
# 알림 워크플로 정적 검증
actionlint .github/workflows/response-task-reminders.yml
```

```bash
# web 디렉터리: 관련 테스트와 정적 검사, 마지막으로 전체 테스트·빌드
pnpm exec vitest run src/lib/responseTasks.test.ts
pnpm exec next typegen
pnpm exec tsc --noEmit
pnpm lint
pnpm test
pnpm build
```

브라우저 확인 순서는 ‘검토 승인 → 대응 업무 생성 → 상세의 날짜와 근거 확인 →
기한 초과 업무 조회 → 완료 → 사유와 함께 재개 → 역할 전환 → 초기화 후 화면’이다.
초기화는 새 로컬 DB에서만 수행하고 공개 운영 DB에는 호출하지 않는다.
저장 요청을 지연시켜 중복 클릭과 역할 변경, 오래된 응답을 재현하고 네트워크
응답과 실제 저장 건수를 함께 확인한다. 각 결과는 validation.md에 실행 사실대로
기록하며 계획된 테스트를 통과 결과로 대신하지 않는다.

### 8. 현재 환경 확인과 남은 승인

문서 작성 중 SDK 10.0.404, EF 도구 10.0.0, Docker 20.10.17과 actionlint
실행 파일을 확인했다. 기본 PATH의 .NET 9.0을 사용한 첫 EF 확인은 실패했고,
사용자 설치 경로의 .NET 10 및 EF 도구로 확인했다. 기능 테스트, DB 마이그레이션과 브라우저 기능 검증은 아직 실행하지 않았다.
독립 검토 Stage 5~9를 실제로 완료했고 지적 세 건을 반영했다.

사용자가 대안과 상세 구현 계획을 확인해 설계를 확정했고, 무중단 독립 검토 후
구현·테스트까지 승인했다. 독립 검토 대상은 design.md와 spec.md이며, 코드 기준 자료는 이 문서의 기존 구조와
관련 직접 호출 파일로 제한한다. 검토 결과를 실제로 받은 뒤 지적을 반영하고
승인된 범위에서 구현한다. 계획 확인을 실제 검토 통과나 배포 승인으로 취급하지 않는다.

*계획 승인 완료. 실제 독립 검토의 결과는 reviews에 기록하며 생산 코드 구현은 다음 단계다.*

## 실제 구현과 검증

마이그레이션 ID는 `20261214064441_AddResponseTasks`다. 최종 코드 검토에서
충돌 시 전체 필드 비교, 현재 필터 재조회와 busy 해제, 생성 UUID에 따른
복구 항목 삭제를 보완했다. 충돌 버전은 사용자가 차이를 명시적으로 확인한 뒤에만
수용한다. 알림 배치는 업무별 개별 조회 대신 배치 근거를 한 번에 조회한다.
실제 테스트와 브라우저 결과는 [검증 기록](reviews/validation.md), 독립 코드 검토는
[최종 검토](reviews/final-review.md)에 기록한다.
