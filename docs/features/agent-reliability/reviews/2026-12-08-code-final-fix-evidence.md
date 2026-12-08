# 최종 리뷰 수정 보고서

기준은 `746e74f`다. 전체 브랜치 검토에서 나온 C1, I1–I8 및 세 가지 Minor를 한 구현 묶음에서 다뤘다. 기존 작업 1–6의 구현 이력과 당시 측정한 결과는 보존했다.

## 수정과 회귀 검증

| 항목 | 변경 | RED에서 확인한 결과 | 수정 후 확인 지점 |
|---|---|---|---|
| C1 | 공유 영속화 경계에서 `serviceKey`와 대소문자, 밑줄·하이픈, URL 이름 인코딩을 처리한다. | 실제 PostgreSQL에서 외부 테스트 값이 든 질문이 `INSUFFICIENT_EVIDENCE`로 끝났다. 기대값은 `UNSAFE_SOURCE_DATA`였다. 기존 26건 통과, 신규 1건 실패. | 모델 질문을 보류하고 saver 메타데이터, pending write와 ledger finish를 거절한다. 재호출의 캐시 응답, 실제 checkpoint JSON/metadata, blob, writes, terminal result를 읽어 sentinel 부재를 확인했다. |
| I1 | Python과 C# 조문 파서는 문자열을 trim하고 배열 요소를 순서대로 공백 하나로 이어 붙인다. 본문 객체는 `content`에서 읽는다. | C# 제21조의4 해시가 `493eb2bf0b34…`로 달랐다. Python의 중첩 본문 객체 테스트에서는 dict 표현이 원문에 들어갔다. | 004750/MST 291875 제21조의4(`a1635f46b37e…`), 제29조(`0ac482e7b0bd…`)의 실제 Python 도구 응답에서 가변 수집 시각을 뺀 값을 공유 fixture로 고정했다. C#이 녹화본을 파싱해 FromFetch로 만든 원문과 fixture의 재조회 원문을 CheckIdentities/Merge로 대조한다. 과거의 짧은 본문은 충돌로 보류한다. |
| I2 | 행정규칙 조문/부칙의 이름 있는 텍스트 필드만 본문에 넣는다. | 공포번호·공포일자만 있는 원문이 성공했고 혼합 원문에 두 메타데이터가 들어갔다. 부칙 컨테이너의 일반 `content` 필드도 성공했다. | HTTP 200 실제 파서 및 검색 도구에서 본문 없는 상세 취득 실패, 혼합 응답의 순수 본문과 그 해시를 확인했다. |
| I3 | 재정렬로 선택한 최대 2개 상세 조회에서 실패한 ID를 도구 실행 기록의 `evidence_ids`와 공개 사유 `상세 조회 실패`에 남긴다. 식별자는 숫자 32자까지 받으며 잘못된 ID에는 고정된 표시를 남긴다. | graph/legacy 모두 일부 실패시 ID 한 건, 전부 실패시 두 건이 기록에서 사라졌다. | 검색 결과 없음, 일부 실패, 전부 실패를 양쪽 런타임에서 확인했다. 실제 PostgreSQL에 저장한 호출 기록과 캐시 응답에서 실패 ID를 복원하고 성공한 원문만 new_evidence로 반환하는지 검사했다. |
| I4 | 저장한 substantive legacy 본문과 pinned 원문의 전체 해시가 일치해야 같은 ID에서 원문을 교체할 수 있다. | legacy→pinned와 pinned→legacy 모두 “30일/90일”이 다른데도 채팅이 응답했다. 원문 해시가 없을 때도 교체했다. | 양쪽 순서의 동일 원문은 첫 ID를 돌려주고 불일치는 인용을 내보내기 전에 거절한다. 실제 형태의 판례 검색 목록은 별도 원문으로 보강할 수 있다. 채팅 저장, 호출 한도, 36초 마감에는 변경이 없다. |
| I5 | 실제 모델 문맥의 구절당 창을 배분하고 질문 및 해당 ID를 인용한 초안 문장과 일치하는 구절을 우선한다. | 긴 주 본문 뒤 제2구절의 문구가 provider 메시지에 없었다. 이름만 나온 ID로 답할 수 있었다. 두 번째 긴 구절 뒤쪽의 관련 문장도 누락됐다. | 실제 채팅 provider 메시지에서 초안 블록을 제외하고 해당 원문이 보이는지 확인했다. ID만 나왔을 때는 교정 후에도 인용을 거절한다. |
| I6 | 검토 패널에 현재 선택된 주 본문과 추가 구절을 펼쳐 본다. 발췌와 동일하거나 중복된 본문은 한 번만 그린다. | DOM에 주 원문의 뒤쪽 인용문을 담은 disclosure가 없었다. | 주 구절 500자 뒤 인용, 추가 원문, HTML 문자 이스케이프, body 없는 구 응답 등 실제 React 렌더링 4건 통과. |
| I7 | 표시용 원문과 식별용 원문 해시를 분리한다. 도구/초기 근거의 모델 문맥은 총 8,000자 이내이며 실제 보인 인용 가능 ID만 허용한다. | 녹화 47건의 legacy 도구 33,270자, chat 25,123자. graph도 8,000자를 넘었다. 상세가 긴 자료는 검색어가 뒤에 있어도 앞부분만 저장했다. | graph 복원 프롬프트, legacy와 chat의 실제 메시지를 검사했다. 전체 원문 해시와 47개 취득 결과는 따로 보존한다. 문자 상한을 넘는 검증 원문은 불확실로 보류한다. 4,000자에 정확히 맞는 원문의 마지막 두 글자도 보이는지 검사했다. |
| I8 | v2 채점기가 허용 인용과 입력 원문의 수준, 같은 문장이 인용한 **단일 구절** 안의 필수 문구, 보류 시 빈 메모를 검사한다. | 원문에 없는 인용, 발견 목록 문구, 서로 다른 구절을 이어야 성립하는 인용, 메모가 있는 보류를 통과시켰다. 사례별 시간 필드도 없었다. | 허용 ID를 써도 예외를 생략한 문장은 실패한다. v2에서 같은 40건을 독립 실행하고 각 사례의 scripted analyze 경과 시간과 런타임/평가기/데이터 지문을 남긴다. |
| Minor | 이미 보유한 주 본문이 전체 해시와 같은지 확인하며 불확실한 잘림 표시를 보존한다. 조문의 중복 `조` 접미사는 숫자 별칭에서 제외했다. 로컬 runsettings 및 키 없는 컨테이너 요청 예제를 공개 문서에 넣었다. | C#과 Python에서 같은 발췌의 반대 순서와 중복 접미사가 실패했다. | 양쪽 언어에서 숫자·가지번호 표기와 보수적인 잘림 표시를 검사했다. docs에 실제 접속 비밀번호를 넣지 않았다. |

