# AI 파이프라인 도구 비교표

확인일: 2026-12-12. [전체 조사와 권고](ai-pipeline-2026-12-12.md) · [평가 설계안](ai-pipeline-evaluation-2026-12-12.md)

각 링크는 공식 문서나 공식 저장소다. 제공 기능을 요약하고 현재 LexWatch에 대한 제약과 판단을 붙였다. 후보를 설치하거나 성능을 실측한 결과는 아니다. 라이브러리, 모델, 검색 서버, 관리형 서비스와 실행 프레임워크를 구분해서 읽는다.

**유지**는 현재 구현 유지, **우선 실험**은 다음 비교 후보, **조건부**는 해당 입력·규모·요구가 있을 때 검토, **후순위**는 현재 재구성 비용 대비 근거가 부족함을 뜻한다.

## 1. 수집과 원본 식별

| 후보 / 종류 | 맡는 일 | 제약과 LexWatch 연결점 | 판단 |
|---|---|---|---|
| [법제처 OPEN API](https://open.law.go.kr/LSO/openApi/guideList.do) / 국내 데이터 API | 구조화 법령·연혁·조항호목·관련 자료 제공 | 권한·시행일·공포일·자료 ID 확인. 파싱 라이브러리와 대체 관계가 아님 | 유지 |
| [Beautiful Soup](https://www.crummy.com/software/BeautifulSoup/bs4/doc/) / 라이브러리 | HTML/XML 트리 선택·추출 | 구조가 알려진 페이지에 적합. 본문 구분·수집 재시도·출처 관리는 별도 | 조건부 |
| [Trafilatura](https://trafilatura.readthedocs.io/en/latest/) / 라이브러리 | 웹 본문·메타데이터·반복 요소 분리 | 공지·해설 등 HTML 후보. 법률 표·서식이 제거되는지 원문 대조 | 조건부 |
| [Jina Reader](https://docs.jina.ai/api.md) / API | 웹·PDF를 읽기 쉬운 문서로 변환 | 공개 웹 확장 후보. 원문 위치·버전 보관과 외부 전송 조건 별도 | 조건부 |

원본은 URL뿐 아니라 자료 ID, 조회 조건, 수집 시각과 원본 해시로 재현할 수 있어야 한다. 완전 일치 중복과 근접 중복을 나누고, 같은 본문인 서로 다른 시점·출처를 무조건 합치지 않는다. 특정 도구보다 데이터 계약을 먼저 정할 부분이다.

## 2. PDF, OCR, 표와 한글 문서

| 후보 / 종류 | 핵심 기능 | 제약과 적용 조건 | 판단 |
|---|---|---|---|
| [Docling](https://docling-project.github.io/docling/) / 문서 라이브러리 | 문서 구조·OCR·표·읽기 순서와 chunking 연결 | 모델 다운로드·메모리·한국어 별표 실측. 사용자 요청 API와 분리된 전처리 후보 | 우선 실험: PDF 확장 시 |
| [Unstructured](https://docs.unstructured.io/open-source/core-functionality/partitioning) / 문서 라이브러리 | 형식별 partition, 제목·표 등 element 생성 | 전략별 의존성과 결과가 다름. OSS와 관리형 서비스 구분 | 조건부 |
| [PyMuPDF](https://github.com/pymupdf/PyMuPDF) / 문서 엔진 | PDF 텍스트·좌표·렌더링·레이아웃 처리 | AGPL·상용/Office 조건 구분. 모든 형식의 조건이 같지는 않음 | 조건부 |
| [pdfplumber](https://github.com/jsvine/pdfplumber) / 라이브러리 | 글자·선·좌표 기반 텍스트·표 추출 | 디지털 PDF 비교 기준선. 자체 OCR 모델이 아니므로 스캔은 별도 처리 | 조건부 |
| [MinerU](https://github.com/opendatalab/MinerU) / 문서 도구 | 복잡한 문서를 Markdown·JSON으로 변환 | 추론 자원 측정, 현재 LICENSE의 추가 조건 확인, 버전 고정 | 조건부 |
| [PaddleOCR](https://www.paddleocr.ai/latest/en/index.html) / OCR 프레임워크 | 문자 인식·문서 구조 분석 | 파이프라인별 지원 언어·자원 확인. 한국어 조문 번호·표 수치를 직접 평가 | 조건부 |
| [Upstage Document Parse](https://console.upstage.ai/docs/capabilities/parse/document-parsing) / 국내 API | 읽기 순서를 반영한 문단·표 등의 구조화 | 페이지 비용·한도·보관 정책. 동일 한국어 PDF로 Docling과 비교 | 우선 실험: PDF 확장 시 |
| [CLOVA OCR](https://guide.ncloud-docs.com/docs/clovaocr-overview) / 국내 API | 문서·이미지의 텍스트와 영역 추출 | API 유형·형식 확인. OCR 출력이 문서 구조 복원 전체를 의미하지 않음 | 조건부 |
| [pyhwp](https://github.com/mete0r/pyhwp) / HWP v5 파서 | 바이너리 HWP 내부 분석과 변환 | AGPL 표시, README의 오래된 Python 지원 범위. 현 Python 3.12 호환 미확인 | 조건부: 격리 검증 |
| [한컴 OWPML 모델](https://github.com/hancom-io/hwpx-owpml-model) / HWPX 형식 모델 | HWPX/OWPML 처리 모델 | 즉시 적용하는 Python RAG 파서가 아님. 본문·표·각주·순서 어댑터 필요 | 조건부 |
| [NVIDIA NeMo Retriever](https://github.com/NVIDIA/NeMo-Retriever) / 서비스 구성 | 텍스트·표·차트·이미지와 메타데이터 추출 | NIM·모델·가속기 조건과 서비스 운영 증가. 현재 경량 배포에 직접 추가하기 어려움 | 후순위 |

HWP와 HWPX는 다른 형식이다. PDF 변환을 거쳤다면 원문과 변환 결과의 페이지·섹션 대응도 필요하다. OCR CER 외에 법령명·조문 번호·부정 표현·시행일·금액·비율과 표 행·열을 따로 검사한다.

## 3. 정규화, 한국어 분석과 청킹

| 후보 / 종류 | 제공 기능 | 비교할 점과 연결 비용 | 판단 |
|---|---|---|---|
| 기존 ArticleChunker / .NET 코드 | 조문·항·줄·문장 경계와 근거 계보 | 구조화 조문에 맞춤. 1,200자는 토큰 한도가 아니며 offset·표 구조 보완 후보 | 유지 |
| [Kiwi / kiwipiepy](https://github.com/bab2min/kiwipiepy) / 한국어 분석 | 형태소·문장 분석과 사용자 사전 | 바이그램 대비 복합명사·조사·숫자 검색 비교. .NET↔Python 계약·로딩 비용. 현재 Apache-2.0 표시 | 우선 실험 |
| [Nori](https://www.elastic.co/docs/reference/elasticsearch/plugins/analysis-nori) / 엔진 플러그인 | Lucene 기반 한국어 형태소 분석 | Elasticsearch 노드 설치·버전 일치 필요. 단독 Python 라이브러리와 다름 | 조건부: 엔진 도입 시 |
| [Hugging Face Tokenizers](https://huggingface.co/docs/tokenizers/index) / 라이브러리 | 모델 tokenizer 기반 encode/decode | 모델 토큰 예산·절단 감지. 검색용 형태소 토큰과 구분 | 우선 실험 |
| [LangChain text splitters](https://reference.langchain.com/python/langchain-text-splitters) / 분할 라이브러리 | 문자·재귀·Markdown·모델 토큰 분할 | 일반 문서 기준선. 조문·예외·별표 보존은 별도 계약. 전체 agent 전환 불필요 | 조건부 |
| [Docling HybridChunker](https://docling-project.github.io/docling/concepts/chunking/) / 구조 분할기 | 계층 구조에 token budget 적용, 문맥 보강 | 실제 embedding tokenizer 지정. 기존 XML에는 어댑터 검토 | 우선 실험: 복합 문서 |
| [Chonkie](https://github.com/feyninc/chonkie) / ingestion 라이브러리 | 여러 청크 전략과 전처리 구성 | semantic 전략의 추가 추론·경계 변동·역추적 비용 측정 | 조건부 |
| [LlamaIndex ingestion](https://developers.llamaindex.ai/python/framework/module_guides/loading/ingestion_pipeline/) / 프레임워크 | 변환·캐시·문서 관리·vector store 연결 | 소스 증가 때 유용. 기존 .NET 색인과 책임 중복, connector 의존성 확인 | 조건부 |

원문을 덮어쓰지 않고 검색용 공백·유니코드 정리본을 분리한다. 원문 줄·페이지·문자 위치를 연결하고 부정 표현·단위·조문 참조를 보존한다. 생성형 요약을 원문으로 취급하지 않는다.

## 4. 임베딩 모델과 추론 도구

| 후보 / 종류 | 특징 | 실제 적용 조건 | 판단 |
|---|---|---|---|
| [BGE-M3 / FlagEmbedding](https://github.com/FlagOpen/FlagEmbedding) / 모델·라이브러리 | 다국어 dense·sparse·multi-vector | 현재 API가 각 표현을 제공하는지 별도 확인. 현 코드는 dense만 소비 | 유지 + 기준선 |
| [Cloudflare BGE-M3](https://developers.cloudflare.com/workers-ai/models/bge-m3/) / API | 호스팅 embedding | 현 공급자 경로. 배치·한도·모델 ID·실패 표시 확인 | 유지 |
| [KURE-v1](https://huggingface.co/nlpai-lab/KURE-v1) / 국내 dense 모델 | 한국어 학습 BGE-M3 기반 1024차원 | 새 공간으로 전체 재색인, 모델 revision 고정. 일반 순위를 법률 품질로 대입하지 않음 | 우선 실험 |
| [KURE-v2](https://huggingface.co/nlpai-lab/KURE-v2) / 국내 late-interaction 모델 | ColBERT 계열 multi-vector, PyLate 예시 | vector(1024) 하나로 교체 불가. 토큰 벡터와 점수 경로 필요 | 조건부 |
| [multilingual-e5-large](https://huggingface.co/intfloat/multilingual-e5-large) / 다국어 모델 | query/passage 접두 기반 dense | 입력 규칙·길이·정규화 준수, 독립 재색인 | 조건부 |
| [Solar Embedding 2](https://console.upstage.ai/docs/capabilities/embed) / 국내 API | query/passage 분리, 1024차원 | 신규 통합 권장 모델. Embedding 1은 2026-12-31 UTC 종료 예정으로 문서에 표시 | 우선 실험 |
| [Jina Embeddings](https://docs.jina.ai/api.md) / API | 검색용 embedding API와 다양한 입력 | 모델별 규칙·차원·비용·보관 확인. 특정 모델이 기존 색인과 호환된다고 가정하지 않음 | 조건부 |
| [Sentence Transformers](https://sbert.net/docs/sentence_transformer/usage/usage.html) / 라이브러리 | bi-encoder 인코딩과 모델 활용 | 오프라인 공통 실행기. 모델 다운로드·메모리·개별 라이선스 별도 | 우선 실험: 평가 환경 |
| [FastEmbed](https://github.com/qdrant/fastembed) / 추론 라이브러리 | 경량 embedding 실행 | CPU·ONNX 경로 비교. 지원 모델·연산·메모리 확인 | 조건부 |
| [TEI](https://huggingface.co/docs/text-embeddings-inference/index) / 추론 서버 | embedding 모델 serving | 지원 모델·하드웨어·배치·동시성 확인, 상시 서버 비용 | 조건부 |

같은 1024차원도 다른 임베딩 공간이다. 모델 교체 시 청크·질의·캐시를 함께 바꾼다. KURE-v2의 다중 벡터는 v1의 단일 dense와 다른 실험군이다.

## 5. 색인과 검색 저장소

| 후보 / 종류 | 강점 | 추가 비용·도입 조건 | 판단 |
|---|---|---|---|
| [PostgreSQL + pgvector](https://github.com/pgvector/pgvector) / DB 확장 | 관계 데이터·벡터·필터 통합, 정확 검색·ANN | 기존 DB 활용. 자체 BM25 SQL의 규모별 비용은 실측 필요 | 유지 |
| [OpenSearch](https://docs.opensearch.org/latest/vector-search/ai-search/hybrid-search/index/) / 검색엔진 | 어휘·벡터, 점수 정규화와 RRF | 별도 클러스터·동기화·권한·백업. 다량 공용 코퍼스와 검색 DSL 요구 시 | 조건부 |
| [Elasticsearch + Nori](https://www.elastic.co/docs/reference/elasticsearch/plugins/analysis-nori) / 검색엔진 | 어휘 검색과 한국어 분석 | 배포판·플러그인·기능별 조건 확인. 조직의 기존 운영 역량도 고려 | 조건부 |
| [Qdrant](https://qdrant.tech/documentation/search/hybrid-queries/) / 검색 DB | dense·sparse·다단계 검색과 결합 | 원문 DB와 동기화, 필터·삭제 검증. 벡터 중심 병목이 있을 때 | 조건부 |
| [Weaviate](https://docs.weaviate.io/weaviate/search/hybrid) / 검색 DB | BM25F·vector hybrid와 필터 | 별도 서버·schema·SDK 운영. 문서 객체 중심 검색 후보 | 조건부 |
| [Milvus](https://milvus.io/docs/multi-vector-search.md) / 벡터 DB | 다중 벡터 검색과 결합 | 배포 방식·운영·용량 계획. 실제 규모·처리량 병목에 맞춰 검토 | 조건부 |
| [Vespa](https://github.com/vespa-engine/vespa) / 검색·랭킹 플랫폼 | 검색과 복잡한 랭킹 구성 | schema·표현식·운영 학습. 통합 검색·추천 규모가 필요할 때 | 후순위 |
| [FAISS](https://github.com/facebookresearch/faiss) / 검색 라이브러리 | 로컬 dense 검색과 인덱스 | DB가 아니므로 권한·메타데이터·삭제·동기화 별도. 오프라인 ANN 비교용 | 조건부: 실험 |
| [Chroma](https://docs.trychroma.com/docs/overview/introduction) / 검색 DB | 문서·벡터·메타데이터 관리 | 현재 문서는 dense·sparse·hybrid도 설명. 오래된 기능표를 재사용하지 않음 | 조건부 |
| [Pinecone](https://docs.pinecone.io/guides/search/hybrid-search) / 관리형 검색 | vector·sparse·hybrid | 외부 전송·사용량 과금·데이터 이전. 운영 부담을 줄일 필요가 클 때 | 조건부 |
| [Foundry IQ / Azure AI Search](https://learn.microsoft.com/en-us/azure/search/hybrid-search-overview) / 관리형 검색 | full-text·vector 병렬 검색과 RRF | 클라우드 비용·필터·데이터 경계. Azure 기반 조직의 대안 | 조건부 |
| [Bedrock Knowledge Bases](https://docs.aws.amazon.com/bedrock/latest/userguide/knowledge-base.html) / 관리형 RAG | 수집·검색·생성 연결과 관리형 구성 | 저장소·모델·리전·권한 선택 필요. AWS 기반 운영 단순화 대안 | 조건부 |
| [BM25S](https://github.com/xhluca/bm25s) / 검색 라이브러리 | 로컬 BM25와 sparse 구현 | .NET SQL과 tokenizer·정규화 차이 검증. 오프라인 lexical 기준선 | 조건부: 실험 |

문서 수만으로 DB를 고르지 않는다. 필터 후 후보 수, 갱신 빈도, 동시성, P95 지연, 메모리, 복구와 삭제 전파를 측정한다. ANN recall과 정답 조문 Recall은 다른 지표다.

## 6. 검색 개선과 재순위

| 후보 / 종류 | 역할 | 실패 조건·연결 비용 | 판단 |
|---|---|---|---|
| 현재 RRF / 순위 결합 | BM25·dense의 순위 합산 | 기존 결과에서 Dense Recall보다 낮음. 가중 결합과 독립 비교 | 유지 + 재평가 |
| [BGE reranker v2-m3](https://huggingface.co/BAAI/bge-reranker-v2-m3) / 모델 | query-document 쌍 재채점 | 초기 검색에 없는 정답은 복구 불가. 자원·지연·길이 제한 측정 | 우선 실험 |
| [CrossEncoder](https://sbert.net/examples/cross_encoder/applications/README.html) / 라이브러리 | 쌍 점수 기반 reranker 실행 | embedding 생성기와 구분. 모든 문서를 매번 재채점하지 않음 | 우선 실험: 실행기 |
| [Cohere Rerank](https://docs.cohere.com/docs/rerank-overview) / API | 후보 목록을 관련성 순서로 재정렬 | 동일 후보군으로 비교. 전송 본문·모델·비용·한도 확인 | 우선 실험 |
| [Jina Rerank](https://docs.jina.ai/api.md) / API | query와 후보의 재순위 | 모델별 입력 제한·지연·비용 확인 | 우선 실험 |
| [Contextual Retrieval](https://www.anthropic.com/research/contextual-retrieval) / 패턴 | 청크에 문서 맥락 보강 | 법령명·시행일의 결정적 보강부터. 생성 맥락은 원문과 분리 | 조건부 |
| [Neo4j GraphRAG](https://neo4j.com/docs/neo4j-graphrag-python/current/) / 라이브러리+DB | 그래프 구축·관계 검색 | 위임·참조 탐색 후보. 관계 오류·적용 시점·DB 운영 검증 | 조건부 |
| [Microsoft GraphRAG](https://github.com/microsoft/graphrag) / 방법·코드 | 그래프 기반 문맥 구성 | README도 색인 비용 경고. 현재 조문 검색에 필수는 아님 | 후순위 |

질의 재작성·HyDE·다중 질의는 실패 유형이 확인된 뒤 비교한다. 정확한 법령명·조문·기준일을 보존하고, LLM 생성 질의를 정답·원문과 구분한다. 추가 호출도 총 예산에 포함한다.

## 7. RAG와 에이전트 프레임워크

| 후보 / 층 | 주 역할 | 현재 구성과의 관계·전환 비용 | 판단 |
|---|---|---|---|
| [LangChain](https://docs.langchain.com/oss/python/langchain/retrieval) / 통합 구성 | 모델·도구·loader·retriever 연결 | Deep Agents 의존 계층에 관련. 일부 모듈 사용과 전체 색인 재작성은 구분 | 유지 범위 확인 |
| [LangGraph](https://docs.langchain.com/oss/python/langgraph/overview) / runtime | 상태·전이·영속 실행·중단·재개 | 현재 복구 기반. 외부 부작용의 멱등성은 별도 계약 | 유지 |
| [Deep Agents](https://docs.langchain.com/oss/python/deepagents/overview) / harness | 계획·위임·파일 문맥·기억 | 현재 제한된 조사에 도입. 도구·깊이·공유 예산·직렬화 경계 유지 | 유지 |
| [LlamaIndex](https://developers.llamaindex.ai/python/framework/module_guides/loading/ingestion_pipeline/) / 데이터·RAG 프레임워크 | 수집·node·index·retrieval·workflow | 수집층 확장 후보. .NET 색인·agent 상태와 책임 중복 주의 | 조건부 |
| [Haystack](https://docs.haystack.deepset.ai/docs/pipelines) / pipeline 프레임워크 | component 기반 색인·검색·분기 | 검색 실험 구성 대안. 기존 workflow와 LangGraph를 또 감싸는 비용 | 조건부 |
| [Pydantic AI](https://pydantic.dev/docs/ai/overview/) / agent 프레임워크 | 타입 중심 출력·도구·공급자 | 작은 새 서비스 대안. 현재 복구·예산 이전의 실익 입증 필요 | 후순위: 교체 |
| [OpenAI Agents SDK](https://github.com/openai/openai-agents-python) / SDK | 도구·handoff·guardrail·trace | 실행 대안. 공급자와 자체 복구 계약 검증 필요. 특정 공급자만 가능하다고 단정하지 않음 | 후순위: 교체 |
| [Microsoft Agent Framework](https://learn.microsoft.com/en-us/agent-framework/overview/) / 프레임워크 | agent와 workflow, 공급자·도구 통합 | .NET 중심 대안. Semantic Kernel·AutoGen의 과거 소개를 현재 상태로 대신하지 않음 | 조건부 |
| [CrewAI](https://docs.crewai.com/en/introduction) / 다중 agent·flow | 역할·작업 중심 협업 | 신규 역할 분담 기능 후보. agent 수와 법률 품질 향상은 별개 | 후순위 |
| [Dify](https://docs.dify.ai/en/home) / 앱 플랫폼 | 지식저장소·workflow·agent·UI | 별도 시제품 후보. 기존 웹·권한·감사 이전과 에디션별 조건 | 조건부 |
| [RAGFlow](https://github.com/infiniflow/ragflow) / RAG 플랫폼 | 문서 처리·검색·문맥 서비스 | 현재 README 권장 시작 자원 4코어·16GB·50GB. 현 경량 서비스에 바로 추가할 구성 아님 | 후순위 |
| [DSPy](https://github.com/stanfordnlp/dspy) / 최적화 프레임워크 | 모듈·지표 기반 LM 프로그램 최적화 | 분리된 학습·개발·보류셋과 예산 선행. 실행 runtime의 직접 대체가 아님 | 조건부: 평가 정착 후 |

LangChain, LangGraph와 Deep Agents는 세 종류의 AI 모델이 아니다. 통합 구성, 상태 실행, 계획·위임 하네스의 역할을 나눠 이해한다. 검색 저장소와 생성 모델은 따로 선택한다.

## 8. 평가와 benchmark

| 후보 / 종류 | 잘 맞는 평가 | 요구·한계 | 판단 |
|---|---|---|---|
| [ir-measures](https://ir-measur.es/en/latest/) / 지표 라이브러리 | Recall·nDCG·MRR 등 IR 평가 | qrels와 run 필요. 기존 .NET 결과 export·교차 확인. 답변 품질은 별도 | 우선 실험 |
| [pytrec_eval](https://github.com/terrierteam/pytrec_eval) / binding | 표준 검색 지표 | 직접 또는 ir-measures 기반으로 사용. 독립적인 두 품질 증거로 이중 계산하지 않음 | 조건부 |
| [MTEB](https://github.com/embeddings-benchmark/mteb) / benchmark 도구 | 과제·언어별 embedding 평가 | 후보 선별용. 평균 순위를 한국 법률 품질로 대입하지 않음 | 보완 자료 |
| [Ragas](https://docs.ragas.io/en/stable/concepts/metrics/available_metrics/) / 평가 라이브러리 | context precision/recall·faithfulness·답변·도구 | 지표별 reference·context·judge 요구가 다름. 모든 지표가 정답 없이 동작하지 않음 | 우선 실험: 한 개 선택 |
| [DeepEval](https://deepeval.com/docs/getting-started) / 평가 프레임워크 | test case·agent trajectory·CI | 지표별 입력·judge 요구. Ragas와 중복 설치보다 기존 pytest·JSONL 연결 비교 | 우선 실험: 한 개 선택 |
| [Promptfoo](https://www.promptfoo.dev/docs/intro/) / 평가·보안 도구 | prompt·provider 조합·회귀·red team | 정책 우회·인용·유출 시나리오. 검색 DB 평가와 별도 | 조건부 |
| [TruLens](https://www.trulens.org/) / eval·trace | grounding·관련성·agent 관측 | 다른 eval·trace 도구와 역할 중복을 줄여 선택 | 조건부 |
| [Giskard](https://docs.giskard.ai/) / 평가·red team | 환각·누락·주입·정보 노출 탐색 | Hub와 OSS 기능 구분. 한국 법률 정답은 별도 | 조건부 |
| [AutoRAG legacy](https://github.com/Marker-Inc-Korea/AutoRAG/tree/main/legacy) / 국내 최적화 | parsing·chunking·retrieval 조합 탐색 | 자체 평가 자료·설정 필요. 유지보수 모드와 .NET 어댑터 비용 확인 | 조건부 |
| [KBL](https://aclanthology.org/2024.findings-emnlp.319/) / 국내 benchmark | 한국 법률 이해 과제 | 시험형 과제와 개정 초안의 근거 적합성은 다름 | 보완 자료 |
| [Ko-LongRAG](https://aclanthology.org/2025.findings-emnlp.938/) / 국내 benchmark | 한국어 긴 문맥 RAG | 서비스 법령·시점·질의 분포와 차이 | 보완 자료 |
| [MLflow GenAI](https://mlflow.org/docs/latest/genai/) / 플랫폼 | 실험·trace·평가·prompt 관리 | 기존 MLflow 운영 조직에 유리. 신규 플랫폼 중복 주의 | 조건부 |

## 9. 관측, 보호와 모델 서비스

| 후보 / 종류 | 제공 기능 | 확인할 경계 | 판단 |
|---|---|---|---|
| [OpenTelemetry GenAI](https://github.com/open-telemetry/semantic-conventions-genai) / 관측 규약 | AI 호출·agent 관측의 공통 표현 | 규약 maturity·버전, 기존 .NET trace 유지. 옛 문서 경로는 이동됨 | 유지 + 확장 검토 |
| [Langfuse](https://langfuse.com/docs) / 관측·평가 | 모델·검색·도구 trace와 비용·평가·prompt 연결 | cloud/self-host·내용 수집·보존·삭제·샘플링 | 우선 실험: 한 개 선택 |
| [Phoenix](https://arize.com/docs/phoenix) / 관측·평가 | trace·실험·주석·실패 dataset 연결 | exporter·OpenInference·마스크·실제 저장 범위 | 우선 실험: 한 개 선택 |
| [LangSmith](https://docs.langchain.com/langsmith/evaluation) / 관측·평가 서비스 | offline·online evaluation, datasets·실험 | 비용·외부 전송·현재 LangGraph 연결. SDK 의존성만으로 사용 중이라 하지 않음 | 조건부 |
| [Presidio](https://presidio.dataprivacystack.org/) / 비식별화 | recognizer·anonymizer 구성 | 한국어 이름·주민번호·주소의 오탐·누락 검사. 기존 차단 대체 아님 | 조건부 |
| [NeMo Guardrails](https://docs.nvidia.com/nemo/guardrails/about-nemo-guardrails-library/overview) / 라이브러리 | 입력·출력·도구·검색 관련 규칙·모델 검사 | 앱의 실제 권한 검사 유지, 추가 지연·잘못된 차단 측정 | 조건부 |
| [Upstage Groundedness Check](https://console.upstage.ai/api/groundedness-checking) / 국내 judge API | context에 대한 답변 grounding 검사 | context 자체의 진실·최신성과 별개. 현재 계정 제공·한국어 보정 미확인 | 조건부 |
| [LiteLLM](https://docs.litellm.ai/docs/) / SDK·gateway | 여러 공급자 라우팅·관리 | 기존 adapter·retry·예산 중복. fallback으로 근거 부족을 숨기지 않음 | 조건부 |
| [vLLM](https://docs.vllm.ai/en/latest/) / 추론 서버 | 자체 모델 serving | GPU·가중치·비용·도구 호환. 색인 DB·RAG 실행기와 다름 | 후순위 |

메일·OAuth token·원문 고객자료를 신규 trace나 실험에 넣지 않는다. 공개 법령과 가상 입력으로 먼저 검증한다.

## 10. 배치와 장기 실행

| 후보 / 층 | 맡는 일 | 기존 구성과의 관계 | 판단 |
|---|---|---|---|
| 기존 .NET workflow + LangGraph / runtime | 업무 단계·재시도·분석 상태 복구 | 업무와 agent 내부 책임 유지 | 유지 |
| [Dagster](https://dagster.io/docs) / 데이터 orchestration | asset·계보·분할·backfill·일정 | 대량 수집·변환·재임베딩이 별도 업무가 될 때 | 조건부 |
| [Prefect](https://www.prefect.io/docs/v3/get-started) / Python workflow | 함수 중심 상태·재시도·일정 | 전처리 잡 대안. 기존 스케줄러와 중복 주의 | 조건부 |
| [Temporal](https://docs.temporal.io/) / durable workflow | 긴 업무 흐름과 장애 후 실행 지속 | 기존 업무 엔진 교체·확장 설계 필요 | 후순위 |

대량 OCR·재임베딩은 별도 작업으로 분리해 검토한다. 새 색인을 완성·검증한 뒤 전환하고 이전 세대로 복귀할 수 있는 계약이 먼저다. chunk·벡터·캐시·trace의 삭제·만료 전파도 확인한다.

## 11. 비용과 라이선스

월 비용은 산정하지 않았다. 문서·페이지·토큰·QPS·리전·보존 기간이 필요하다. 실험에서는 **최초 색인, 변경분 재색인, query embedding, rerank, agent 전체 호출, judge, 저장·관측**을 나눠 기록한다.

코드·모델·사전·데이터·API 조건을 별도로 확인한다. 눈에 띄는 항목은 [Docling MIT](https://github.com/docling-project/docling/blob/main/LICENSE), [Kiwi Python Apache-2.0 표시](https://github.com/bab2min/kiwipiepy), [PyMuPDF AGPL/상용 구분](https://github.com/pymupdf/PyMuPDF), [pyhwp AGPL](https://github.com/mete0r/pyhwp), [MinerU 추가 조건](https://github.com/opendatalab/MinerU/blob/master/LICENSE.md)이다. 전체 도구의 배포 조건 검토를 완료했다는 뜻은 아니다.

## 12. 최소 조합 권고

1. **.NET + PostgreSQL/pgvector + 현 embedding + Deep Agents/LangGraph**를 기준선으로 유지한다.
2. 기존 검색을 qrels/run으로 export하고 **ir-measures**와 지표를 대조하는 설계를 먼저 한다.
3. **Ragas 또는 DeepEval 하나**, **Langfuse 또는 Phoenix 하나**를 비교 선정한다.
4. **현 tokenizer vs Kiwi**, **Dense/RRF/가중 결합**, **reranker 유무** 순으로 원인을 나눠 비교한다.
5. PDF가 수집 범위가 되면 **Docling vs Upstage**를 같은 한국어 자료로 평가한다. 공식 XML 경로는 유지한다.

설치·채택 완료 목록이 아니라 후속 검토 대상을 줄인 권고다. 현재 역할이 겹치는 도구를 모두 도입하는 방식은 제안하지 않는다.
