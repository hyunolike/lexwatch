# 무료 검색 비교 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 실제 Kiwi와 ir-measures로 검색 결과를 오프라인 재계산하고 비교 화면을 제공한다.

**Architecture:** .NET이 현 파서·청킹·질의 계약으로 공개 fixture를 export한다. Python 선택 의존성에서 다섯 검색 경로와 표준 지표를 계산한다. 웹은 벡터 없는 결과를 읽으며 외부 API를 호출하지 않는다.

**Tech Stack:** .NET10, Python3.12, Kiwi, ir-measures, Next16, React19.

**Spec:** [spec.md](spec.md), [design.md](design.md)

## Global Constraints

- 신규 유료 API·법제처·embedding·LLM 호출 없음. 누락 cache를 외부에서 채우지 않음.
- 공개 녹화 법령3개, 작성자 질의36개. 자유 입력의 실시간 검색·개인 자료는 제외.
- BM25 k1=1.4/b=0.75, 경로50/RRF60, 동일 article 근거 집계.
- 운영 API·DB schema·검색 기본값·AI Docker 의존성은 변경하지 않음.
- 기존 미커밋 조사·그림은 보존. 기능 branch에서 작업하고 이전 Gmail 진행 상태를 건드리지 않음.
- 기존 Next 문서를 읽고 디자인 토큰·접근성·모바일 규칙을 재사용.

## Review Focus

- cache·corpus hash 불일치가 조용한 fallback으로 숨겨지지 않는가 — Task1/2의 변조·누락 검사.
- query quota와 tie-break 차이로 tokenizer 외 변화가 발생하는가 — Task1 export·Task2 계약 검사.
- 운영 import가 Kiwi를 올리거나 네트워크 호출을 만드는가 — Task2의 import·socket 차단 검사.
- 작성자 정답을 ranking 입력에 사용하거나 archived MRR과 새 MRR@10을 섞는가 — Task2 채점 분리 검사.
- 모바일·키보드에서 선택 질의와 본문이 다른 값으로 남는가 — Task3의 상태·필터·브라우저 검사.

### Task 1: 기존 .NET 입력 export

**Files:** `backend/tools/LexWatch.RetrievalLab/LexWatch.RetrievalLab.csproj`, `Program.cs`, `CorpusExporter.cs`; `backend/tests/LexWatch.Tests/RetrievalLabExportTests.cs`, 필요 시 test csproj project reference; `fixtures/retrieval-lab/corpus.json`, `fixtures/retrieval-lab/sources.json`.

**Interface:** CLI `dotnet run --project backend/tools/LexWatch.RetrievalLab -- --output fixtures/retrieval-lab/corpus.json`. 파일 전용 handler와 `CorpusExporter.ExportAsync(repoRoot)`가 schemaVersion1 corpus를 생성. query에는 parts의 text/quota와 기존 tokens를 포함.

- [ ] RED: 기존 파서의 조문 가지번호·항 본문·삭제 조문·quota·36질의·정답 존재·3법령만 허용하는 검사.
- [ ] 위 테스트만 실행해 누락 타입 실패 확인.
- [ ] 기존 공개 클래스를 재사용해 export 구현, fixture 경로 외 요청은 차단.
- [ ] 최초 검증한 source·cache·corpus 예상 SHA-256을 독립 manifest에 고정. 일반 export는 예상 source hash만 검사하고 manifest를 갱신하지 않음. Python은 export corpus hash도 검증.
- [ ] export 실행과 내용/해시·동일입력 결정성 확인. 대상 .NET 검사 후 전체 non-eval 검사.
- [ ] 검증 파일과 근거를 저장하고 task commit.

### Task 2: Kiwi와 표준 지표로 오프라인 평가

**Files:** `ai/pyproject.toml`, `ai/uv.lock`; `ai/app/retrieval_lab/{__init__,tokenization,scoring,evaluate,__main__}.py`; `ai/tests/test_retrieval_lab.py`; `eval/results/free_retrieval_lab_2026-12-13.json`; `web/src/data/retrieval-lab.json`; `Makefile`의 별도 실행 target; `ai/README.md`의 선택 설치·실행 안내.

**Interface:** 선택 dependency group `retrieval-lab`. `python -m app.retrieval_lab --corpus ../fixtures/retrieval-lab/corpus.json --cache ../fixtures/retrieval/embeddings.json --output ../eval/results/free_retrieval_lab_2026-12-13.json --web-output ../web/src/data/retrieval-lab.json`. 결과는 schemaVersion1, provenance, methods, summary/byType, cases[]. case에는 law/type/query/answers와 methods별 metrics/top10, 양 tokenizer의 query tokens가 들어감. ranking 계산에 answers는 전달하지 않음.

- [ ] RED: 손계산 BM25·RRF·cosine·동점·근거중복·quota·cache 누락·변조·NaN·0벡터·다른모델·중복질의·정답 없는 근거 검사. 다른 법령에 같은 token이 많아도 해당 질의 점수가 바뀌지 않는 격리 검사와 BM25 zero-score 제외 검사 포함.
- [ ] RED: qrels/run의 ir-measures 값과 작은 정답셋 손계산 값 비교. 실제 Kiwi로 숫자·법률 식별자와 한국어 token 결과 확인.
- [ ] 실제 지원 버전을 확인해 선택 group 고정, 일반 API 설치·import 경로와 분리.
- [ ] 계산·검증·atomic write 구현. 네트워크를 차단한 실제36질의 실행. fullranking·metric·library/model metadata 보관, vectors는 웹에 제외.
- [ ] 기존 SQL/archived baseline 대조, Python 전체 검사. 새 결과를 더 좋은 결과로 바꾸려 파라미터를 조정하지 않음.
- [ ] 실행 로그와 결과를 저장하고 task commit.

### Task 3: 검색 비교 화면

**Files:** `web/src/app/search-lab/page.tsx`, `SearchLab.tsx`; `web/src/lib/retrievalLab.ts`, `retrievalLab.test.ts`; `web/src/components/ds/AppHeader.tsx`; 필요 시 현 내비게이션 관련 검사; `README.md`, `docs/features/free-retrieval-lab/tasks.md`, `reviews/2026-12-13-validation.md`.

**Interface:** server page가 정적 JSON을 읽고 typed client view에 전달. `filterCases`와 `selectCase`는 허용된 case/method만 사용. 법령·유형·실패 필터 변경 시 선택 case를 유효값으로 교체. 새 서버 endpoint 없음.

- [ ] RED: 필터 후 빈결과·선택유지·서로 다른 방식의 실패·상위정답·본문 매핑 검사.
- [ ] 현 UI 토큰으로 요약·질문선택·순위 비교·token 보기·근거본문·출처/한계 구현. 숫자와 색만으로 정답을 구분하지 않음.
- [ ] Vitest+CSS, TypeScript, lint, build. 실제 브라우저 데스크톱/390px/키보드·필터·근거 전환·네트워크 동작 확인.
- [ ] README에 사용법과 실제 확인 결과만 추가. 연구·3D 개선안 전체가 운영 전환된 것처럼 수정하지 않음.
- [ ] 전체 변경 fresh-context 최종 review. 중요한 지적은 실패 재현→수정→전체 회귀로 확인하고 기록.
- [ ] 결과와 남은 한계를 정리하고 task commit. 배포는 현재 권한·CI·실제 환경을 확인한 뒤 별도 실행 상태로 기록.

## 현재 상태

무료3기능 범위와 이 실행 계획은 사용자 ‘진행’으로 승인(2026-12-13). native 방식으로 구현한다. 실제 진행·판단·검증은 tasks.md와 검증 기록에 남긴다.