## 실행 기록

별도 표기가 없는 Python 명령의 작업 디렉터리는 `ai/`다. `AGENT_TEST_DSN`은 부모가 준비한 루프백 전용 테스트 데이터베이스를 가리킨다.

- C1 RED 및 I3 GREEN. `.venv/bin/pytest tests/test_agent_persistence.py -q --tb=short`. 처음 사용한 임시 DB 디스크가 가득 차 SQLSTATE 53100이 발생했다. 그 결과는 기능 RED에서 제외하고 전용 tmpfs PostgreSQL로 다시 실행했다. C1 수정 전 1 failed, 26 passed (7.68s), 수정 후 I3 DB 테스트까지 28 passed (8.02s).
- I1 및 C# Minor. 루트에서 `dotnet test backend/LexWatch.sln --no-restore --settings /private/tmp/lexwatch-agent-tests.runsettings --filter 'FullyQualifiedName~LawApiClientTests' --nologo`. 변경 전 3 failed, 10 passed. 변경 후 13 passed. TRX는 `/private/tmp/lexwatch-final-tests/final-parity-{red,green}.trx`.
- I1 Python. `.venv/bin/pytest tests/test_lawapi_recorded.py -q --tb=short`. 중첩 객체 테스트 포함 변경 전 1 failed, 4 passed. 실제 재조회 응답을 추가한 최종 fixture로 5 passed.
- I2–I5, I7, Python Minor. `.venv/bin/pytest tests/test_source_evidence.py tests/test_agent_graph.py tests/test_review_chat.py tests/test_agent_validation.py -k 'supplement_acquisition or long_search_detail or detail_outcomes or substantive_legacy or second_passage_after or body_was_omitted or equal_excerpts or malformed_double' -q --tb=line`. 12 failed, 6 passed. 두 채팅 사례는 처음에는 입력 가드에 걸렸다. 질문을 개정 검토로 명시하여 실제 모델 문맥의 누락과 ID만으로 허용한 응답을 각각 다시 확인했다.
- I5/I7/I8. `.venv/bin/pytest tests/test_agent_eval.py tests/test_review_chat.py tests/test_agent_graph.py -k 'required_exception or hold_with_nonempty or runner_measures or second_passage_after or body_was_omitted or bounded_recorded' -q --tb=line`. 10 failed, 1 passed. RED에는 47조문을 모델에 전달한 세 경로가 포함됐다. 이미 예외가 빠진 메모 문장 자체를 거절하던 한 테스트는 이 시점에도 통과했다.
- 추가 경계. `.venv/bin/pytest tests/test_agent_validation.py -k 'total_source_budget or requires_a_full_digest' -q --tb=line` 2 failed. `.venv/bin/pytest tests/test_source_evidence.py tests/test_review_chat.py -k 'unlabelled_supplement or window_uses' -q --tb=line` 2 failed. `.venv/bin/pytest tests/test_source_evidence.py -k entire_exact_limit -q --tb=line` 1 failed. 최종 집중 검증에 모두 포함했다.
- 최종 집중 검증. `.venv/bin/pytest tests/test_agent_eval.py tests/test_agent.py tests/test_agent_graph.py tests/test_lawapi_recorded.py tests/test_agent_validation.py tests/test_review_chat.py tests/test_source_evidence.py -q --tb=line` 154 passed (0.90s).
- I6. `web/`에서 `node_modules/.bin/vitest run src/lib/evidencePassages.test.tsx`. 변경 전 1 failed, 3 passed. 변경 후 4 passed. 기존 Vite native config 안내가 표시됐다.

