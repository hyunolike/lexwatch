# 그림의 후보 기술 전체 연동 가능성

확인일: 2026-12-12. [3D 그림](../images/ai-pipeline-improved-3d-2026-12-12.png) · [기술 조사](ai-pipeline-2026-12-12.md)

## 판단

그림에서 후보로 표시한 기술 9개를 모두 지원하도록 연결하는 것은 가능하다. 같은 역할의 도구는 선택 실행과 비교 실행을 제공하고, 운영 요청 하나마다 전부 호출하는 방식은 기본값으로 삼지 않는 구성이 적합하다. 아래는 가능성 검토와 연결 제안이며 승인된 구현 설계나 구현 완료 목록이 아니다.

| 후보 | 실제 연결할 역할 | 검증해야 도입으로 볼 수 있는 결과 |
|---|---|---|
| Docling | 별도 전처리 작업에서 PDF를 구조화 | 실제 문서의 본문·표·원문 위치 추출 |
| Upstage Document Parse | 같은 전처리 계약의 API 어댑터 | 실제 API 응답과 Docling 결과를 동일 정답으로 비교 |
| Kiwi | 한국어 검색 토큰 생성 | 기존 바이그램 대비 검색 결과, .NET/Python 토큰 계약 |
| BGE Reranker | 초기 검색 후보의 재채점 | 실제 모델 점수·새 순위·추가 지연·원문 근거 연결 |
| ir-measures | qrels/run 기반 검색 지표 | 기존 .NET 계산과 지표 정의를 맞춘 결과 |
| Ragas | 근거·답변·실행의 평가 작업 | 실제 평가 입력·judge·점수·실패 결과 보관 |
| DeepEval | 별도 평가 실행기와 회귀 검사 | 같은 사례를 실제 지표로 채점하고 Ragas와 차이 기록 |
| Langfuse | 관측 목적지 어댑터 | 실제 검색·모델·도구 trace를 조회 가능 |
| Phoenix | 다른 관측 목적지 어댑터 | 동일 상관 ID를 가진 실제 trace와 평가 연결 |

## 연결 방식 제안

기존 .NET 업무 엔진, PostgreSQL/pgvector와 Deep Agents/LangGraph는 유지한다. 전처리·로컬 모델 추론, 평가 작업, 관측 저장소를 각각 분리해 필요한 자원과 의존성을 관리한다.

- **전처리**: Docling과 Upstage를 선택하거나 공개 평가 문서에 한해 비교 실행한다. 공통 문서 표현에는 원문 판, 페이지·표·span과 변환기 버전을 남긴다. 법제처 구조화 조문은 기존 API 경로를 사용한다.
- **검색**: Kiwi 토큰화를 기존 방식과 비교하고, 초기 검색 이후 BGE 재순위를 설정으로 사용할 수 있게 검토한다. 모델 실패와 기본 검색으로의 복귀를 구분해 기록한다.
- **평가**: ir-measures는 순위 평가, Ragas와 DeepEval은 각각의 평가 실행기로 둔다. 한 지표의 두 구현을 독립적인 정확도 증거처럼 합산하지 않는다. 실제 judge 호출과 고정 응답 계약 검사를 분리한다.
- **관측**: Langfuse와 Phoenix 모두 연결 가능한 목적지로 지원한다. 평소 한 곳을 사용하고, 공개 가상 데이터의 검증 때 두 곳 전송을 선택할 수 있다. trace 전달 실패가 업무 결과를 바꾸지 않도록 설계하고 보존·삭제·마스킹을 확인한다.

기술 패키지 외에 그림에 있는 원문 위치, 버전별 색인, 기준일 필터와 평가 실패의 회귀셋 연결도 별도 구현 항목이다. 도구 설치만으로 이 기능들이 생기지는 않는다.

## 실행 환경과 미정 사항

현재 [Render 선언](../../render.yaml)은 free plan이며 [AI 의존성](../../ai/pyproject.toml)은 기존 경량 API와 agent 중심이다. Docling·Kiwi·reranker 모델과 두 관측 서버를 현 API 프로세스에 모두 적재하는 구성의 용량을 검증하지 않았다. 전처리/추론 worker와 평가 작업을 분리하고 실제 메모리·시작 시간·지연을 측정해야 한다.

Upstage 실제 호출에는 계정 API 키와 호출 예산이 필요하다. Docling은 모델 파일과 처리 자원이 필요하다. Ragas·DeepEval의 모델 기반 지표에는 별도의 judge 설정과 호출 예산이 필요하며, 기존 생성 모델을 평가자로 쓸 경우에도 사람의 판정과 보정해야 한다. [Upstage](https://console.upstage.ai/docs/capabilities/parse/document-parsing), [Docling 모델과 자원 옵션](https://docling-project.github.io/docling/usage/advanced_options/)

Langfuse와 Phoenix는 별도 저장소/서버 또는 cloud 연결을 구성해야 한다. self-host가 가능하다는 것이 인프라 비용이 없다는 뜻은 아니다. [Langfuse self-host](https://langfuse.com/self-hosting), [Phoenix self-host](https://arize.com/docs/phoenix/self-hosting)

그림의 HWP/PDF는 입력 확장 후보 표시다. Docling/Upstage의 현재 지원 형식과 HWP·HWPX 변환 품질을 확인하기 전에는 해당 형식 전체 지원을 약속하지 않는다. Gmail과 개인 접수 자료는 이 법령 파이프라인으로 보내지 않는다.

실제 개발 전에는 공개 문서만 다룰지, 사용자 업로드도 받을지와 별도 worker/관측 저장소의 배포 위치·비용 범위를 확정해야 한다. 현재 운영에 모두 활성화된 상태는 아니다.
