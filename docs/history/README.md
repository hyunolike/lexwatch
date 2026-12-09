# 개발 및 배포 이력

[최신 README](../../README.md)에는 현재 구조와 동작을 정리한다. 이 문서는 이전 설명과 측정치를 덮어쓰지 않고, 변경된 시점의 코드와 검증 기록으로 연결한다. 날짜는 Git 커밋의 날짜를 기준으로 한다.

## 이전 README

- [2026-12-09 Gmail 실제 체험 추가 전 보관본](README-before-gmail-experience-2026-12-09.md): `e51a499` 이후 가상 접수 운영 설명과 기존 그림 전문을 보존했다. 실제 Gmail 개인 체험과 현재 구조도를 추가하기 전 기록이며 상대 링크만 조정했다.

- [2026-12-09 업무지원 사용 안내 개편 전 보관본](README-before-intake-guide-2026-12-09.md): `46e3bbc` 기준 전문. 첫 소개와 사용 순서에 두 업무를 구분하고 운영 확인 결과를 정리하기 전 기록이다. 내용과 그림은 유지하고 상대 링크만 조정했다.

- [2026-12-09 업무지원 추가 전 보관본](README-before-client-intake-2026-12-09.md): `c6e95ca` 기준 README 전문을 보존했다. Deep Agents 운영과 구조 그림은 유지하고 상대 링크만 보관 위치에 맞췄다.

- [2026-12-09 에이전트 구조 개편 전 보관본](README-before-agent-structure-2026-12-09.md): `32a72b5` 기준 전체 README와 직전 2열 비교 그림을 보존했다. 세 단계 내부 구조도와 부모·조사 담당의 자료 흐름을 설명하기 전 기록이며 상대 링크만 조정했다.

- [2026-12-09 운영 비교 개편 전 보관본](README-before-production-comparison-2026-12-09.md): `7534500` 기준 전체 README와 Deep Agents 활성화 직후 그림을 보존했다. LangGraph와의 직접 비교 및 현재 시스템 구조도를 새로 추가하기 전 기록이며 상대 링크만 조정했다.