## 자체 검토

요청 객체와 Pydantic 모델, .NET 생성 모델과 마이그레이션은 변경하지 않았다. 공개 API는 기존 ToolCallRecord 필드와 review 응답 body를 사용한다. 모델에게 보이는 본문과 업무 저장 근거 목록을 따로 확인했다. 같은 ID라도 발견 목록만 보였거나 아예 자료가 생략되었으면 인용을 정당화하지 않는다. 실패한 조회의 상류 오류 메시지와 응답 본문은 저장하지 않는다. 원문이 길 때는 완전한 원문을 해싱한 다음 연속된 부분 문자열을 저장한다. 출처 해시 계산에 표시용 생략 문구가 들어가지 않는다.

공개 자료와 합성 오류만 사용했다. 실제 OC 상세 조회 권한, 모델 비용·정확도·지연, 운영 DB의 권한과 보존 주기는 이 작업에서 측정하지 않았다. 필수 문구 기반 채점기는 자유로운 법률 문장의 의미를 판정하지 않는다. 기존 채점 결과 파일과 원래 데이터 40건은 그대로 두었다.

## 전체 검증과 결과물

- Python 전체 268 passed (8.83초). 실제 DB를 사용하는 28개 테스트가 포함됐다. .NET 전체 371 passed, 0 failed, 0 skipped (24초). TRX는 `/private/tmp/lexwatch-final-tests/final-wave-full.trx`다. 이전 전체 검사 230/367은 별도 시점의 측정치다.
- 웹 368 Vitest + 13 CSS 통과. lint, typegen, tsc, 프로덕션 빌드 통과, 정적 페이지 12개 생성. 같은 동결 소스로 API(`c903842542ae`), 웹(`45b983892ced`), AI(`e0b5709438e3`) 이미지 재빌드 성공. 새 AI 이미지에서 네트워크를 끄고 DB 없이 `/health` 200과 키 없는 `/analyze` 원문 발췌 응답(2ms)을 확인했다. `./scripts/gen-ai-client.sh` 종료 코드 0, OpenAPI 및 생성 C# 파일 `git diff --exit-code` 종료 코드 0, `git diff --check` 통과. 47개 비교 조문과 두 실조문의 새 회귀를 확인했다. 기존 검색 평가 36질의 출력은 이전 결과와 SHA-256 `63dfa9e92a1f299237d0e86dd4a6725e12964e3944b66b8e04147e34c7cda039`로 같고 `needed.jsonl`는 0바이트다.
- v2 기준선은 `f8717487263051f258643508947d676411e52555`을 별도 경로로 추출해 실행했다. 20/40, 스크립트 공급자 호출 48회. 최종 수정이 반영된 미커밋 트리는 40/40, 60회였다. 데이터 지문 `304e2049543f8c1094bc806f2fbaacb73a46ca014b390e820ac58a885d5e2627`, 평가기 지문 `8801b535922a12a5d43deaf3580b4932d11d6b4d6b79721e456778466921abf8`이 양쪽에서 같다. 현재 런타임 앱 지문은 `efbdebff3c5eab87c17955b71901a61899e6eb59fa7948d372363d82114cda87`다.
- 현재 결과의 `code_sha`는 null이고, 기준 커밋과 수정 트리 여부, 실제 실행한 앱 소스 지문을 따로 남겼다. 실모델이나 변호사 평가를 이 수치에서 추정하지 않는다. 현재 평가 범위는 같은 입력 원문과 개발자 작성 후보를 사용한 legacy 런타임의 기계적 계약이다. LangGraph 실행과 실제 DB 경계는 위 별도 테스트에서 확인했다.

## 변경 경로

