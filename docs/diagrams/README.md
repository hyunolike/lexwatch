# README의 그림과 편집 원본

[최신 README](../../README.md)의 배너와 네 개의 설명 그림을 2026-12-09 새로 제작했다. 현재 운영인 Deep Agents와 LangGraph 복귀 경로를 구분한다. 초기 보류 상태 그림도 별도 파일로 보존했다. 생성 그림은 개요를 보여 주며 정확한 분기와 편집은 Mermaid 원본을 기준으로 한다.

| 새 3D 그림 | 편집 원본 | 상세 SVG |
|---|---|---|
| [배너](../images/hero-deep-agents-2026-12-09.png) | [생성 프롬프트](deep-agents-3d-prompts.json) | — |
| [시스템 구조](../images/architecture-deep-agents-active-2026-12-09.png) | [architecture-deep-agents-active.mmd](architecture-deep-agents-active.mmd) | [SVG](architecture-deep-agents-active.svg) |
| [수집에서 사람 승인까지](../images/workflow-deep-agents-active-2026-12-09.png) | [workflow-deep-agents-active.mmd](workflow-deep-agents-active.mmd) | [SVG](workflow-deep-agents-active.svg) |
| [분석 실행과 복구](../images/runtime-deep-agents-active-2026-12-09.png) | [runtime-deep-agents-active.mmd](runtime-deep-agents-active.mmd) | [SVG](runtime-deep-agents-active.svg) |
| [에이전트 변화](../images/evolution-deep-agents-active-2026-12-09.png) | [evolution-deep-agents-active.mmd](evolution-deep-agents-active.mmd) | [SVG](evolution-deep-agents-active.svg) |

[현재 상태 편집과 내용 확인](deep-agents-active-3d-illustrations.md) · [최초 생성 프롬프트](deep-agents-3d-prompts.json) · [현재 상태 편집 프롬프트](deep-agents-active-3d-prompts.json) · [보정 프롬프트](deep-agents-3d-corrections.json)

## 확인할 구현

| 내용 | 코드와 기록 |
|---|---|
| 배포 경계와 브라우저 호출 | [Compose](../../docker-compose.yml), [Render](../../render.yaml), [CI](../../.github/workflows/ci.yml) |
| 업무 흐름과 사람 승인 | [.NET 단계](../../backend/src/LexWatch.Api/Workflow/Steps/), [승인 API](../../backend/src/LexWatch.Api/Reviews/ReviewEndpoints.cs) |
| LangGraph 노드와 모드 선택 | [graph.py](../../ai/app/agent/graph.py), [runtime.py](../../ai/app/agent/runtime.py) |
| Deep Agents와 자료 경계 | [deep_graph.py](../../ai/app/agent/deep_graph.py), [deep_tools.py](../../ai/app/agent/deep_tools.py) |
| 상태와 예산 | [checkpoints.py](../../ai/app/agent/checkpoints.py), [budget.py](../../ai/app/agent/budget.py) |
| 실제 운영 결과 | [운영 활성화와 실제 복귀·재활성화](../features/deep-agents/reviews/2026-12-09-production-activation-v2.md) |

같은 분석은 저장한 상태의 다음 미완료 지점부터 재개한다. 외부 호출 직후 저장 전에 중단되면 해당 호출은 반복될 수 있다. 모드별 상태를 분리하며 두 모드를 동시에 실행하지 않는다. 변호사와 필요한 경우 파트너가 최종 승인한다. 가상 메모와 하위 에이전트 요약은 원문 근거가 아니다.

## 이전 그림

[활성화 반영 전 README](../history/README-before-deep-agents-activation-2026-12-09.md)와 [초기 Deep Agents 그림 기록](deep-agents-3d-illustrations.md)에 보류 당시의 그림과 편집 원본을 보존했다.

이전 파일은 덮어쓰거나 삭제하지 않았다. [이력의 그림 목록](../history/README.md#deep-agents-추가와-문서-개편)과 [개편 전 README](../history/README-before-deep-agents-visual-refresh-2026-12-09.md)에 연결했다.

- [기존 시스템 구조](../images/system-architecture-3d.png), [Mermaid](system-architecture.mmd), [SVG](system-architecture.svg)
- [기존 업무 흐름](../images/review-workflow-3d.png), [Mermaid](review-workflow.mmd), [SVG](review-workflow.svg)
- [기존 분석 실행](../images/analysis-runtime-3d.png), [Mermaid](analysis-runtime.mmd), [SVG](analysis-runtime.svg)
- [LangGraph 전후 비교](../images/langgraph-before-after-3d.png), [Mermaid](langgraph-before-after.mmd), [SVG](langgraph-before-after.svg)
- [기존 3D 제작 기록](3d-illustrations.md), [전후 비교 프롬프트](langgraph-before-after-3d-prompt.md)

## 세부 흐름 다시 그리기

Mermaid CLI 11.17.0과 [공유 설정](mermaid-config.json)을 사용한다. 저장소 루트에서 실행한다.

```bash
mmdc -i docs/diagrams/architecture-deep-agents-active.mmd -o docs/diagrams/architecture-deep-agents-active.svg -c docs/diagrams/mermaid-config.json -w 1600
mmdc -i docs/diagrams/workflow-deep-agents-active.mmd -o docs/diagrams/workflow-deep-agents-active.svg -c docs/diagrams/mermaid-config.json -w 1600
mmdc -i docs/diagrams/runtime-deep-agents-active.mmd -o docs/diagrams/runtime-deep-agents-active.svg -c docs/diagrams/mermaid-config.json -w 1600
mmdc -i docs/diagrams/evolution-deep-agents-active.mmd -o docs/diagrams/evolution-deep-agents-active.svg -c docs/diagrams/mermaid-config.json -w 1600
```

3D 자산은 내장 이미지 생성 도구와 위 프롬프트로 제작한다. 실제 스크린샷은 별도 화면 기록으로 유지한다. 문서 수정 뒤 상대 링크와 앵커, 보관본의 내용 보존, 그림의 글자와 연결을 확인한다.
