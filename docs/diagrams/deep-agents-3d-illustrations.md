# Deep Agents 문서의 3D 그림 제작 기록

2026-12-09 README를 현재 구현과 운영 상태에 맞춰 개편하면서 배너와 네 개의 구조·흐름 그림을 내장 `image_gen`으로 새로 제작했다. 기존 부엉이, 파랑과 보라 색감, 기술 표시를 유지했다. CLI/API 이미지 생성은 사용하지 않았다. 생성된 파일을 저장소에 복사했으며 이전 자산은 덮어쓰지 않았다.

## 그림과 원본

| 그림 | 저장된 자산 | 편집 가능한 세부 흐름 |
|---|---|---|
| 배너 | [hero](../images/hero-deep-agents-2026-12-09.png) | 소개 문구와 캐릭터 그림 |
| 시스템 구조 | [architecture](../images/architecture-deep-agents-2026-12-09.png) | [Mermaid](architecture-deep-agents.mmd), [SVG](architecture-deep-agents.svg) |
| 업무 흐름 | [workflow](../images/workflow-deep-agents-2026-12-09.png) | [Mermaid](workflow-deep-agents.mmd), [SVG](workflow-deep-agents.svg) |
| 분석 실행과 복구 | [runtime](../images/runtime-deep-agents-2026-12-09.png) | [Mermaid](runtime-deep-agents.mmd), [SVG](runtime-deep-agents.svg) |
| 에이전트 변화 | [evolution](../images/evolution-deep-agents-2026-12-09.png) | [Mermaid](evolution-deep-agents.mmd), [SVG](evolution-deep-agents.svg) |

생성에 사용한 전체 문구는 [프롬프트 JSON](deep-agents-3d-prompts.json)의 같은 이름 키에 보존했다. 구조와 실행 그림의 보정 문구는 [보정 프롬프트](deep-agents-3d-corrections.json)에 있다. 일반 생성은 새 그림으로 요청했고 보정은 생성된 로컬 파일을 확인한 뒤 해당 이미지 하나만 참조했다.

## 내용 확인과 보정

- 운영 중인 LangGraph는 초록, Deep Agents의 구현 완료와 운영 활성화 보류는 주황으로 구분했다. 보류 상태를 배포 성공이나 법률 정확도 개선으로 표시하지 않는다.
- .NET이 업무 상태, 재시도, 최종 저장과 사람 승인을 담당한다. Python과 하위 에이전트가 사람 대신 승인하는 흐름은 없다.
- 브라우저가 API를 직접 호출한다. GitHub Actions는 Render 경계 밖에 있다. 같은 PostgreSQL 서버 안의 업무 데이터와 분석 상태를 두 개의 물리 DB로 그리지 않는다.
- 시스템 구조의 최초 생성본에는 원문 조회선 끝이 연결되지 않았다. Python에서 공개 법률 자료로 가도록 해당 선만 보정했다.
- 실행 그림의 조회 결과 반환선은 보완 1회 제한과 다른 흐름이다. 반환선 레이블을 고쳤고 보완 제한은 인용 검증에 표시했다. .NET으로 가는 분석 응답도 체크포인트가 아닌 선택한 분석 모드에서 나오도록 보정했다.
- 3D 그림은 개요다. 같은 판단 노드의 반복을 펼쳐 그렸으며 저장 전 외부 호출의 반복 가능성, 세부 조건과 실제 분기는 README와 Mermaid 원본을 기준으로 확인한다. 두 실행 모드를 동시에 돌린다는 뜻이 아니다.
- 실제 UI 화면 기록은 생성 그림으로 바꾸지 않았다. [기존 스크린샷](../screenshots/01-approval-queue.png)은 실제 화면 자산으로 구분한다.

## 기술 표시와 출처

.NET, Python, PostgreSQL, Next.js와 LangGraph 표시는 기술을 식별하기 위한 일러스트 표현이다. 각 프로젝트의 공식 표장을 참고했지만, 생성 이미지의 표시는 공식 배포 로고 파일 자체가 아니다. Deep Agents는 임의 로고를 만들지 않고 이름으로 표시했다. 제휴나 공식 인증을 뜻하지 않는다.

[.NET](https://dotnet.microsoft.com/), [Python](https://www.python.org/community/logos/), [PostgreSQL](https://www.postgresql.org/about/press/), [Next.js](https://nextjs.org/), [LangGraph 공식 저장소](https://github.com/langchain-ai/langgraph), [Deep Agents 공식 저장소](https://github.com/langchain-ai/deepagents)

이전 제작 과정과 그림은 [기존 3D 제작 기록](3d-illustrations.md), [LangGraph 전후 비교](langgraph-before-after-3d-prompt.md), [개편 전 README](../history/README-before-deep-agents-visual-refresh-2026-12-09.md)에서 확인한다.
