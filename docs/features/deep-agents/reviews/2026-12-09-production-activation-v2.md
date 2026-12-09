# 출력 보완 후 Deep Agents 운영 전환

**Deep Agents 운영 활성화와 재시작 복구, .NET 단일 초안 저장, 실제 복귀 및 재활성화를 통과했다.**

코드는 [PR #57](https://github.com/hyunolike/lexwatch/pull/57), 기준 SHA는 `b781d9e7a191bd33ac72afd94e41a263fbf6bbe2`다. [main 검사와 코드 배포](https://github.com/hyunolike/lexwatch/actions/runs/48203571828)가 모두 성공했다. 첫 실패 기록은 [이전 검증](2026-12-09-production-activation.md)에 그대로 보존했다.

## 보완과 공급자 선택

Groq가 최종 후보를 `JSON` 도구 호출로 제출하는 경우를 정식 스키마 기반 도구로 처리했다. 부모에만 등록하며 SDK return_direct는 내부 조사 루프만 종료한다. 바깥의 원문과 인용 검증, 제한된 보완과 .NET 저장 및 사람 승인은 유지한다. 일반 JSON 본문 응답도 지원한다. 제출 도구도 도구 8회 예산에 포함한다. [설계](../design.md#운영-출력-호환성-보완-2026-12-09), [독립 범위 검토](2026-12-09-output-submission-review.md)

Cloudflare 사전 확인은 계속 HTTP429/error4006과 일일 무료 할당량 소진을 반환했다. 재시작 때마다 사용할 수 없는 primary를 다시 시도하지 않도록 기존 설정의 `LLM_PROVIDER=auto`를 `groq`로 명시 선택했다. 이미 연결된 키와 기존 `openai/gpt-oss-120b` 모델을 사용했으며 새 키와 과금 변경은 없다. 분석 예산도 바꾸지 않았다. 원래 selector는 별도 운영 기록에 보존했다. 자동 경로로 복원하려면 Cloudflare 정상화 후 검증이 필요하다. 이 설정 동안 자동 공급자 failover는 사용하지 않는다.

수집과 데모 초기화 예약은 원래 `active`임을 저장하고 전환 동안 중지했다. 진행 중인 업무 단계, 실행과 분석 그룹이 모두 0건일 때 설정을 바꾸고 같은 검증 SHA로 재배포했다.

## 실제 서버 재시작과 완료 응답 재사용

운영 API `/analyze`를 실제 Groq로 호출했다. 법령 `008565`, MST `292559`의 제1조 원문만 읽는 공개 자료 프로브다. 법률적 영향이나 정확도 평가는 아니다. 재시작 프로브는 모델 6회 안에서 중단된 호출도 차감하도록 계획 도구를 생략하고 원문 조사를 한 단계 위임했다. 계획 도구 자체는 별도 실제 모델 격리 검사에서 확인했다.

| 항목 | 실제 결과 |
|---|---|
| 분석 ID | `deep-prod-92648ad9128f47e499974e4560a1c3c6` |
| 중단 전 | 자식 원문 저장 완료, HTTP1, 모델3, 도구2, 최종 결과 미완료 |
| 재시작 전 인스턴스 | `srv-dc0ihi6k1f9s7399c1m0-pxjtr` |
| 새 인스턴스 | `srv-dc0ihi6k1f9s7399c1m0-s75vs` |
| 새 프로세스의 결과 | `runtime=deepagents`, `status=ok`, `resumed=true`, 실제 공급자 `groq`, 초안 문장1 |
| 최종 누적 장부 | 모델6, 공급자 시도6, 도구4, 원문 HTTP1 |
| 도구 이력 | `get_article`, `task`, `JSON` |
| 완료 응답 재요청 | HTTP200, 저장된 전체 응답과 같음 |

중단된 모델 시도와 재진입한 부모 task도 장부에서 차감한다. 완료한 자식의 원문 HTTP는 반복하지 않았다. 모든 외부 호출의 정확히 한 번 실행을 보장한다는 의미는 아니다. 저장 전에 끊긴 호출은 반복될 수 있다.

## .NET 자동 재시도와 단일 초안 저장

공개 자료만 쓰는 임시 `IsReplay=true` 실행을 넣고, 첫 시도 동안 분석 잠금을 유지해 `ANALYSIS_BUSY`를 유발했다. 새 단계나 새 입력을 만들지 않고 .NET 자동 재시도가 같은 단계와 고정 입력으로 이어지는지 확인했다.

| 항목 | 결과 |
|---|---|
| 임시 run | `ee6580ca-ed4e-41e9-9fc7-581e1ce2cba1` |
| analyze 단계 | `8b513253-b6dc-4384-a49f-5a0b2cf70dd4` |
| 자동 재시도 | 첫 Attempt1이 `ANALYSIS_BUSY`로 RetryScheduled, Attempt2 Succeeded |
| 입력 | 저장된 InputJson 해시 동일 |
| 저장 결과 | `analysis.runtime=deepagents`, 초안1건 |
| 원문 | 기존 본문70자 유지. 이 짧은 사례는 추가 passage0개 |
| 검토 응답 | 검토 API HTTP200 |
| 후속 검사 | critic_citation, critic_source, critic_judge 모두 Attempt1 Succeeded |
| 사람 승인 | 0건. 승인과 외부 발송은 수행하지 않음 |
| 정리 | 활성 단계와 승인 기록이 없는 해당 임시 실행만 정리 |

이 검사는 긴 원문 passage 확장이나 브라우저 인용 팝업 검사로 계산하지 않는다. 임시 업무 실행은 삭제했지만 분석 체크포인트와 예산 장부는 기존 7일 보존 정책을 따른다.

## 복귀와 재활성화

**최종 운영은 `AGENT_RUNTIME=deepagents`, `LLM_PROVIDER=groq`다.** 같은 SHA로 실제 LangGraph 복귀 후 Deep Agents를 재활성화했다. 복귀 배포는 `dep-dccate8n74is73cqocc0`, 재활성화 배포는 `dep-dccaug3m8hqs739vg1c0`다.

별도 모드 프로브 `deep-mode-53a466f5f3c74bbd8cae6aca24b0551b`를 같은 입력으로 호출했다. graph version은 `deepagents-v1→v1→deepagents-v1`, 모델과 공급자 장부는 각각 `1→2→3`으로 증가했다. 도구는 `1→1→2`였다. 전환으로 예산을 지우거나 다른 모드의 완료 캐시를 사용하지 않았다. 보류를 요청한 프로브이므로 결과 `insufficient_evidence`는 의도한 결과다.

기존에 완료한 원문 분석의 장부와 응답은 모드 프로브 전후 같았다. 재활성화한 새 인스턴스에 원래 완료 요청을 다시 보내 전체 응답이 같고 모델6/공급자6/도구4/HTTP1에서 추가 호출이 없는 것도 확인했다.

`collect`와 `reset-demo` 예약을 원래의 `active`로 복원하고 읽기 결과로 재확인했다. 최종 감사에서 대기·실행·재시도 업무0, 진행 실행0, 분석 그룹0, 임시 업무 실행0이었다. 7일 정리 작업은 계속 활성 상태다.

## 선행 검증과 범위

실제 PostgreSQL Python315개 통과(생략0), 같은 v3 계약40건 모두 통과, PR/main의 .NET/웹/API 계약/Docker 검사와 웹/API/AI 배포 성공. 실제 Groq 격리 계획→위임→원문→후보 제출→검증은 모델6/공급자9/도구4/HTTP1, 단일50.63초로 완료했고 replay도 같았다. 이는 법률 정확도나 평균 성능 수치가 아니다.

512MiB 제한 Linux 컨테이너에서 health, 키 없는 분석, native 후보 제출, DB 저장과 replay가 통과했다. 마지막 실행 최대 RSS는 114,311,168 bytes였다. 잠금 의존성을 호스트 임시 디렉터리에 설치하고 읽기 전용 마운트한 검사이며, 새 이미지 자체의 빌드는 CI가 확인했다. 재시작 전후 해당 Render 인스턴스의 60초 메모리 표본은 88,510,460~104,501,250 bytes였다. 표본 관측이며 순간 최고치나 부하 검사 수치는 아니다. 실제 법률 정확도, 대량 부하와 장기 유휴 성능은 별도 검증 대상이다.
