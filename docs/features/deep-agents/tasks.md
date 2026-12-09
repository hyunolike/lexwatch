# Deep Agents 도입 진행 상태

2026-12-09 사용자가 설계와 구현, 검증 조건 충족 후 운영 전환을 승인했다. 실제 SDK 구현과 운영 코드 배포를 마쳤다. 운영 활성화 검증은 공급자 한도와 출력 오류로 보류했고 운영 모드는 `langgraph`로 복귀했다. [실제 운영 검증과 남은 조건](reviews/2026-12-09-production-activation.md).

| 항목 | 상태와 근거 |
|---|---|
| 명세와 설계, SDK 확인 | [명세](spec.md), [설계](design.md), [SDK 조사](research.md), [계획](plan.md) |
| 구현 준비 검토 | codec 제어 타입, 합산 상태 한도, 단일 도구 실행 규칙을 계획에 반영 |
| 모델 연결과 저장 경계 | 기존 공급자와 동일한 누적 예산 사용. 닫힌 공개 상태 codec, 부모/자식 합산 1MiB |
| 실제 하네스 | 계획, 한 단계 source-researcher 위임, 읽기 전용 원문과 주 에이전트 전용 가상 메모 |
| API와 업무 연결 | 세 모드 선택, OpenAPI/C# 동시 생성, .NET 실행 요약에 `deepagents` |
| 복구 | 실제 자식 프로세스 강제 종료 후 새 프로세스 재개. 원문 HTTP 1회 유지, 모델 6회, 도구 시도 3회. 완료 응답 재요청은 추가 호출 없음 |
| 적대적 상태 검사 | 동시 pending writes 합산 제한, 비밀정보 차단, 손상 codec, 원문 충돌과 모드 복귀 예산 보존 |
| 코드 검토 | Important 5건 수정, 회귀 검사 RED→GREEN. [검토와 조치](reviews/2026-12-09-code-review.md) |
| 로컬 테스트 | Python 308개 통과(실제 PostgreSQL, 생략 0), .NET 371개 통과(생략 0), 웹 Vitest 368개와 CSS 13개 통과 |
| 고정 계약 평가 | v3 동일 데이터와 공급자 조건에서 legacy/langgraph/deepagents 각 40/40. [Deep Agents 결과](../../../eval/results/deepagents_contract_v3_2026-12-09.json), [LangGraph](../../../eval/results/langgraph_contract_v3_2026-12-09.json), [legacy](../../../eval/results/legacy_contract_v3_2026-12-09.json) |
| 실제 공급자 격리 검증 | Cloudflare: 계획→원문 조사 위임→인용 검증→초안 완료. 모델 6, 물리 공급자 6, 도구 3, 원문 HTTP 1, 24.4초. 저장된 결과 재사용 확인 |
| 제한 컨테이너 | Linux 512MiB 제한, health와 DB 분석/완료 응답 재사용 통과. 단일 scripted 분석 최대 RSS 113,639,424 bytes, 종료 직전 cgroup 129,740,800 bytes. 새 이미지 자체는 CI 빌드로 확인 |
| CI와 코드 배포 | [PR #54](https://github.com/hyunolike/lexwatch/pull/54) 병합. [main CI와 웹/API/AI 배포](https://github.com/hyunolike/lexwatch/actions/runs/48189354010) 모두 성공, SHA `04b44ee` |
| 운영 활성화 | 원문 조회 후 실제 재시작과 같은 ID 재개, HTTP 1회 유지 관찰. 공급자 한도/출력 오류로 최종 초안 완료 조건 미통과. LangGraph 복귀. .NET 단일 초안과 최종 재활성화는 미완료 |

계약 평가 v3는 원문 문자 일치만 지원 판정하는 고정 공급자를 사용한다. 예상 정답은 평가 단계에만 쓰고 공급자 입력으로 넣지 않는다. v2와 검증 공급자 조건이 다르므로 v2 대비 정확도 향상을 주장하지 않는다. 실제 모델 법률 정확도, 다중 인스턴스 부하와 장기 유휴 성능은 측정하지 않았다.

로컬 DB는 임시 PostgreSQL `127.0.0.1:55440/lexwatch_agent_test`와 .NET pgvector `55441/lexwatch_deep_test`를 사용했다. Docker VM 저장 공간 부족으로 사용자 이미지를 정리하지 않고 tmpfs DB와 호스트 임시 디렉터리에 설치한 Linux 의존성으로 격리 검증한다. 새 이미지 빌드는 CI에서 확인한다.

```bash
cd ai
AGENT_TEST_DSN=postgresql://postgres:test@127.0.0.1:55440/lexwatch_agent_test .venv/bin/python -m pytest -q
AGENT_TEST_DSN=postgresql://postgres:test@127.0.0.1:55440/lexwatch_agent_test .venv/bin/python ../scripts/eval_agent.py --agent-runtime deepagents --output ../eval/results/deepagents_contract_v3_2026-12-09.json
```

## 운영 출력 호환성 보완

부모에만 예산이 적용되는 스키마 기반 `JSON` 후보 제출 도구를 등록했다. SDK는 조사 루프만 종료하고 기존 원문 검증과 보완으로 진행한다. 일반 JSON 본문 응답도 유지한다. [설계 보완](design.md#운영-출력-호환성-보완-2026-12-09), [독립 검토](reviews/2026-12-09-output-submission-review.md).

기존 40개 계약 사례는 제출 보완 후에도 40/40이며 [별도 결과](../../../eval/results/deepagents_contract_v3_submission_2026-12-09.json)로 보존했다. 실제 Groq 격리 분석과 완료 응답 재사용이 통과했다. 모델6/물리요청9/도구4/HTTP1, 50.63초였다. 운영 활성화와 실제 재시작 검증은 이 보완 코드를 병합·배포한 뒤 진행한다.

출력 보완 최종 Python 회귀 결과는 실제 PostgreSQL에서 315개 통과, 생략 0개다.

운영 전환에서는 계속 일일 한도 소진을 반환하는 Cloudflare의 반복 재시도를 피하도록 이미 연결된 Groq를 명시 선택한다. 기존 Groq 모델과 키, 과금 및 분석 예산은 유지한다. 원래 선택값 `auto`를 기록하며, 자동 공급자 경로 복원은 Cloudflare 정상화 후 별도 검증한다.
