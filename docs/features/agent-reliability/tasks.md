# 작업 현황: 에이전트 고도화

- 브랜치: `feat/agent-reliability`
- 기준: `f871748`
- 명세: [spec.md](spec.md)
- 설계: [design.md](design.md)
- 조사: [research.md](research.md)

## 현재 단계

2026-12-08에 사용자 승인 범위에서 EGM 5~9단계 독립 검토 10건을 수행했다. 당시 9단계 구현 준비도 FAIL과 그때 남은 여섯 기술 계약의 처리 기록을 보존했다. [준비도 보고서](reviews/implementation_readiness_report.md), [구현 전 대응](reviews/readiness_dispositions.md)

원문 확보와 인용 검사에서 시작해 Python LangGraph 체크포인트, .NET 고정 입력과 원문 저장, 검토 화면까지 연결했다. 최종 브랜치 독립 검토와 운영 활성화는 대기 중이다.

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
| 8 | 실제 프로세스 재시작, 동시성, 회귀와 모델 비교 | AR-15~16 | 로컬 복구와 계약 검사 통과. 최종 독립 검토 대기, 실제 모델 비교 미실행 |

## 검증 기록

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

### 오프라인 계약 평가

`ai/`에서 아래 명령으로 `e209a8d`의 분석 코드를 실행했다.

```bash
AGENT_RUNTIME=legacy .venv/bin/python ../scripts/eval_agent.py --output ../eval/results/agent_contract_2026-12-08.json
```

동일한 40개 입력으로 기존 `f871748`은 20/40(개발 10/20, 보류 10/20), 새 구현은 40/40(개발 20/20, 보류 20/20)을 기록했다. 각 사례의 상태, 허용 인용과 필수 구절을 검사했다. 개발자가 작성한 결정적 후보 공급자 호출 수는 각각 48회와 60회였다. 기존 크리틱 20건과 검색 36질의 평가는 별도로 보존했다. [기준선 결과](../../../eval/results/agent_baseline_2026-12-08.json), [변경 후 결과](../../../eval/results/agent_contract_2026-12-08.json)

검사 분류는 `scripted_contract`다. 공급자 실호출이나 변호사 평가는 수행하지 않았으며 실제 모델의 법률 정확도, 지연과 운영 호출 비용은 미측정이다.

## 다음 시작점

최종 독립 검토 결과를 `reviews/`에 기록한다. 운영 전환은 격리 환경에서 세션 연결, 역할 권한과 초기화, 재시작 복구와 `legacy` 롤백을 점검하는 단계부터 시작한다. Render AI의 메모리와 최초 응답 시간, 실제 OC 권한과 모델 평가를 확인할 때까지 기본 운영 모드는 `legacy`다. [운영 전환 절차](../../deploy.md#영향-분석-체크포인트-운영)
