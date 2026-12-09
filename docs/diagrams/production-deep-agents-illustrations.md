# Deep Agents 운영 비교와 현재 구조도

2026-12-09 운영 전환을 완료한 뒤 README에 넣을 그림 두 장을 내장 `image_gen`으로 새로 제작했다. 기존 부엉이와 기술 표시의 스타일을 이어가며 이전 그림은 덮어쓰지 않았다. CLI나 별도 이미지 API 키는 사용하지 않았다.

| 그림 | 저장 경로 | 편집 원본 | 확대 보기 |
|---|---|---|---|
| 이전 LangGraph와 현재 Deep Agents 비교 | [비교 PNG](../images/langgraph-vs-deep-agents-production-2026-12-09.png) | [Mermaid](langgraph-vs-deep-agents-production.mmd) | [SVG](langgraph-vs-deep-agents-production.svg) |
| 현재 시스템 구조 | [구조 PNG](../images/system-production-deep-agents-2026-12-09.png) | [Mermaid](system-production-deep-agents.mmd) | [SVG](system-production-deep-agents.svg) |

[전체 생성 프롬프트](production-deep-agents-prompts.json)를 보존했다. 생성 그림은 구조의 개요이며 세부 분기와 수정은 Mermaid를 기준으로 한다. 기술 표시는 식별용 일러스트이며 공식 로고 원본이나 제휴 표시가 아니다.

구조도 초안에서는 읽기 전용 원문 조회 선이 .NET에서 출발해 내장 이미지 편집으로 Python과 공개 원문 사이로 옮겼다. 수정 뒤 브라우저의 두 경로, .NET 수집과 업무 저장, Python 원문 조회와 상태 저장의 연결을 다시 확인했다. 원문 조회 선의 양쪽 화살표는 요청과 반환을 묶어 표시한 것이다.

## 비교 그림에서 읽을 내용

이전 `langgraph` 모드는 한 에이전트의 도구 선택과 원문 조회, 후보 작성과 검증을 그래프로 연결했다. 현재 `deepagents` 모드는 이 복구 기반을 유지하면서 필요한 경우 계획을 세우고 한 단계 원문 조사를 위임한다. 계획과 위임은 선택이며 부모와 자식의 호출도 같은 분석 예산에서 차감한다.

`/evidence/`는 읽기 전용 원문이고 `/notes/`는 부모만 쓸 수 있는 분석별 가상 메모다. 가상 파일은 호스트 파일 시스템이나 셸에 연결하지 않는다. 메모나 조사 요약을 인용 근거로 채택하지 않으며, 최종 후보는 공통 원문·인용 검증을 거친다. 후보 제출 도구 `JSON`도 내부 조사 루프만 종료한다.

별도 LangGraph 모드는 복귀 경로로 남아 있다. Deep Agents 내부의 LangGraph 기반과 복귀 모드는 서로 다른 역할이며, 두 운영 모드를 동시에 실행한다는 뜻은 아니다. 도입 전후의 법률 정확도나 평균 속도를 비교한 결과는 아직 없다.

## 구조도에서 읽을 내용

- 브라우저는 Netlify의 검토 화면과 Render의 .NET API를 각각 호출한다.
- Render의 .NET 업무 API와 워커가 단계 재시도와 최종 저장을 소유한다. Python FastAPI는 분류와 분석, 검사를 담당한다.
- Python 안에서 Deep Agents가 LangGraph 위에 실행된다. 필요하면 부모가 `source-researcher`에 원문 확보를 맡기며 자식의 재위임은 금지한다.
- 운영 모델은 기존 Groq `openai/gpt-oss-120b`를 명시 선택했다. Cloudflare 일일 무료 한도 소진에 따라 자동 공급자 전환은 사용하지 않는다.
- 하나의 Supabase PostgreSQL 안에서 업무 데이터와 `agent_runtime` 체크포인트·누적 예산을 나눈다. 모델에는 업무 저장이나 승인 도구가 없다.

## 확인 근거와 이전 자료

| 내용 | 구현 또는 검증 |
|---|---|
| 이전 단일 에이전트 그래프 | [graph.py](../../ai/app/agent/graph.py) |
| 현재 하네스와 한 단계 조사 위임 | [deep_graph.py](../../ai/app/agent/deep_graph.py) |
| 원문·메모 경계와 후보 제출 | [deep_tools.py](../../ai/app/agent/deep_tools.py) |
| 상태와 호출 예산 | [runtime.py](../../ai/app/agent/runtime.py), [budget.py](../../ai/app/agent/budget.py) |
| 배포와 브라우저 API 호출 | [CI](../../.github/workflows/ci.yml), [Render](../../render.yaml), [웹 API 연결](../../web/src/lib/api.ts) |
| 실제 재시작·단일 초안·복귀 검증 | [운영 기록](../features/deep-agents/reviews/2026-12-09-production-activation-v2.md) |
| 이번 개편 전 전문과 그림 | [README 보관본](../history/README-before-production-comparison-2026-12-09.md), [직전 제작 기록](deep-agents-active-3d-illustrations.md) |

확인 범위는 문서와 구현의 일치, 한국어 문구와 화살표, README 렌더링과 상대 링크, 보관본 및 이전 그림 보존이다. 시스템 동작과 운영 설정은 변경하지 않는다.
