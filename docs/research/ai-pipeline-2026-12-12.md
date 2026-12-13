# LexWatch AI 파이프라인 국내외 레퍼런스 조사

조사일: 2026-12-12(KST). 코드 기준: `bfce846`.

수집부터 전처리, 색인, 검색, 에이전트, 평가와 운영까지 이어지는 기술 선택 자료다. 공식 문서, 공개 연구와 서비스 개발 사례를 확인하고 현재 코드와 비교했다. **조사와 권고이며, 신규 라이브러리 설치나 운영 구성 변경 결과가 아니다.** Gmail 활성화 작업과 별개다.

![기술 로고를 넣은 LexWatch 개선안 3D 전체 흐름도. 수집·전처리·구조 청킹·임베딩·색인·검색과 재순위·AI 조사·검증과 승인을 연결하고 평가와 관측의 개선 순환을 표시한다. 청록은 기존 기반, 주황은 도입 후보다.](../images/ai-pipeline-improved-3d-2026-12-12.png)

[3D 그림 확대](../images/ai-pipeline-improved-3d-2026-12-12.png) · [제작 방식과 프롬프트](../diagrams/ai-pipeline-improved-3d-2026-12-12.md)

- [단계별 라이브러리·모델·프레임워크 비교](ai-pipeline-library-matrix-2026-12-12.md)
- [평가 데이터와 비교 실험 설계안](ai-pipeline-evaluation-2026-12-12.md)
- [그림의 후보 기술 9개 전체 연동 가능성](ai-pipeline-all-candidates-2026-12-12.md)
- 기존 자료: [하이브리드 검색 명세](../features/hybrid-rag/spec.md), [에이전트 신뢰성 조사](../features/agent-reliability/research.md), [Deep Agents 조사](../features/deep-agents/research.md)

## 1. 권고

다음 개선 순서는 **평가셋 확장 → 법령 시점과 원문 위치 보존 → 검색·재순위 비교 → 실행 관측 강화**가 적합하다. 현재 조문 검색과 영속 에이전트가 있으므로 각 단계의 실패를 확인하고 도구를 선택한다.

| 단계 | 유지할 부분 | 우선 검토할 개선 | 이유 |
|---|---|---|---|
| 수집 | 법제처 구조화 API와 근거 ID | 개정본·시행일·수집 시점 분리 | 같은 본문도 적용 시점이 다르면 다른 근거다 |
| 전처리 | 조문·항 경계 청킹 | 원문 위치, 부모 조문, 토큰 한도, 버전 | 인용 검증과 부분 재색인의 기반이다 |
| 한국어 검색 | 어절+바이그램 기준선 | Kiwi 또는 Nori와 법률 용어 사전 비교 | 형태소 분석이 현재 방식보다 좋은지 측정해야 한다 |
| 임베딩 | Cloudflare BGE-M3와 모델 구분 | KURE-v1, Solar Embedding 2 등 비교 | 한국어 일반 benchmark 순위로 법령 품질을 확정할 수 없다 |
| 색인 | PostgreSQL + pgvector | 규모별 지연 측정, 필요 시 ANN·전용 엔진 | 저장소 교체의 필요성이 아직 입증되지 않았다 |
| 검색 | BM25 / Dense / Hybrid | RRF와 가중 결합, 상위 후보 재순위 | 기존 결과에서도 지표별 승자가 다르다 |
| 에이전트 | Deep Agents + LangGraph | 도구별 근거 적합성·복구·비용 평가 | 실행 프레임워크와 법률 품질을 별도로 평가한다 |
| 평가 | 계약 검사와 기존 검색 결과 | ir-measures + Ragas 또는 DeepEval + 사람 | 검색·근거 충실성·업무 적합성을 분리한다 |
| 관측 | OpenTelemetry와 W3C trace ID | Langfuse 또는 Phoenix 한 곳으로 실험 연계 | 운영 실패를 다음 평가셋으로 연결한다 |

이 순서는 LexWatch 적합성에 대한 판단이다. 도구 기능의 출처와 제약은 [비교표](ai-pipeline-library-matrix-2026-12-12.md)에 연결했다. 도입 확정이나 성능 보장이 아니다.

## 2. 코드에서 확인한 기준선

