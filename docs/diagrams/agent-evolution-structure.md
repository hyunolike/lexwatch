# 에이전트 내부 구조의 변화

README의 ‘에이전트의 변화’에 넣을 세 단계 구조도를 내장 `image_gen`으로 새로 제작했다. 기존 2열 비교도는 보관하고 연결했다. Python 루프에서 LangGraph로 바뀔 때는 복구 방식이, Deep Agents로 바뀔 때는 조사 역할이 달라졌다는 점을 그림으로 표현한다.

| 자료 | 저장 경로 |
|---|---|
| 새 3D 구조도 | [agent-evolution-structure-2026-12-09.png](../images/agent-evolution-structure-2026-12-09.png) |
| 편집 원본 | [Mermaid](agent-evolution-structure.mmd) |
| 확대 보기 | [SVG](agent-evolution-structure.svg) |
| 전체 생성 문구 | [프롬프트 JSON](agent-evolution-structure-prompt.json) |

## 그림의 구조와 근거

1. Python 루프에서는 한 에이전트가 도구 선택과 원문 조회, 초안 작성을 반복한다. 분석이 중단되면 .NET이 해당 단계를 다시 시도한다. [loop.py](../../ai/app/agent/loop.py)
2. LangGraph는 단일 에이전트의 판단과 도구, 검증과 보완을 노드로 나누고 완료 상태를 저장한다. [graph.py](../../ai/app/agent/graph.py), [runtime.py](../../ai/app/agent/runtime.py)
3. Deep Agents는 같은 LangGraph 기반 위에서 부모가 필요한 조사 계획을 세우고 원문 확보를 `source-researcher`에 맡길 수 있다. 자식의 근거와 호출 기록은 부모로 반환하며 후보를 직접 업무 DB에 저장하지 않는다. [deep_graph.py](../../ai/app/agent/deep_graph.py), [deep_tools.py](../../ai/app/agent/deep_tools.py)

부모가 직접 원문을 조회하는 경로도 유지한다. 그림의 ‘초안 후보 → 공통 검증’은 부모가 만든 최종 후보에 대한 검증이다. 자식은 계획·위임·메모 쓰기를 맡지 않으며 다시 위임하지 않는다. 가상 원문과 메모는 분석 상태 안에만 존재한다.

LangGraph와 Deep Agents에는 같은 분석 ID의 누적 예산과 체크포인트 재개를 적용한다. 저장 전 중단된 외부 호출까지 정확히 한 번 실행된다는 의미는 아니다. 최종 업무 저장과 사람 승인 경계는 유지하며 정확도나 속도 개선 수치를 주장하지 않는다. [실제 운영 검증](../features/deep-agents/reviews/2026-12-09-production-activation-v2.md)

기술 표시는 일러스트이며 공식 로고 파일이나 제휴 표시가 아니다. CLI나 별도 이미지 API 키를 사용하지 않았다. 기존 그림을 덮어쓰지 않고 새 경로에 저장했다.

[이번 개편 전 README](../history/README-before-agent-structure-2026-12-09.md) · [직전 2열 비교도와 시스템 구조도](production-deep-agents-illustrations.md) · [이전 세 단계 개요](../images/evolution-deep-agents-active-2026-12-09.png)
