# 작업 현황: 에이전트 고도화

- 브랜치: `feat/agent-reliability`
- 기준: `f871748`
- 명세: [spec.md](spec.md)
- 설계: [design.md](design.md)
- 조사: [research.md](research.md)

## 현재 단계

2026-12-08 운영 전환 요청에 따라 세션 풀러 호환성을 보완한 PR #48을 배포하고 LangGraph를 활성화했다. 실제 Cloudflare 분석의 운영 재시작 복구, .NET 자동 재시도와 초안 저장, legacy 복귀 및 재활성화를 확인했다. 현재 운영은 `langgraph`, 코드 기본값과 롤백 경로는 `legacy`다. [운영 전환 기록](reviews/2026-12-08-production-activation.md)

### 운영 전환 전의 구현 기록

2026-12-08에 사용자 승인 범위에서 EGM 5~9단계 독립 검토 10건을 수행했다. 당시 9단계 구현 준비도 FAIL과 그때 남은 여섯 기술 계약의 처리 기록을 보존했다. [준비도 보고서](reviews/implementation_readiness_report.md), [구현 전 대응](reviews/readiness_dispositions.md)

원문 확보와 인용 검사에서 시작해 Python LangGraph 체크포인트, .NET 고정 입력과 원문 저장, 검토 화면까지 연결했다. 전체 브랜치 독립 검토에서 발견한 12건을 수정했고, `124b9c7`의 최종 수정 재검토에서 모두 해결됐음을 확인했다. 운영 활성화는 별도 단계다. [최종 검토 결과](reviews/2026-12-08-code-final-rereview.md), [완료 감사 기록](reviews/2026-12-08-completion-audit.md)