| 영역 | 확인 내용 | 근거 |
|---|---|---|
| 조문 분할 | `law` 근거만 색인. 본문 1,200자 기준, 항 → 줄 → 문장 → 길이 순 분할. 각 청크에 제목 추가 | [ArticleIndexer](../../backend/src/LexWatch.Api/Retrieval/ArticleIndexer.cs), [ArticleChunker](../../backend/src/LexWatch.Api/Retrieval/ArticleChunker.cs) |
| 한국어 분석 | 형태소 분석기가 아니라 정규식 어절과 한글 포함 어절의 2글자 바이그램 | [KoreanTokenizer](../../backend/src/LexWatch.Api/Retrieval/KoreanTokenizer.cs) |
| 검색 | `RunId` 안에서 BM25 상위 50과 dense 상위 50을 RRF(k=60)로 결합. 근거별 첫 청크를 대표로 반환 | [HybridSearch](../../backend/src/LexWatch.Api/Retrieval/HybridSearch.cs) |
| 벡터 | 청크는 `vector(1024)`. 질의와 색인의 모델 ID가 같을 때 dense 사용 | [DB 설정](../../backend/src/LexWatch.Api/Data/LexWatchDb.cs), [검색](../../backend/src/LexWatch.Api/Retrieval/HybridSearch.cs) |
| 임베딩·재순위 | Cloudflare BGE-M3 연결. 해당 공급자의 `rerank`는 lexical BM25에 위임 | [cloudflare.py](../../ai/app/rag/cloudflare.py) |
| 실행 | `langgraph==1.2.25`, PostgreSQL checkpoint `3.2.1`, `deepagents==0.7.46` 직접 고정 | [pyproject.toml](../../ai/pyproject.toml), [운영 검증](../features/deep-agents/reviews/2026-12-09-production-activation-v2.md) |
| 관측 | .NET OpenTelemetry 콘솔 exporter, Python traceparent·로그 연계. LLM 평가 플랫폼 통합을 확인한 것은 아님 | [Telemetry](../../backend/src/LexWatch.Api/Observability/Telemetry.cs), [tracing.py](../../ai/app/tracing.py) |
| 검색 평가 | 녹화 법령 3개, 작성자 질의 36개, 저장된 BGE-M3 임베딩. 운영과 같은 색인·검색 함수 | [평가 코드](../../backend/tests/LexWatch.Tests/RetrievalEvalTests.cs), [결과](../../eval/results/retrieval_bge-m3_2026-11-22.json) |

pgvector를 쓴다고 HNSW가 이미 운영 중인 것은 아니다. 읽은 검색 코드와 청크 생성 migration에는 HNSW/IVFFlat 생성이 없다. 운영 DB의 별도 수동 DDL은 이번 조사에서 확인하지 않았다. 현재 AI 의존성에 PDF OCR이나 로컬 임베딩 모델이 직접 포함됐다고도 보지 않는다.

### 기존 수치가 보여주는 차이

아래는 **2026-11-22 저장 결과**이며 이번 재실행 결과가 아니다. 정답 단위는 청크가 아니라 조문 근거다.

| 검색 방식 | Recall@5 | Recall@10 | MRR |
|---|---:|---:|---:|
| BM25 | 0.7917 | 0.8611 | 0.7411 |
| Dense / BGE-M3 | **0.9583** | **0.9861** | 0.9074 |
| Hybrid / RRF | 0.9167 | 0.9583 | **0.9191** |

Hybrid는 BM25 대비 11질의에서 이기고 1질의에서 졌다. 그러나 Dense보다 Recall이 높지 않다. “하이브리드가 항상 최선”이라는 결론은 낼 수 없다. 작은 작성자 데이터셋이므로 실제 질의, 다른 법령, 시점 혼동 사례를 추가해야 한다. [질의별 결과](../../eval/results/retrieval_bge-m3_2026-11-22.json)

## 3. 전체 흐름과 도구의 위치

**개선 검토용 흐름도**다. 점선 경로와 평가·관측 확장은 제안이며 현재 배포 구조가 아니다.

```mermaid
flowchart TD
    A[법제처 XML·JSON / 원문 식별자] --> C[원본 보관 / 개정본·시행일 식별]
    B[확장 후보: PDF·HWP·웹] -.-> P[Docling / Upstage / OCR / 형식별 변환]
    P -.-> C
    C --> D[원문과 검색용 정규화 분리 / 중복·품질 검사]
    D --> E[조문·항·표 구조 분할 / 원문 위치]
    E --> F[BM25용 토큰 / 임베딩용 텍스트]
    F --> G[PostgreSQL + pgvector / 버전별 색인]
    Q[질의 + 기준일 + 허용 범위] --> H[필터 / BM25·Dense]
    G --> H
    H --> I[순위 결합]
    I -.-> J[재순위 후보: BGE / Cohere / Jina]
    I --> K[근거 묶음 / 부모 조문 / 인용 ID]
    J -.-> K
    K --> L[Deep Agents 조사 / LangGraph 저장·재개]
    L --> M[인용·시점 검증 / 근거 부족 / 사람 승인]
    N[정답셋 / 법률 검토 / 실패 사례] -.-> O[검색·답변·실행·비용 평가]
    E -.-> O
    H -.-> O
    M -.-> O
    O -.-> R[관측·실험 기록 / 다음 회귀셋]
```

