# Deep Agents 운영 상태 그림

실제 Deep Agents 운영 전환과 재시작 복구, .NET 단일 초안 저장 및 복귀·재활성화 검증을 통과한 뒤 기존 3D 그림의 상태 표시를 내장 `image_gen`으로 편집했다. 새 키가 필요한 CLI/API 경로는 사용하지 않았다. 캐릭터, 기술 표시와 연결은 유지했고 기존 파일은 덮어쓰지 않았다.

| 현재 그림 | 새 저장 경로 | 세부 흐름 |
|---|---|---|
| 배너 | [기존 배너 재사용](../images/hero-deep-agents-2026-12-09.png) | 상태 문구가 없어 변경 불필요 |
| 시스템 구조 | [architecture](../images/architecture-deep-agents-active-2026-12-09.png) | [Mermaid](architecture-deep-agents-active.mmd), [SVG](architecture-deep-agents-active.svg) |
| 업무 흐름 | [workflow](../images/workflow-deep-agents-active-2026-12-09.png) | [Mermaid](workflow-deep-agents-active.mmd), [SVG](workflow-deep-agents-active.svg) |
| 분석 실행과 복구 | [runtime](../images/runtime-deep-agents-active-2026-12-09.png) | [Mermaid](runtime-deep-agents-active.mmd), [SVG](runtime-deep-agents-active.svg) |
| 에이전트 변화 | [evolution](../images/evolution-deep-agents-active-2026-12-09.png) | [Mermaid](evolution-deep-agents-active.mmd), [SVG](evolution-deep-agents-active.svg) |

전체 편집 문구는 [프롬프트 JSON](deep-agents-active-3d-prompts.json)에 보존했다. 각 항목은 같은 이름의 기존 `*-deep-agents-2026-12-09.png`를 입력 이미지로 사용한다. 원본을 확인하고 상태 문구와 강조색만 바꾸도록 요청한 뒤 글자와 화살표를 다시 확인했다.

- 현재 운영은 Deep Agents이며 LangGraph는 내부 복구 기반과 별도 복귀 모드다. 두 모드를 동시에 실행한다는 뜻은 아니다.
- 공급자는 기존 Groq를 명시 선택했다. 자동 공급자 경로의 정상화는 별도 검증이 필요하다.
- .NET 업무 상태와 최종 저장, 사람 승인, 읽기 전용 원문과 가상 메모 경계, 공유 예산은 그대로다.
- 생성 그림의 기술 표시는 식별용 일러스트 표현이다. 공식 로고 파일 자체나 제휴 표시가 아니다. Deep Agents는 이름으로 표시한다.

[실제 운영 검증](../features/deep-agents/reviews/2026-12-09-production-activation-v2.md) · [활성화 반영 전 README](../history/README-before-deep-agents-activation-2026-12-09.md) · [이전 생성 및 보정 기록](deep-agents-3d-illustrations.md)