이후 [PR #46](https://github.com/hyunolike/lexwatch/pull/46)을 `43d344f`로 main에 병합하고 운영 코드를 배포했다. 마이그레이션과 공개 응답을 확인했고 운영 모드는 `legacy`로 유지했다. LangGraph 운영 활성화와 신규 운영 분석의 재시도 검증은 완료로 표시하지 않는다. [배포 확인과 남은 사항](../../history/README.md#2026-12-08-운영-배포-확인)

## 작업 묶음

승인된 설계와 plan.md에 따른 구현 순서다.

| 단계 | 작업 | 요구사항 | 상태 |
|---|---|---|---|
| 0 | 코드·기존 명세·국내외 공식 자료 조사 | 전체 | 완료 |
| 1 | 명세와 세부 설계 초안, 독립 구현자 관점 확인 | 전체 | 초안 작성·독립 검토 1회 완료 |
| 2 | 세부 설계 승인과 EGM 검토 | 전체 | 승인과 독립 검토 완료. 9단계 FAIL 기록 보존 |
| 3 | 기존 구현 기준선, 오프라인 사례와 평가 방식 | AR-15 | 개발자 작성 계약 검사 기준선 20/40 |
| 4 | 판례·행정규칙 본문 조회, 출처 계약과 MST 전달 | AR-01~04, AR-14 | 녹화 응답과 합성 사례로 검증. 실제 OC 상세 조회는 미검증 |
| 5 | 분석·채팅 인용 오류 차단과 문장별 근거 대조 | AR-05~07 | 독립 검토와 수정 검토 통과. 원문 저장부터 크리틱과 검토 API까지 검증 |
| 6 | 고정 입력, LangGraph 노드와 PostgreSQL 재개 | AR-08~12 | .NET 고정 입력, Python 재개와 충돌 방지를 로컬 통합 테스트에서 확인 |
| 7 | 호출 기록, 비밀 배제, 만료·정리와 롤백 | AR-11~14, AR-16 | 통합 테스트와 운영 런북 작성. 운영 계정과 설정으로 활성화·롤백 검증 대기 |
| 8 | 실제 프로세스 재시작, 동시성, 회귀와 모델 비교 | AR-15~16 | 로컬 복구와 계약 검사 통과. 최종 독립 수정 검토 완료, 실제 모델 비교 미실행 |

## 첫 구현의 검증 기록

| 범위 | 명령 | 결과 |
|---|---|---|
| Python 전체 | `ai/`에서 격리된 `AGENT_TEST_DSN`으로 `uv run pytest -q` | 230개 통과, 생략 0개. 실제 PostgreSQL 사례 26개 포함 |
| 체크포인트 통합 | `ai/`에서 같은 DSN으로 `.venv/bin/pytest tests/test_agent_persistence.py -q --tb=short` | 26개 통과, 생략 0개 |
| .NET 전체 | 저장소 루트에서 `dotnet test backend/tests/LexWatch.Tests --no-restore --settings /private/tmp/lexwatch-agent-tests.runsettings` | 임시 PostgreSQL에서 367개 통과, 생략 0개 |
| AI 계약 대조 | `./scripts/gen-ai-client.sh` 후 `git diff --exit-code -- ai/openapi.json backend/src/LexWatch.Api/Ai/AiClient.g.cs` | 두 생성 파일 모두 차이 없음 |
| EF 모델 | `backend/`에서 `dotnet ef migrations has-pending-model-changes --project src/LexWatch.Api --no-build` | 스냅샷과 모델 일치. EF CLI 10.0.3과 런타임 10.0.4 버전 안내 표시 |
| 검토 화면 | `web/`에서 `pnpm exec vitest run src/lib/evidencePassages.test.tsx` | 240자 발췌 밖의 인용, 원문의 문자 표시, 기존 발췌와 원문 링크 검증 3개 통과 |
| 웹 전체 | `web/`에서 `pnpm exec next typegen`, `pnpm exec tsc --noEmit`, `pnpm lint`, `pnpm test`, `pnpm build` | 타입 생성·타입 검사·린트 통과, Vitest 367개와 CSS 13개 통과. 프로덕션 빌드에서 정적 페이지 12개 생성과 디자인 CSS 검사 통과 |
| API 컨테이너 | `docker build -f backend/Dockerfile -t lexwatch-agent-api:verify .` | 빌드 성공, 이미지 `8d50c730d717` |
| AI 컨테이너 | `docker --config /private/tmp/lexwatch-docker-public build -f ai/Dockerfile -t lexwatch-agent-ai:verify .` | 빌드 성공, 이미지 `b6c593889747`. 공개 이미지용 임시 설정을 사용했다. 네트워크를 끈 컨테이너에서 `/health`와 키 없는 `/analyze`가 200 응답 |
| 웹 컨테이너 | `docker --config /private/tmp/lexwatch-docker-public build -f web/Dockerfile -t lexwatch-agent-web:verify .` | 빌드 성공, 이미지 `f22c4eeb0d42` |

Python 통합 테스트는 프로세스를 강제로 종료한 뒤 새 프로세스에서 완료한 조회를 반복하지 않는지 확인했다. 세션 상실, 같은 분석 ID의 동시 호출, 저장소 장애, 그래프 버전 변경과 예산 보존도 검증했다. .NET 테스트는 워커가 저장한 추가 구절이 크리틱과 승인 재검사, 채팅과 검토 응답에 전달되는지 확인했다.

### 첫 채점기의 오프라인 계약 평가

`ai/`에서 아래 명령으로 `e209a8d`의 분석 코드를 실행했다.

```bash
AGENT_RUNTIME=legacy .venv/bin/python ../scripts/eval_agent.py --output ../eval/results/agent_contract_2026-12-08.json
```

동일한 40개 입력으로 기존 `f871748`은 20/40(개발 10/20, 보류 10/20), 새 구현은 40/40(개발 20/20, 보류 20/20)을 기록했다. 첫 채점기는 각 사례의 상태, 허용 인용과 **메모 문장**에 든 필수 구절을 검사했다. 개발자가 작성한 결정적 후보 공급자 호출 수는 각각 48회와 60회였다. 기존 크리틱 20건과 검색 36질의 평가는 별도로 보존했다. [기준선 결과](../../../eval/results/agent_baseline_2026-12-08.json), [변경 후 결과](../../../eval/results/agent_contract_2026-12-08.json)

검사 분류는 `scripted_contract`다. 공급자 실호출이나 변호사 평가는 수행하지 않았으며 실제 모델의 법률 정확도, 지연과 운영 호출 비용은 미측정이다.

### 최종 리뷰 수정 후 검증

녹화된 법령 004750의 제21조의4와 제29조에서 C#이 빠뜨린 배열 본문을 복구했다. 같은 MST로 다시 받은 Python 원문과 최초 C# 수집 원문의 전체 SHA-256을 두 조문 모두 대조했다. 지난 실행에서 불완전하게 수집한 본문은 그대로 남는다. 정확한 원문이 필요하면 새 실행에서 다시 수집한다.

합성 서비스 키가 실제 PostgreSQL의 체크포인트, 메타데이터, 쓰기 값과 완료 응답에 남지 않는지 확인했다. 같은 통합 테스트에서 일부 실패한 상세 조회의 ID와 공개 사유가 결과 재사용 때도 보존됐다. 기록된 신구조문 47개로 모델이 실제 받은 도구 문맥의 8,000자 제한과 원문을 읽지 못한 ID의 인용 거절을 점검했다. 채팅의 모델 입력과 리뷰 패널에서 긴 주 본문 외의 추가 구절까지 확인했다. 같은 판례를 인용한 두 초안 문장의 순서를 바꿔도, 모델에 전달한 800자 안에 합성 채팅 질문의 특별기한인 73일과 일반 신고 문구가 함께 들어갔다.

| 검증 | 결과 |
|---|---|
| Python 전체와 실제 PostgreSQL | 채팅 구절 선택 보완 후 270개 통과(9.75초). PostgreSQL 28개 포함 |
| .NET 전체 | 371개 통과, 생략 0개 |
| 웹 테스트와 빌드 | Vitest 368개와 CSS 13개 통과. 근거 패널 4개 포함. typegen, TypeScript, 린트, 프로덕션 빌드 통과. 정적 페이지 12개 생성 |
| 이미지와 스모크 | API(`c903842542ae`)와 웹(`45b983892ced`)은 앞선 전체 검증에서 빌드했다. 채팅 구절 선택 보완 후 AI 이미지(`a18c431d11e7`) 재빌드 성공. 최종 AI 이미지에서도 네트워크와 DB 없이 `/health`와 키 없는 `/analyze` 원문 발췌를 확인했다(1ms). |
| AI 계약 대조 | `./scripts/gen-ai-client.sh` 성공. OpenAPI와 생성 C# 파일을 Git 기준과 대조해 차이 0건 확인. `git diff --check` 통과. |
| 기존 검색 평가 | 36질의 캐시에서 추가로 필요한 임베딩 0건. 기존 검증에서 생성한 결과와 바이트 단위 일치 |

### 원문을 확인하는 오프라인 채점기 v2

이전 표의 v1 결과는 당시 측정치로 보존했다. v2는 고정 입력에서 원문으로 표시한 근거를 확인한다. 필수 문구가 메모 문장과 그 문장이 인용한 단일 원문 구절에 모두 있어야 한다. 근거 부족 보류에는 빈 메모를 요구한다. 오래된 기준선 코드를 별도 디렉터리에 추출해 같은 v2 채점기로 각각 실행했다.

| 실행 코드 | 개발 | 보류 데이터 | 통과 합계 | 스크립트 공급자 호출 |
|---|---:|---:|---:|---:|
| `f871748`의 보관 소스 | 10/20 | 10/20 | 20/40 | 48 |
| `557a760`에서 채팅 구절 선택을 보완한 작업 트리 | 20/20 | 20/20 | 40/40 | 60 |

보완 후 실행한 Python 앱 소스 트리의 SHA-256은 `d437225ffd498c0815b91028fe69d4f1862f772a34de08d20978c36b875a3f47`이다. 두 결과 파일에 사례별 로컬 실행 시간(ms), 입력 자료와 평가기 SHA-256, 실행한 Python 소스 트리의 SHA-256을 기록했다. 데이터는 개발자가 작성한 40개 사례이며, 호출 시간은 입력 검증과 고정 응답 공급자를 포함한 로컬 분석 시간이다. 모델의 실제 법률 판단과 지연은 미측정이다. [v2 기준선](../../../eval/results/agent_baseline_v2_2026-12-08.json), [v2 수정 후 결과](../../../eval/results/agent_contract_v2_2026-12-08.json)

아래 명령은 저장소 루트에서 시작해 과거와 현재를 같은 데이터로 다시 실행한다. 출력은 새 임시 디렉터리에 둔다.

```bash
evaluation_dir=$(mktemp -d)
git archive f8717487263051f258643508947d676411e52555 ai | tar -x -C "$evaluation_dir"
cd ai
AGENT_RUNTIME=legacy .venv/bin/python ../scripts/eval_agent.py \
  --runtime-root "$evaluation_dir/ai" --runtime-revision f8717487263051f258643508947d676411e52555 \
  --output "$evaluation_dir/baseline-v2.json"
AGENT_RUNTIME=legacy .venv/bin/python ../scripts/eval_agent.py --output "$evaluation_dir/current-v2.json"
```

### 로컬 검증 재현

.NET 통합 테스트는 기본으로 pgvector의 PostgreSQL 16 테스트 컨테이너를 만든다. 이미 준비한 로컬 테스트 DB를 쓰려면 아래 내용을 임시 `lexwatch-tests.runsettings`로 저장하고 `PORT`, `TEST_USER`, `TEST_PASSWORD`를 해당 인스턴스 값으로 바꾼다. 테스트가 업무 테이블을 초기화하므로 전용 테스트 DB를 사용한다.

```xml
<RunSettings>
  <RunConfiguration>
    <EnvironmentVariables>
      <LEXWATCH_TEST_DATABASE>Host=127.0.0.1;Port=PORT;Database=lexwatch_local_test;Username=TEST_USER;Password=TEST_PASSWORD</LEXWATCH_TEST_DATABASE>
    </EnvironmentVariables>
  </RunConfiguration>
</RunSettings>
```

저장소 루트에서 `dotnet test backend/LexWatch.sln --no-restore --settings /path/to/lexwatch-tests.runsettings`를 실행한다. Python 체크포인트 테스트는 `ai/`에서 같은 격리 인스턴스의 접속 문자열을 `AGENT_TEST_DSN`으로 설정한 뒤 `.venv/bin/pytest tests/test_agent_persistence.py -q`로 실행한다.

아래 명령은 저장소 루트에서 AI 이미지를 빌드하고 합성 조문 한 건으로 키 없는 환경의 헬스 체크와 분석 응답을 확인한다. Docker 설정 디렉터리는 `mktemp`로 새로 만든다.

```bash
image_config=$(mktemp -d)
docker --config "$image_config" build -f ai/Dockerfile -t lexwatch-agent-ai:verify .
docker run --rm -i --network none lexwatch-agent-ai:verify python - <<'PYTHON'
from fastapi.testclient import TestClient
from app.main import app

request = {
    "run_id": "smoke", "group_code": "labor", "interest_text": "",
    "law": {"law_id": "1", "name": "법령", "promulgation_date": "2026-01-01", "summary": ""},
    "evidence": [{"id": "law:1:제1조", "kind": "law", "title": "제1조", "body": "적용한다."}],
}
with TestClient(app) as client:
    assert client.get("/health").status_code == 200
    reply = client.post("/analyze", json=request)
    assert reply.status_code == 200
    assert reply.json()["provider"]["kind"] == "fallback"
    assert reply.json()["memo"][0]["sentence"].startswith("[키 없음")
PYTHON
```

## 다음 시작점

운영 전환과 롤백 검증은 완료했다. 다음에는 장시간 유휴 후 전체 기동 시간, 큰 입력과 다중 인스턴스 부하, 실제 모델의 법률 정확도를 별도 기준으로 측정한다. 현재 운영 모드는 `langgraph`이며 문제가 생기면 검증한 `legacy` 경로로 복귀한다. [운영 절차와 정리 예약](../../deploy.md#영향-분석-체크포인트-운영)

### 전환 준비에서 발견한 문제와 조치

2026-12-08 운영 활성화 준비에서 Supabase 세션 풀러가 libpq 시작 옵션의 `search_path`를 적용하지 않는 동작을 확인했다. `agent_runtime`을 기대한 초기화가 `public`에 빈 체크포인트 테이블을 만들어 전용 스키마 권한 부여가 실패했다. 당시 런타임은 `legacy`였고 운영 분석 입력은 기록되지 않았다. 시작 옵션이 무시되는 격리 DB 회귀 테스트를 먼저 추가하고, 관리 연결·잠금 연결·풀 연결에서 SQL로 스키마를 명시하도록 보완한 뒤 전환했다.

같은 전환 검토에서 Supavisor가 전달하는 프로토콜 PID와 PostgreSQL의 실제 PID가 다름도 확인했다. 잠금 소유권은 잠금을 획득한 같은 SQL 연결의 `pg_backend_pid()`로 검사한다. 프로토콜 PID를 0으로 바꾼 실제 DB 회귀 테스트에서 기존 코드의 `ANALYSIS_LOCK_LOST`를 재현한 뒤 수정했다.

최종 검토와 수정 재검토 결과는 `reviews/`에 보존했다. 운영 전환 결과와 검증 범위는 [운영 전환 기록](reviews/2026-12-08-production-activation.md)으로 연결한다.
