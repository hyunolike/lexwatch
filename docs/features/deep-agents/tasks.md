# Deep Agents 도입 진행 상태

2026-12-09 사용자가 설계와 구현, 검증 조건 충족 후 운영 전환을 승인했다. 실제 SDK 구현과 운영 코드 배포를 마쳤다. 첫 운영 활성화 검증은 보류했으나 출력 제출을 보완한 뒤 전환 조건을 통과했다. 현재 `deepagents`와 기존 `groq`를 명시 선택해 운영한다. [최종 운영 검증](reviews/2026-12-09-production-activation-v2.md).

| 항목 | 상태와 근거 |
|---|---|
| 명세와 설계, SDK 확인 | [명세](spec.md), [설계](design.md), [SDK 조사](research.md), [계획](plan.md) |
| 구현 준비 검토 | codec 제어 타입, 합산 상태 한도, 단일 도구 실행 규칙을 계획에 반영 |
| 모델 연결과 저장 경계 | 기존 공급자와 동일한 누적 예산 사용. 닫힌 공개 상태 codec, 부모/자식 합산 1MiB |
| 실제 하네스 | 계획, 한 단계 source-researcher 위임, 읽기 전용 원문과 주 에이전트 전용 가상 메모 |
| API와 업무 연결 | 세 모드 선택, OpenAPI/C# 동시 생성, .NET 실행 요약에 `deepagents` |
| 복구 | 실제 자식 프로세스 강제 종료 후 새 프로세스 재개. 원문 HTTP 1회 유지, 모델 6회, 도구 시도 3회. 완료 응답 재요청은 추가 호출 없음 |
| 적대적 상태 검사 | 동시 pending writes 합산 제한, 비밀정보 차단, 손상 codec, 원문 충돌과 모드 복귀 예산 보존 |
| 코드 검토 | 초기 Important 5건 수정과 native 제출 호환성 보완, 회귀 검사 RED→GREEN. [검토와 조치](reviews/2026-12-09-code-review.md) |
| 로컬 테스트 | Python 315개 통과(실제 PostgreSQL, 생략 0), .NET 371개 통과(생략 0), 웹 Vitest 368개와 CSS 13개 통과 |
| 고정 계약 평가 | v3 동일 데이터와 공급자 조건에서 legacy/langgraph/deepagents 각 40/40. [Deep Agents 결과](../../../eval/results/deepagents_contract_v3_2026-12-09.json), [LangGraph](../../../eval/results/langgraph_contract_v3_2026-12-09.json), [legacy](../../../eval/results/legacy_contract_v3_2026-12-09.json) |
| 실제 공급자 격리 검증 | Cloudflare: 계획→원문 조사 위임→인용 검증→초안 완료. 모델 6, 물리 공급자 6, 도구 3, 원문 HTTP 1, 24.4초. 저장된 결과 재사용 확인 |
| 제한 컨테이너 | Linux 512MiB 제한, health와 DB 분석/완료 응답 재사용 통과. 단일 scripted 분석 최대 RSS 113,639,424 bytes, 종료 직전 cgroup 129,740,800 bytes. 새 이미지 자체는 CI 빌드로 확인 |
| CI와 코드 배포 | [PR #54](https://github.com/hyunolike/lexwatch/pull/54) 이후 [출력 보완 #57](https://github.com/hyunolike/lexwatch/pull/57) 병합. [main 검사와 웹/API/AI 코드 배포](https://github.com/hyunolike/lexwatch/actions/runs/48203571828) 모두 성공, 기능 SHA `b781d9e` |
| 운영 활성화 | 실제 새 프로세스가 원문 HTTP1을 유지해 초안 완료, 완료 응답 동일. .NET 자동 재시도2회째 성공과 단일 초안1건, 크리틱3단계 성공. 실제 LangGraph 복귀 후 Deep Agents 재활성화와 예산 보존 완료 |

계약 평가 v3는 원문 문자 일치만 지원 판정하는 고정 공급자를 사용한다. 예상 정답은 평가 단계에만 쓰고 공급자 입력으로 넣지 않는다. v2와 검증 공급자 조건이 다르므로 v2 대비 정확도 향상을 주장하지 않는다. 실제 모델 법률 정확도, 다중 인스턴스 부하와 장기 유휴 성능은 측정하지 않았다.

로컬 DB는 임시 PostgreSQL `127.0.0.1:55440/lexwatch_agent_test`와 .NET pgvector `55441/lexwatch_deep_test`를 사용했다. Docker VM 저장 공간 부족으로 사용자 이미지를 정리하지 않고 tmpfs DB와 호스트 임시 디렉터리에 설치한 Linux 의존성으로 격리 검증한다. 새 이미지 빌드는 CI에서 확인한다.

```bash
cd ai
AGENT_TEST_DSN=postgresql://postgres:test@127.0.0.1:55440/lexwatch_agent_test .venv/bin/python -m pytest -q
AGENT_TEST_DSN=postgresql://postgres:test@127.0.0.1:55440/lexwatch_agent_test .venv/bin/python ../scripts/eval_agent.py --agent-runtime deepagents --output ../eval/results/deepagents_contract_v3_2026-12-09.json
```

## 운영 출력 호환성 보완

부모에만 예산이 적용되는 스키마 기반 `JSON` 후보 제출 도구를 등록했다. SDK는 조사 루프만 종료하고 기존 원문 검증과 보완으로 진행한다. 일반 JSON 본문 응답도 유지한다. [설계 보완](design.md#운영-출력-호환성-보완-2026-12-09), [독립 검토](reviews/2026-12-09-output-submission-review.md).

기존 40개 계약 사례는 제출 보완 후에도 40/40이며 [별도 결과](../../../eval/results/deepagents_contract_v3_submission_2026-12-09.json)로 보존했다. 실제 Groq 격리 분석과 완료 응답 재사용이 통과했다. 모델6/물리요청9/도구4/HTTP1, 50.63초였다. [PR #57](https://github.com/hyunolike/lexwatch/pull/57) 병합·배포 후 실제 운영 재시작과 .NET 단일 초안, 복귀 및 재활성화까지 통과했다. [최종 결과](reviews/2026-12-09-production-activation-v2.md).

출력 보완 최종 Python 회귀 결과는 실제 PostgreSQL에서 315개 통과, 생략 0개다.

운영 전환에서는 계속 일일 한도 소진을 반환하는 Cloudflare의 반복 재시도를 피하도록 이미 연결된 Groq를 명시 선택한다. 기존 Groq 모델과 키, 과금 및 분석 예산은 유지한다. 원래 선택값 `auto`를 기록하며, 자동 공급자 경로 복원은 Cloudflare 정상화 후 별도 검증한다.

## 운영 전환 후 README 비교와 구조도

- [x] LangGraph와 현재 Deep Agents를 직접 비교하는 새 3D 그림과 항목별 표 추가
- [x] 현재 시스템 구조도에 Deep Agents, LangGraph 기반 재개, 별도 복귀 모드와 기존 Groq 선택 반영
- [x] 두 PNG와 Mermaid/SVG, 생성 및 화살표 보정 프롬프트 보존
- [x] `7534500`의 README 전문을 상대 링크만 조정해 보관하고 이력에 연결
- [x] 기존 그림과 보관 문서 등 58개 자산의 Git blob 일치 확인
- [x] Mermaid 2종 렌더링, PNG/SVG 형식과 문서 상대 링크·앵커 검사 통과
- [x] README 브라우저 렌더링에서 이미지 7개 로딩과 가로 넘침 없음 확인. 새 두 그림과 표 배치 확인

[새 그림과 구현 근거](../../diagrams/production-deep-agents-illustrations.md), [이번 개편 전 README](../../history/README-before-production-comparison-2026-12-09.md). 문서와 그림만 변경했으며 기능 및 운영 설정 변경은 없다.

## 에이전트 내부 구조 변화 설명

- [x] Python 루프→LangGraph→Deep Agents의 내부 실행 구조를 새 3D 그림으로 제작
- [x] 부모의 직접 조회와 선택적 위임, 자식의 실제 근거 반환과 부모 후보 검증 표시
- [x] README에 세 단계 변화와 자료를 주고받는 순서, 공유 예산과 .NET 저장 및 사람 승인 설명 추가
- [x] 직전 README 전문과 2열 비교 그림 보존. 기존 그림과 보관 문서 등 67개 자산의 Git blob 일치 확인
- [x] 새 Mermaid/SVG 렌더링과 PNG 형식, 상대 링크와 앵커 검사 통과
- [x] README 렌더링에서 이미지 7개 로딩과 가로 넘침 없음 확인. 새 그림과 설명 배치 확인

[새 구조도와 생성 프롬프트](../../diagrams/agent-evolution-structure.md), [개편 전 README](../../history/README-before-agent-structure-2026-12-09.md). 코드와 운영 설정 변경은 없다.