```text
ai/app/agent/context.py
ai/app/agent/evidence.py
ai/app/agent/graph.py
ai/app/agent/loop.py
ai/app/agent/privacy.py
ai/app/agent/tools.py
ai/app/agent/validation.py
ai/app/lawapi.py
ai/app/review_chat.py
ai/tests/test_agent_eval.py
ai/tests/test_agent_graph.py
ai/tests/test_agent_persistence.py
ai/tests/test_agent_validation.py
ai/tests/test_lawapi_recorded.py
ai/tests/test_review_chat.py
ai/tests/test_source_evidence.py
backend/src/LexWatch.Api/Ai/EvidenceContent.cs
backend/src/LexWatch.Api/LawApi/LawApiClient.cs
backend/tests/LexWatch.Tests/LawApiClientTests.cs
docs/features/agent-reliability/tasks.md
eval/results/agent_baseline_v2_2026-12-08.json
eval/results/agent_contract_v2_2026-12-08.json
fixtures/retrieval/provenance_golden.json
scripts/eval_agent.py
web/src/app/reviews/[id]/EvidencePanel.tsx
web/src/lib/api.ts
web/src/lib/evidencePassages.test.tsx
```

이 보고서는 로컬 SDD 작업 기록이며, 최종 독립 재검토와 Git 커밋은 부모가 담당한다.

## 557a760 범위 재검토 후 I5 보완

첫 범위 재검토에서 C1, I1–I4, I6–I8, Minor 세 건은 해결로 판정됐다. I5에는 같은 판례를 인용한 초안 두 줄 가운데 먼저 나온 일반 신고 문장이 현재 질문의 특별기한 원문을 가리는 경우가 남았다.

`ai/`에서 `.venv/bin/pytest tests/test_review_chat.py -k two_draft_lines -q --tb=line`을 실행했다. 주 본문 2,900자와 추가 구절 오프셋 1,547의 육아휴직 신고 기한을 넣고, 실제 채팅 provider가 받은 메시지 중 원문 블록만 검사했다. 일반 신고가 먼저 나온 순서에서는 답변의 73일을 해당 원문 블록에서 읽을 수 없었다. RED 1 failed, 1 passed (0.08초). 두 인용 문구를 모두 담을 공간이 있어 양쪽 원문을 함께 요구하도록 같은 테스트를 보강한 뒤 RED 2 failed (0.07초)를 확인했다.

수정은 `ai/app/agent/context.py`, `ai/app/review_chat.py`, `ai/tests/test_review_chat.py`에 한정했다. 채팅 원문 창을 고를 때 현재 질문의 단어 일치도를 먼저 보고 같은 ID에 딸린 초안 문구를 함께 대조한다. 떨어져 있는 두 구절을 예산 안에서 담을 수 있으면 사이에 생략 표시를 넣는다. 모델 입력의 표시용 문자열만 다룬다.

같은 명령으로 두 초안 순서 모두 GREEN 2 passed, 30 deselected (0.06초). 두 경우 모두 모델의 **원문** 블록에 “일반 신고는 서면으로 한다.”와 “육아휴직 신고에는 특별기한을 둔다. 특별기한은 접수일부터 73일이다.”가 들어갔다. 예시 답변의 73일을 실제 읽을 수 있고, 표시한 자료는 기존 800자 이내였다. `.venv/bin/pytest tests/test_review_chat.py tests/test_agent_graph.py tests/test_agent.py tests/test_source_evidence.py -q --tb=line`은 102 passed (0.68초)다.

보완 후 실제 PostgreSQL 28개를 포함한 Python 전체는 270 passed (9.75초). v2 현재 결과를 다시 생성했고 40/40(개발 20/20, 보류 20/20), 스크립트 공급자 60회였다. 실행한 앱 지문은 `d437225ffd498c0815b91028fe69d4f1862f772a34de08d20978c36b875a3f47`, 기준 커밋은 `557a760080f704948265d3db5f42a20545280776`이다. AI 이미지를 `a18c431d11e7`로 재빌드했다. .NET과 웹 소스에는 변경이 없어 앞선 371개 및 368개+CSS 13개 검증이 적용된다. 계약 생성물에도 변경이 없다.

추가 커밋의 추적 대상 파일은 다음 5개다.

```text
ai/app/agent/context.py
ai/app/review_chat.py
ai/tests/test_review_chat.py
docs/features/agent-reliability/tasks.md
eval/results/agent_contract_v2_2026-12-08.json
```

보완 커밋은 `124b9c7`이다. AI 이미지 `a18c431d11e7`에서 네트워크와 DB 없이 스모크 검사를 다시 실행했다. `/health` 200, 키 없는 `/analyze` 200과 fallback 원문 발췌를 확인했다. 합성 요청 분석 시간은 1ms, 종료 코드는 0이다.