- [2026-12-09 Deep Agents 활성화 반영 전 보관본](README-before-deep-agents-activation-2026-12-09.md): `b781d9e` 기준 README 전문과 보류 당시 그림을 보존했다. 당시 설명과 수치를 유지하고 상대 링크만 조정했다.
- [2026-12-09 Deep Agents 그림 개편 전 보관본](README-before-deep-agents-visual-refresh-2026-12-09.md): `f73d38b` 시점의 전체 README. 이전 LangGraph 설명과 Deep Agents 구현 및 활성화 보류 기록을 함께 보존했으며 상대 링크만 조정했다. 당시 그림 파일도 그대로 남겼다.
- [2026-12-09 구성 개편 전 보관본](README-before-audience-refresh-2026-12-09.md): `4779b6f` 시점의 전체 README. LangGraph 운영 전환과 3D 전후 비교 그림을 포함한다. 서비스 소개와 설계 설명의 순서를 재구성하기 전 내용을 보존했으며, 상대 링크만 보관 위치에 맞췄다.
- [2026-12-08 개편 전 보관본](README-before-refresh-2026-12-08.md): `43d344f` 시점의 전체 README. 상대 링크만 보관 위치에 맞췄다. 기존 화면, 사용 가이드, 크리틱 20건 평가와 검색 36질의 평가, 초기 구현의 한계와 참고 자료를 포함한다.
- [Git의 README 전체 변경 이력](https://github.com/hyunolike/lexwatch/commits/main/README.md): 보관 시점 전후의 원문을 커밋 단위로 확인한다.

## 주요 변경

| 날짜 | 변경 | 코드와 기록 |
|---|---|---|
| 2026-11-19 | 실제 법령 기반 크리틱 평가, 테스트 이후 배포, 검토 화면 개선 | [#11](https://github.com/hyunolike/lexwatch/pull/11), [초기 설계](../superpowers/specs/2026-11-16-lexwatch-design.md) |
| 2026-11-20 | Cloudflare 모델 경로와 출처 라벨, 한국어 출력 보완 | [#12](https://github.com/hyunolike/lexwatch/pull/12), [#15](https://github.com/hyunolike/lexwatch/pull/15) |
| 2026-11-22 | BM25와 벡터 검색 결합, Groq 전환, Render AI와 Netlify 웹으로 배포 이전 | [#16](https://github.com/hyunolike/lexwatch/pull/16), [#17](https://github.com/hyunolike/lexwatch/pull/17), [#18](https://github.com/hyunolike/lexwatch/pull/18) |
| 2026-11-23 | 승인 직전 재검사, 수집 감시와 첫 방문 안내 | [#19](https://github.com/hyunolike/lexwatch/pull/19), [#20](https://github.com/hyunolike/lexwatch/pull/20), [#22](https://github.com/hyunolike/lexwatch/pull/22) |
| 2026-11-24 | 민감정보 입력 관리와 파트너 승인, 법안 레이더, AI 과정 표시와 실행 타임라인 | [#25](https://github.com/hyunolike/lexwatch/pull/25), [#26](https://github.com/hyunolike/lexwatch/pull/26), [#27](https://github.com/hyunolike/lexwatch/pull/27), [#28](https://github.com/hyunolike/lexwatch/pull/28) |
| 2026-11-25 | 디자인 시스템 v2와 다크 모드, 검토 보조 문맥 및 모델 전환 보완 | [#34](https://github.com/hyunolike/lexwatch/pull/34), [#38](https://github.com/hyunolike/lexwatch/pull/38), [#39](https://github.com/hyunolike/lexwatch/pull/39), [#40](https://github.com/hyunolike/lexwatch/pull/40) |
| 2026-11-26 | 잠든 AI의 공개 health 호출, 재시도와 수집 실패 알림 보완 | [#41](https://github.com/hyunolike/lexwatch/pull/41), [#43](https://github.com/hyunolike/lexwatch/pull/43), [#44](https://github.com/hyunolike/lexwatch/pull/44) |
| 2026-12-01 | AI가 쓰이는 다섯 지점과 크리틱 설명을 README에 추가 | [#45](https://github.com/hyunolike/lexwatch/pull/45) |
| 2026-12-08 | 원문과 인용 검증, 고정 입력과 소유권 기반 저장, 선택형 LangGraph 재개 추가 및 코드 배포 | [#46](https://github.com/hyunolike/lexwatch/pull/46), [명세](../features/agent-reliability/spec.md), [최종 검증](../features/agent-reliability/tasks.md) |
| 2026-12-08 | 세션 풀러의 스키마와 잠금 PID 보완, 운영 LangGraph 활성화와 실제 재시작·legacy 복귀 검증 | [#48](https://github.com/hyunolike/lexwatch/pull/48), [운영 전환 기록](../features/agent-reliability/reviews/2026-12-08-production-activation.md) |
| 2026-12-09 | Deep Agents 하네스 구현과 코드 배포. 실제 활성화 검증 실패 후 LangGraph 복귀, 예약 복원 | [#54](https://github.com/hyunolike/lexwatch/pull/54), [#55](https://github.com/hyunolike/lexwatch/pull/55), [운영 검증](../features/deep-agents/reviews/2026-12-09-production-activation.md) |
| 2026-12-09 | Native 후보 제출 호환성 보완 후 Deep Agents 운영 전환, 실제 재시작과 .NET 단일 초안, 복귀·재활성화 검증 | [#57](https://github.com/hyunolike/lexwatch/pull/57), [최종 운영 검증](../features/deep-agents/reviews/2026-12-09-production-activation-v2.md) |

## 업무지원 샘플 접수 추가

[PR #61](https://github.com/hyunolike/lexwatch/pull/61)은 고정 가상 메일 9개로 접수, 관계 검사와 파트너 심사, 배정 후 내부 알림과 접수 완료를 연결한다. 기존 사건의 상대방 서류와 반대편 신규 수임을 구분한다. [검증 기록](../features/client-intake/reviews/2026-12-09-validation.md)과 [독립 검토 수정](../features/client-intake/reviews/2026-12-09-final-review.md)을 보존한다. 실제 메일함과 외부 발송은 이번 범위에 없다.

## Deep Agents 추가와 문서 개편

이후 [에이전트 내부 구조의 세 단계 변화](../images/agent-evolution-structure-2026-12-09.png)를 새로 그렸다. Python 루프, LangGraph의 상태 저장, Deep Agents의 부모와 조사 담당을 비교하며 [편집 원본과 제작 근거](../diagrams/agent-evolution-structure.md)를 함께 보존한다.

[PR #54](https://github.com/hyunolike/lexwatch/pull/54)에서 실제 Deep Agents 하네스, 계획과 한 단계 원문 조사 위임, 공개 상태 codec과 공유 예산을 구현했다. [PR #55](https://github.com/hyunolike/lexwatch/pull/55)에는 실제 운영 검증과 LangGraph 복귀, 수집 예약 복원 결과를 기록했다. 코드 배포와 Deep Agents 운영 활성화는 구분한다. [검증 결과와 남은 조건](../features/deep-agents/reviews/2026-12-09-production-activation.md)

[PR #57](https://github.com/hyunolike/lexwatch/pull/57)에서 native 후보 제출을 정식 등록한 뒤 실제 재시작 복구와 완료 replay, .NET 재시도 및 단일 초안, 실제 복귀와 Deep Agents 재활성화를 통과했다. 현재 운영은 Deep Agents와 기존 Groq 선택이다. [최종 운영 기록](../features/deep-agents/reviews/2026-12-09-production-activation-v2.md). 초기 실패 기록은 그대로 보존한다.

이후 README를 현재 상태 중심으로 정리하고 배너, 시스템 구조, 업무 흐름, 분석 실행과 에이전트 변화 그림을 새로 제작했다. [그림과 생성 프롬프트](../diagrams/deep-agents-3d-illustrations.md)

[현재 운영 상태 그림](../diagrams/deep-agents-active-3d-illustrations.md)과 [보류 당시 그림](../diagrams/deep-agents-3d-illustrations.md)은 별도 파일이며 이전 자산을 덮어쓰지 않았다.

운영 전환 뒤에는 [LangGraph와 Deep Agents 직접 비교](../images/langgraph-vs-deep-agents-production-2026-12-09.png)와 [현재 시스템 구조도](../images/system-production-deep-agents-2026-12-09.png)를 새로 제작했다. [제작 기록과 편집 원본](../diagrams/production-deep-agents-illustrations.md)에 그림의 근거와 프롬프트를 연결했다. 직전 그림은 위 보관본에서 확인할 수 있다.

| 이전 그림 | 보존된 원본과 설명 |
|---|---|
| 배너 | [기존 배너](../images/banner.webp) |
| 시스템 구조 | [3D](../images/system-architecture-3d.png), [Mermaid](../diagrams/system-architecture.mmd), [SVG](../diagrams/system-architecture.svg) |
| 수집과 승인 흐름 | [3D](../images/review-workflow-3d.png), [Mermaid](../diagrams/review-workflow.mmd), [SVG](../diagrams/review-workflow.svg) |
| 기존 분석 실행 | [3D](../images/analysis-runtime-3d.png), [Mermaid](../diagrams/analysis-runtime.mmd), [SVG](../diagrams/analysis-runtime.svg) |
| LangGraph 도입 전후 | [3D](../images/langgraph-before-after-3d.png), [Mermaid](../diagrams/langgraph-before-after.mmd), [SVG](../diagrams/langgraph-before-after.svg) |

과거 자료의 운영 상태는 해당 시점의 기록이다. 현재 모드와 검증 상태는 [최신 README](../../README.md)를 기준으로 본다.

## 2026-12-08 운영 배포 확인

배포 기준은 [`43d344fe3cd03e3be90b9103a9121ab92c4a1ff6`](https://github.com/hyunolike/lexwatch/commit/43d344fe3cd03e3be90b9103a9121ab92c4a1ff6)이다. 아래 내용은 해당 배포 직후의 확인 기록이며 계속 갱신되는 상태판이 아니다. 이후 LangGraph 운영 전환은 [별도 기록](../features/agent-reliability/reviews/2026-12-08-production-activation.md)에 연결한다.

| 대상 | 확인한 내용 |
|---|---|
| PR 및 main 검사 | [PR CI](https://github.com/hyunolike/lexwatch/actions/runs/47994646907)와 [main CI](https://github.com/hyunolike/lexwatch/actions/runs/47995017533) 성공. main의 웹/API/AI 배포 잡도 성공 |
| 직접 Render 배포 | AI `dep-dcbpco8m7kps73d127pg` 성공 후 API `dep-dcbpd6jrjlhs73c9aeig` 성공 |
| 최종 Render 버전 | 뒤이어 같은 커밋의 자동 배포 성공. AI `dep-dcbpdf6tlv9c7387b080`, API `dep-dcbpdf586hts73acinjg`의 live 기록과 전체 SHA 대조 |
| 직접 Netlify 배포 | [6b1796e4b66446af984472e2](https://app.netlify.com/projects/lexwatch-web/deploys/6b1796e4b66446af984472e2) 게시 성공. 이후 같은 커밋의 [CI 배포](https://app.netlify.com/projects/lexwatch-web/deploys/6b1796ea350a67a01aec0702)가 최종 게시됨 |
| 웹의 커밋 근거 | CLI 배포의 `commit_ref`는 null. 빌드 당시 로컬 Git HEAD, 배포 제목과 CI 체크아웃 로그로 확인 |
| 공개 응답 | AI health 200, API health 200과 목표 SHA 일치, 웹 200. 브라우저에서 승인 대기함, 검토 상세와 근거 팝업 로딩 확인 |
| 업무 DB | 읽기 전용 검사로 `20261208033625_EvidenceProvenance` 적용과 `Evidence.ProvenanceJson`의 nullable JSONB 확인 |
| 실행과 예약 | 배포 전후 대기·실행·재시도 단계, 진행 중인 실행과 분석 그룹 모두 0건. 일시 중지했던 collect와 reset-demo, CI가 active임을 확인 |
| 분석 모드 | `legacy` 기본값 유지. 운영 체크포인트 DSN 미설정, LangGraph 미활성화 |

CI를 잠시 중지했다 복구했지만 main 자동 배포도 실행됐다. 두 경로 모두 같은 SHA를 배포했으며 최종 운영 버전은 자동 배포 기록까지 포함해 확인했다. 자동 배포는 API와 AI를 병렬로 올리므로, 이 기록을 전체 배포가 AI → API 순서를 보장했다는 의미로 읽으면 안 된다.

### 확인하지 않은 것과 후속 사항

- 운영 신규 분석을 만들어 추가 구절 저장이나 자동 재시도를 유발하는 검증은 하지 않았다. 이 동작과 중단 후 재개는 격리 환경 및 CI의 검증 범위다.
- 실제 모델의 법률 정확도와 운영 지연, 실제 OC 계정의 판례 및 행정규칙 상세 조회 권한은 별도 확인 대상이다.
- 공식 웹 주소에서 React #418 hydration 오류를 관찰했다. 화면 복구 후 데이터 조회와 근거 팝업은 동작했다. 이전 및 새 개별 배포 주소에서는 같은 오류가 재현되지 않았고 공식 주소의 `</html>` 뒤에 Netlify HUD 스크립트가 추가됐다. 관련 가능성은 있지만 원인은 확정하지 않았다. 개별 배포 주소는 운영 API의 CORS 허용 대상이 아니므로 데이터 조회 검증에는 공식 주소를 사용했다.
- LangGraph 운영 활성화는 [런북](../deploy.md#langgraph-활성화)에 따라 저장소 초기화, 역할 권한, 세션 연결과 잠금, 실제 공급자 호출, 재시작 복구와 legacy 롤백을 먼저 확인한다.

## 과거 평가와 검토 결과 읽기

- 크리틱 20건과 검색 36질의 결과는 [보관 README](README-before-refresh-2026-12-08.md#-크리틱-3단과-평가)에 그대로 있다. 새 40건 계약 평가와 서로 다른 측정이다.
- 에이전트 계약 평가의 [v1 변경 전](../../eval/results/agent_baseline_2026-12-08.json), [v1 변경 후](../../eval/results/agent_contract_2026-12-08.json), [v2 변경 전](../../eval/results/agent_baseline_v2_2026-12-08.json), [v2 변경 후](../../eval/results/agent_contract_v2_2026-12-08.json)를 보존했다. v2는 인용한 단일 원문 구절의 필수 문구도 검사한다. 모두 개발자가 작성한 입력과 고정 응답을 사용한 계약 검사다.
- [구현 준비도 FAIL](../features/agent-reliability/reviews/implementation_readiness_report.md)과 [첫 최종 코드 리뷰](../features/agent-reliability/reviews/2026-12-08-code-final-review.md)는 당시 기록이다. 수정 후 결과는 [준비도 지적 대응](../features/agent-reliability/reviews/readiness_dispositions.md)과 [최종 재검토](../features/agent-reliability/reviews/2026-12-08-code-final-rereview.md)로 연결한다. 이전 보고서를 현재 통과 결과로 덮어쓰지 않는다.
