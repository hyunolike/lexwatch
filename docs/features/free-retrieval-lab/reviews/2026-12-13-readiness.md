# 무료 검색 비교 준비 검토

- 일자: 2026-12-13
- 방식: 부모 대화 없는 별도 builder reviewer, read-only
- 대상: spec.md, design.md, plan.md와 기존 색인·검색·평가 코드
- 범위: 구현 전에 중요한 미정 계약 확인. 전체5단계 EGM이나 구현 검증을 수행한 기록은 아님.

## 실제 검토 결과와 조치

1. **법령별 후보와 BM25 무매칭 문서**: 기존 평가는 법령마다 run을 분리한다. 새 구현도 query.lawId 안에서 corpus·DF·평균 길이를 계산하며 score0 문서를 후보에 넣지 않도록 명세·설계·실험 검사를 보완했다. zero-score 제외는 검토 중 먼저 명시했고, 법령 범위는 보고 후 추가했다.
2. **cache 변조의 신뢰 기준**: 텍스트 hash 키나 현재 파일 hash 기록만으로 벡터 값 변경을 검출할 수 없다. source·cache·검증된 corpus의 예상 SHA-256을 독립 sources.json에 고정하고 일반 실행의 자동 갱신을 금지하도록 보완했다.

검토자는 명세·설계·계획, ArticleIndexer/ArticleChunker/HybridSearch/RetrievalQuery/KoreanTokenizer, RetrievalEvalTests, lexical.py, AppHeader를 읽었다. fixture는 유형별 표본과 집계, cache는 모델·차원·항목 수·키 구조를 확인했다. 실제 코드 실행이나 의존성 설치는 하지 않았다.

## 남은 단계

실행 계획에 대한 사용자 검토 후 구현한다. 두 보완의 구현 여부는 실패 검사와 전체 회귀로 확인할 예정이며, 이번 준비 검토를 성능 개선이나 코드 완성의 증거로 사용하지 않는다.
