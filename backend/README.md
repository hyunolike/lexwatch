# LexWatch backend

## 테스트 실행

```bash
export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH
dotnet test backend/LexWatch.sln
```

테스트는 Testcontainers로 `pgvector/pgvector:pg16` 컨테이너를 띄우므로 Docker가 필요하다.

### 구형 Docker 데몬 (API 1.41, Docker 20.10 등)

`client version 1.44 is too new` 오류가 나면 실행 전에 환경변수로 API 버전을 낮춘다.
코드에는 고정하지 않는다 (Docker Engine 29 이상은 API 1.44 미만을 거부한다).

```bash
export DOCKER_API_VERSION=1.41
dotnet test backend/LexWatch.sln
```

## 데모 시드

- `POST /jobs/reset-demo` (`X-Job-Token`): 대응 업무 전체와 그 이력·알림, 가상 의뢰 접수, 재현 실행과 채팅 할당량을 정리하고 `fixtures/demo/replays/*.json`을 다시 넣는다. 실제 수집 실행의 법령·검토·승인 상태는 유지한다. 실제 수집 검토에 연결했더라도 대응 업무 자체는 공개 데모 자료이므로 삭제된다. AI 서비스 없이도 동작한다.
- `DEMO_SEED_ON_STARTUP=true`이면 재현 실행이 하나도 없을 때 기동 시 한 번 넣는다(배포 환경변수로 켠다).

## 대응 업무 API

`/api/response-tasks`는 알려진 `X-Demo-Role`이 필요하다. 목록·상세·작성 자료는
모든 데모 역할이 읽고, 생성·수정·상태 변경과 알림 읽음은 변호사와 파트너만 한다.
담당자는 가상 인물이며 사용자 인증이 아니다.

- GET `/options`, `/sources`, `/context/{reviewId}`: 가상 담당자와 최종 승인 검토,
  생성에 필요한 초안·근거·변경 감지 버전.
- GET `/api/response-tasks`, `/{id}`: 필터·페이지가 있는 목록과 이력·고정 근거 상세.
- POST `/api/response-tasks`: 생성 UUID와 작성 자료 버전으로 중복·오래된 제출 확인.
- POST `/{id}/update`, `/{id}/transition`: 업무 `version`을 확인한 뒤 이력과 함께 저장.
- POST `/notices/{id}/read`: 현재 유효한 알림 읽음. 업무 완료와 별도다.
- POST `/jobs/response-task-reminders`: `X-Job-Token`으로 기한 알림 정리. 30초 상한과
  1000개 배치, 주기별 유일 제약으로 부분 실행 후 재시도해도 중복되지 않는다.

기한 판정은 한국 시간이다. 내부 기한까지 0~7일은 임박, 다음 날부터 초과이며
완료·취소 업무는 제외한다. 기한 변경과 재개는 새 알림 주기다. 생성·변경·초기화는
같은 PostgreSQL advisory lock을 쓰며 이벤트에는 업무별 순번을 남긴다.

테스트는 기존 PostgresFixture를 사용한다. `LEXWATCH_TEST_DATABASE`를 지정한다면
loopback 호스트와 `lexwatch_*_test` 이름의 전용 DB만 허용한다. 공유·운영 DB를
지정하지 않는다. [계약과 검증](../../docs/features/response-tasks/design.md)
