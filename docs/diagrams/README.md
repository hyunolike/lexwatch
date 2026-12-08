# 시스템 구조도와 흐름도

[최신 README](../../README.md)의 3D 그림과 세부 흐름을 확인할 Mermaid 원본을 모았다. 3D 그림은 같은 부엉이와 색감을 사용해 내장 `image_gen` 도구로 새로 제작했다. Mermaid 원본은 제품 코드와 배포 설정을 읽고 직접 작성했으며, 상세 분기와 연결을 확인하거나 수정할 때 사용한다.

| 3D 그림 | 제작 프롬프트 | 세부 흐름 |
|---|---|---|
| [시스템 구조](../images/system-architecture-3d.png) | [제작 기록](3d-illustrations.md#시스템-구조) | [SVG](system-architecture.svg) |
| [수집에서 승인까지](../images/review-workflow-3d.png) | [제작 기록](3d-illustrations.md#수집에서-승인까지) | [SVG](review-workflow.svg) |
| [분석 에이전트 실행 구조](../images/analysis-runtime-3d.png) | [제작 기록](3d-illustrations.md#분석-에이전트-실행-구조) | [SVG](analysis-runtime.svg) |
| [LangGraph 전후 비교](../images/langgraph-before-after-3d.png) | [프롬프트와 로고 출처](langgraph-before-after-3d-prompt.md) | [SVG](langgraph-before-after.svg) |

3D 그림은 주요 역할과 흐름을 요약한다. 업무 흐름 그림의 파트너 승인은 추가 검토 대상일 때만 필요하다. 분석 재개 위치는 저장된 상태에 따라 결정되며, 외부 호출 직후 체크포인트 저장 전에 중단되면 해당 호출이 반복될 수 있다.

| 편집 원본 | 상세 SVG | 확인할 코드 |
|---|---|---|
| [system-architecture.mmd](system-architecture.mmd) | [SVG](system-architecture.svg) | [Compose](../../docker-compose.yml), [배포 설정](../../render.yaml), [워크플로](../../.github/workflows/ci.yml) |
| [review-workflow.mmd](review-workflow.mmd) | [SVG](review-workflow.svg) | [.NET 업무 단계](../../backend/src/LexWatch.Api/Workflow/Steps/), [검토와 승인 API](../../backend/src/LexWatch.Api/Reviews/ReviewEndpoints.cs) |
| [analysis-runtime.mmd](analysis-runtime.mmd) | [SVG](analysis-runtime.svg) | [legacy 분기](../../ai/app/agent/loop.py), [그래프 노드](../../ai/app/agent/graph.py), [.NET 고정 입력과 저장](../../backend/src/LexWatch.Api/Workflow/Steps/AnalyzeStep.cs) |
| [langgraph-before-after.mmd](langgraph-before-after.mmd) | [SVG](langgraph-before-after.svg) | [기존 루프](../../ai/app/agent/loop.py), [상태 재개](../../ai/app/agent/runtime.py), [운영 복구 검증](../features/agent-reliability/reviews/2026-12-08-production-activation.md) |

점선은 그림의 레이블에 적힌 별도 조건이 있는 연결이다. 2026-12-08 운영은 LangGraph와 체크포인트 저장소를 사용하도록 전환했다. 코드 기본값인 legacy는 롤백 경로로 유지한다. 검토 채팅에는 분석 체크포인터를 사용하지 않는다. [운영 전환 검증](../features/agent-reliability/reviews/2026-12-08-production-activation.md)

## 다시 그리기

Mermaid CLI 11.17.0으로 생성했다. 저장소 루트에서 `mmdc --version`으로 버전을 확인한 뒤 각 원본을 렌더링한다. 한글 글꼴이 설치된 환경을 사용한다.

```bash
mmdc -i docs/diagrams/system-architecture.mmd -o docs/diagrams/system-architecture.svg -c docs/diagrams/mermaid-config.json -w 1600
mmdc -i docs/diagrams/review-workflow.mmd -o docs/diagrams/review-workflow.svg -c docs/diagrams/mermaid-config.json -w 1600
mmdc -i docs/diagrams/analysis-runtime.mmd -o docs/diagrams/analysis-runtime.svg -c docs/diagrams/mermaid-config.json -w 1600
mmdc -i docs/diagrams/langgraph-before-after.mmd -o docs/diagrams/langgraph-before-after.svg -c docs/diagrams/mermaid-config.json -w 1600
```

`mermaid-config.json`에 색, 글꼴과 간격을 둔다. SVG는 GitHub에서 바로 표시되도록 텍스트 레이블로 생성하고 원본과 함께 갱신한다. 제목과 설명은 접근성을 위해 `accTitle`과 `accDescr`로 제공한다.

문서를 바꾼 뒤 상대 링크와 앵커, 그림 렌더링을 확인한다. 제품 동작을 바꾸지 않는 문서 변경이므로 앱 전체 테스트는 다시 실행하지 않는다.