청킹, 임베딩, 검색엔진, 에이전트 프레임워크는 서로 다른 역할이다. LangChain, LlamaIndex와 Haystack으로 여러 층을 연결할 수 있지만 파서·모델·DB와 품질 기준은 따로 선택한다. [LangChain retrieval](https://docs.langchain.com/oss/python/langchain/retrieval), [LlamaIndex ingestion](https://developers.llamaindex.ai/python/framework/module_guides/loading/ingestion_pipeline/), [Haystack pipelines](https://docs.haystack.deepset.ai/docs/pipelines)

## 4. 국내 레퍼런스

| 자료 | 확인한 내용 | LexWatch에 적용할 해석 |
|---|---|---|
| [법제처 OPEN API](https://open.law.go.kr/LSO/openApi/guideList.do) | 현행·연혁 법령, 조항호목과 변경 이력 등의 목록·본문 API | 구조화 조문은 API 구조를 우선 이용. 요청 권한과 실제 응답은 별도 확인 |
| [Upstage Document Parse](https://console.upstage.ai/docs/capabilities/parse/document-parsing) | 문단·표·이미지 등을 읽기 순서에 따라 HTML/Markdown으로 변환 | PDF 확장 시 Docling과 같은 문서로 비교. 한국어 법률 표 품질은 실측 필요 |
| [CLOVA OCR](https://guide.ncloud-docs.com/docs/clovaocr-overview) | 이미지·문서에서 텍스트와 영역 데이터를 추출 | OCR과 문서 구조 복원을 나눠 평가 |
| [Kiwi](https://github.com/bab2min/kiwipiepy) | 한국어 형태소 분석용 Python API | 법률 명칭·조사·숫자·조문 번호의 검색 비교. .NET 연결 비용도 측정 |
| [KURE-v1](https://huggingface.co/nlpai-lab/KURE-v1), [KURE-v2](https://huggingface.co/nlpai-lab/KURE-v2) | v1은 dense, v2는 ColBERT 계열 late interaction | v1은 임베딩 비교 후보. v2는 다중 벡터가 필요해 모델명만 교체할 수 없음 |
| [AutoRAG](https://github.com/Marker-Inc-Korea/AutoRAG), [legacy](https://github.com/Marker-Inc-Korea/AutoRAG/tree/main/legacy) | 현재 2.0은 개인 자료 에이전트. 기존 Python RAG 조합 최적화는 legacy에서 유지보수 | 최적화 도구와 에이전트 제품을 구분하고 legacy 경로를 명시 |
| [카카오페이증권 춘시리 개발기, 2025-01-24](https://tech.kakaopay.com/post/choonsiri/) | Confluence 기반 지식저장소, Bedrock과 Slack봇 통합 경험 | 수집 원천·업무 UI·운영을 함께 설계하는 사례. 당시 모델·리전 설명은 현재 사양과 구분 |
| [NAVER DAN F-Solid RAG 발표자료](https://dan.naver.com/data/deview/session/attach/%5BT6_16_00%5D%20F-Solid%20RAG%E1%84%8B%E1%85%A6%20%E1%84%8E%E1%85%AC%E1%84%8C%E1%85%A5%E1%86%A8%E1%84%92%E1%85%AA%E1%84%83%E1%85%AC%E1%86%AB%20%E1%84%80%E1%85%A5%E1%86%B7%E1%84%89%E1%85%A2%E1%86%A8%E1%84%8B%E1%85%A1%E1%84%8F%E1%85%B5%E1%84%90%E1%85%A6%E1%86%A8%E1%84%8E%E1%85%A7_%E1%84%80%E1%85%B5%E1%86%B7%E1%84%86%E1%85%A7%E1%86%BC%E1%84%85%E1%85%A2_%E1%84%8B%E1%85%B5%E1%84%92%E1%85%A8%E1%84%86%E1%85%B5%E1%86%AB.pdf) | 출처 신뢰도·최신성·다양성, 품질과 시간 비용을 고려하는 검색 옵션 | 법률 질의의 권위·시점·비용을 별도로 기록. 발표 수치를 우리 성능으로 옮기지 않음 |
| [KBL, EMNLP 2024](https://aclanthology.org/2024.findings-emnlp.319/) | 한국 법률 이해 평가 연구 | 평가 축 참고. 시험형 정답률과 개정 초안 품질은 구분 |
| [Ko-LongRAG, EMNLP 2025](https://aclanthology.org/2025.findings-emnlp.938/) | 한국어 긴 문맥 RAG 평가 연구 | 긴 문맥·다중 근거 사례 보완. 시점·인용 검사를 대체하지 않음 |

## 5. 해외 레퍼런스

| 자료 | 참고할 설계 | 적용 시 경계 |
|---|---|---|
| [Docling chunking](https://docling-project.github.io/docling/concepts/chunking/) | 계층 구조와 임베딩 tokenizer 예산, 문맥 보강 | 제목·조문 맥락 보존에 참고. XML을 굳이 PDF로 변환하지 않음 |
| [Anthropic Contextual Retrieval, 2024-09-19](https://www.anthropic.com/research/contextual-retrieval) | 청크에 문서 맥락을 붙여 검색, reranking 결합 | 법령명·조문·시행일의 결정적 보강부터. 생성 맥락은 원문과 분리 |
| [Harvey Agentic Search](https://www.harvey.ai/blog/how-agentic-search-unlocks-legal-research-intelligence) | 여러 법률 자료를 찾아 종합하는 조사 | 목록·본문·인용 검증 분리. 내부 프레임워크나 정확도는 추정하지 않음 |
| [pgvector](https://github.com/pgvector/pgvector) | 정확 검색·ANN, 필터·인덱스 전략 | RunId·모델·시점 필터가 강한 실제 질의로 측정 |
| [OpenSearch hybrid](https://docs.opensearch.org/latest/vector-search/ai-search/hybrid-search/index/) | 키워드·의미 검색의 점수 결합과 RRF | SQL 검색의 대안. 별도 서비스와 한국어 분석 운영까지 비교 |
| [LangGraph](https://docs.langchain.com/oss/python/langgraph/overview), [Deep Agents](https://docs.langchain.com/oss/python/deepagents/overview) | 영속 실행·복구 / 계획·위임·문맥 관리 | 최신 문서 기능이 고정 설치 버전에 모두 있다고 가정하지 않음 |
| [Ragas](https://docs.ragas.io/en/stable/concepts/metrics/available_metrics/) | 검색·답변·근거 충실성·도구 사용 지표 분리 | LLM judge는 보조 신호. 법률 정답과 시점은 별도 검사 |
| [Langfuse](https://langfuse.com/docs), [Phoenix](https://arize.com/docs/phoenix) | trace와 평가셋·실험 연결 | trace ID 재사용, 비밀·메일·고객자료의 전송 제한 |

[Building effective agents](https://www.anthropic.com/research/building-effective-agents)는 2024년 복잡도 선택 원칙의 참고다. 원문에도 도구 환경이 바뀌었다는 주석이 있으므로 프레임워크의 현재 필요성을 부정하는 근거로 쓰지 않는다.

## 6. 후속 작업 우선순위 제안

구현이 승인된 실행 계획은 아니다. 실험을 시작할 때 [평가 설계안](ai-pipeline-evaluation-2026-12-12.md)을 기존 SDD 명세와 작업으로 구체화한다.

| 순서 | 할 일 | 후보 | 다음 단계 조건 |
|---|---|---|---|
| P0 | 기존 결과 재현·실패 분류·새 질의 확보 | 기존 .NET + ir-measures | 동일 qrels/run의 지표 일치, 개발·보류셋 분리 |
| P0 | 원문·정규화·시점·계보 계약 | 기존 DTO/DB 확장 검토 | 원문 위치·개정본 역추적, 잘못된 시점 사례 차단 |
| P1 | 토큰화와 순위 결합 비교 | 바이그램 / Kiwi, Dense / RRF / 가중 결합 | 유형별 Recall·nDCG·지연·실패 비교 |
| P1 | 상위 20~50개 후보 재순위 실험 | BGE / Cohere / Jina 중 소수 선정 | 상위 근거 품질 개선과 비용·지연 허용 여부 |
| P1 | LLM judge와 사람 평가 보정 | Ragas 또는 DeepEval | 판정 불일치와 근거 기록 |
| P1 | 실행·평가 이력 연결 | Langfuse 또는 Phoenix | 근거 ID·실험 ID·토큰·지연·실패 연계 |
| P2 | 한국어 임베딩 비교 | BGE-M3 / KURE-v1 / Solar Embedding 2 | 모델별 전체 재임베딩·분리 색인 |
| P2 | PDF·별표·스캔 확장 | Docling / Upstage / OCR | 표·조문·수치 보존 정답 검사 |
| 조건부 | 저장소·배치 확장 | OpenSearch / Qdrant / Dagster 등 | 현재 구성의 측정된 병목이나 재처리 요구 |
| 후순위 | GraphRAG·새 agent·자동 최적화 | Neo4j / GraphRAG / DSPy | 단순 검색 실패를 고치는지와 비용 대비 개선 입증 |

## 7. 선택 시 주의점

1. **같은 차원도 다른 임베딩 공간이다.** KURE-v1과 현재 벡터가 모두 1024차원이어도 재사용할 수 없다. 모델 revision, query/passage 처리, 정규화와 chunker 버전까지 색인·캐시 식별자로 관리할 방향이 필요하다. [KURE-v1](https://huggingface.co/nlpai-lab/KURE-v1), [E5 입력 규칙](https://huggingface.co/intfloat/multilingual-e5-large)
2. **모델 기능과 공급자 API를 구분한다.** BGE-M3는 dense·sparse·multi-vector를 지원하지만 현재 연결은 dense embedding만 소비한다. Cloudflare 사용을 세 경로 도입으로 표시하지 않는다. [원 모델](https://github.com/FlagOpen/FlagEmbedding), [현재 코드](../../ai/app/rag/cloudflare.py)
3. **코드·가중치·사전·데이터·API 조건을 따로 본다.** Docling 코드는 MIT. PyMuPDF·pyhwp에는 AGPL 표시가 있고, MinerU 현재 LICENSE에는 추가 조건이 있다. 실제 대상 버전의 조건을 확인한다. [Docling](https://github.com/docling-project/docling/blob/main/LICENSE), [PyMuPDF](https://github.com/pymupdf/PyMuPDF), [pyhwp](https://github.com/mete0r/pyhwp), [MinerU](https://github.com/opendatalab/MinerU/blob/master/LICENSE.md)
4. **이름만으로 제품을 비교하지 않는다.** AutoRAG legacy와 2.0, LangGraph와 Deep Agents는 역할이 다르다. [AutoRAG 현재 설명](https://github.com/Marker-Inc-Korea/AutoRAG), [Deep Agents](https://docs.langchain.com/oss/python/deepagents/overview)
5. **API 문서는 사용 권한이나 성능 실측 증거가 아니다.** 계정 제공 여부, 한도·리전·보관 조건과 실제 한국어 샘플 검증이 필요하다. 이번에는 공급자 문서만 읽었고 신규 유료 API를 호출하지 않았다.
6. **시점 검증을 검색 점수로 대체하지 않는다.** 시행 전·폐지본·부칙 적용례는 명시적 필터와 별도 정답으로 검사한다. 관계 그래프의 연결도 법적 적용을 자동 확정하지 않는다.
7. **관측 자동 수집에도 기존 경계를 유지한다.** 현재 Gmail·OAuth와 인증 쿼리는 추적 제외다. 신규 exporter에도 같은 제한이 유지되는지 검사한다. [추적 제외 코드](../../backend/src/LexWatch.Api/Observability/Telemetry.cs)

## 8. 범위와 미실행 항목

전 세계 패키지의 전수 목록이 아니라, 각 단계의 선택이 달라지는 대표 라이브러리·모델·서비스를 비교했다. 공식 제공 기능, 공개 사례, 코드에서 확인한 현재 상태와 권고를 구분했다. 우선순위는 일반 시장 순위가 아니다.

후보 설치, 한국어 문서 성능 측정, 신규 유료 API 호출, 데이터 이전, runtime 교체, 보류셋 작성과 전문가 채점은 **미실행**이다. 도입 시 버전·모델 revision·환경을 고정하고 검증한다.

접근 실패나 내용이 부족한 페이지는 핵심 판단의 근거로 쓰지 않았다. AutoRAG는 현재 저장소의 legacy 경로, OpenSearch는 이동한 공식 문서, OpenTelemetry GenAI는 [현재 별도 저장소](https://github.com/open-telemetry/semantic-conventions-genai)를 연결했다.
