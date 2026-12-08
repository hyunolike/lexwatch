# 조사: 법률 근거 검증과 분석 상태 복구

- 조사일: 2026-12-08
- 기준 코드: `f871748`
- 공식 제품 설명은 제공 기능의 근거로만 쓴다. 업체의 정확도나 경쟁 우위를 독립 검증한 것으로 해석하지 않는다.

## 국내

1. [슈퍼로이어 공식 소개](https://superlawyer.co.kr/): 인용 자료가 답변 취지에 맞는지 재검토하고 원문 링크를 제공한다고 설명한다. LexWatch의 인용 ID 존재 검사와 의미적 적합성을 나누는 참고다.
2. [KBL, EMNLP 2024](https://aclanthology.org/2024.findings-emnlp.319/): 엘박스와 대학 연구진이 한국 법률 지식과 추론, 변호사시험을 평가한다. 법률 체계와 과제별 평가가 필요하다는 근거다. 그 시험 성능을 개정 초안 품질로 대입하지 않는다.
3. [법제처 판례 본문 API](https://open.law.go.kr/LSO/openApi/guideResult.do?htmlName=precInfoGuide): `target=prec`, 자료 일련번호로 판시사항, 판결요지, 참조조문, 판례내용을 받을 수 있다. 현재 Python 목록 조회 다음의 상세 도구에 적용한다. 실제 OC의 오퍼레이션 권한은 실호출로 확인해야 한다.
4. [법제처 행정규칙 본문 API](https://open.law.go.kr/LSO/openApi/guideResult.do?htmlName=admrulInfoGuide): `target=admrul`, 자료 ID로 조문과 부칙을 받을 수 있다. 행정규칙과 시행령·시행규칙을 같은 검색 범위로 부르지 않는다.

## 해외

1. [Harvey Agentic Search](https://www.harvey.ai/blog/how-agentic-search-unlocks-legal-research-intelligence): 여러 출처의 결과를 반복 검색하고 종합하는 구조를 설명한다. 이번에는 검색과 본문 조회, 최종 검증을 분리하는 데 참고한다. Harvey가 LangGraph를 사용한다고 추정하지 않는다.
2. [Harvey 지식 출처 확장](https://www.harvey.ai/blog/using-agents-to-scale-harveys-knowledge-sources): URL 분류, 인용 적합성, 답변 품질을 별도로 평가하고 모호한 사례를 사람에게 넘긴다고 설명한다. 여러 평가 축을 합쳐 단일 정확도로 보이지 않는 설계에 참고한다.
3. [Anthropic Building effective agents](https://www.anthropic.com/research/building-effective-agents), 2024-12-19: 단순한 구성에서 시작하고 필요한 복잡도를 추가하라는 설계 원칙이다. 현재 모든 프레임워크를 피해야 한다는 근거로 사용하지 않는다.
4. [LangGraph 개요](https://docs.langchain.com/oss/python/langgraph/overview): 상태와 제어 흐름을 명시하는 실행 프레임워크다. LangChain은 필수 의존성이 아니다. 법률 지식이나 정확도를 제공하지 않는다.
5. [LangGraph persistence](https://docs.langchain.com/oss/python/langgraph/persistence), [checkpointers](https://docs.langchain.com/oss/python/langgraph/checkpointers): 영속 체크포인터가 재시작 복구에 필요하다. 메모리 저장소는 재시작하면 사라진다. 완료가 저장되지 않은 외부 호출까지 정확히 한 번 수행해 주는 기능으로 해석하지 않는다.

## 코드에서 확인한 기준선

- `ai/app/lawapi.py`: `search_prec`, `search_admrul`의 body는 목록 메타데이터다.
- `ai/app/agent/loop.py`: 메시지·근거가 요청 메모리에 있고 timeout은 근거 부족으로 반환한다. 인용 교정은 한 번이다.
- `ai/app/review_chat.py`: 유효하지 않은 인용만 지우고 유효한 인용이 남으면 답변한다. Tools 생성에 검토 법령의 MST를 넘기지 않는다.
- `backend/src/LexWatch.Api/Workflow/Steps/AnalyzeStep.cs`: AI 응답 뒤 새 근거와 도구 호출을 저장한다. 입력 검색은 매 시도 수행한다.
- `backend/src/LexWatch.Api/Runs/RunEndpoints.cs`: 관리자 retry가 새 StepRun ID를 만든다. 자동 재시도는 같은 StepRun을 사용한다.
- `backend/src/LexWatch.Api/Critic/DraftRecheck.cs`: 승인 직전 모델 3단을 다시 부르지 않는다. 이번에는 이 정책을 바꾸지 않는다.
- `ai/app/providers/llm/base.py`: 응답 usage 필드는 있지만 업무 기록은 전체 공급자 시도의 토큰 사용을 보존하지 않는다.
- 기존 평가: 크리틱 20건, 검색 36질의. 신규 평가에서도 작성자와 실제 모델 실측 여부를 명시한다.

## 아직 검증하지 않은 것

- 실제 OC로 판례·행정규칙 상세를 조회할 수 있는지와 응답 변형.
- LangGraph 추가 후 Render 무료 메모리와 cold start 영향.
- 운영 Supabase에서 전용 스키마와 session advisory lock을 사용할 연결 방식.
- 같은 모델로 생성·검증할 때 실제 법률 초안의 정확도와 보류율.
