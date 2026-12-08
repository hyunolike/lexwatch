# LangGraph 운영 전환 기록

- 사용자 요청: 운영 전환
- 코드 기준: [PR #48](https://github.com/hyunolike/lexwatch/pull/48), `ccedf352bd0bd51652acadc141e2e7ad985b3dd4`
- 현재 기록 단계: 운영 전환 완료. 재시작 복구, .NET 워커 자동 재시도, 실제 legacy 복귀와 LangGraph 재활성화 검증 완료.

## 준비와 권한

기존 업무 DB의 `agent_runtime` 스키마를 관리 계정으로 초기화했다. Render AI에는 별도 로그인 역할 `lexwatch_agent_runtime`의 연결만 설정했다. 역할 연결 상한은 6개이고, 런타임 풀 상한은 인스턴스마다 2개이며 분석마다 잠금 연결 1개가 추가된다. 준비 시점 DB는 최대 연결 60개 중 17개를 사용했다.

서비스 역할이 업무 `StepRuns`를 읽을 수 없고, `agent_runtime`에 객체를 만들 수 없으며, `checkpoint_migrations`를 읽을 수 없음을 실제 권한 조회로 확인했다. DB 관리 자격증명은 AI 서비스에 추가하지 않았다. 비밀값은 이 기록에 포함하지 않는다.

Supabase 세션 풀러에서 시작 옵션과 프로토콜 PID에 관한 두 호환성 문제를 발견했다. 전환 전에 수정하고 Python 전체 271개와 독립 재검토를 통과했다. [문제 재현과 검토](2026-12-08-session-pooler-review.md), [병합 커밋 CI](https://github.com/hyunolike/lexwatch/actions/runs/48006168064)

## 실제 공급자 검증

모델은 기존 운영 설정의 Cloudflare Workers AI를 사용했다. Groq 전환 경로는 설정을 유지했으나 이번 검증에서 장애를 강제로 만들어 실호출하지는 않았다.

| 검사 | 관찰 결과 |
|---|---|
| 실제 법령 조회 | 평생교육법 시행규칙 `008565`, MST `292559`의 제1조를 조회 |
| 판례 상세 권한 | 실제 OC로 판례 `621909` 본문 15,189자 취득 |
| 행정규칙 상세 권한 | 실제 OC로 행정규칙 `2100000271296` 본문 3,086자 취득 |
| 격리 환경 프로세스 종료 | 도구 조회 완료 후 실제 프로세스를 강제 종료. 새 프로세스가 `resumed=true`, 조회 1건을 유지하며 `ok` 초안 1문장 완료 |
| 격리 환경 legacy 복귀 | 같은 공개 입력으로 legacy 분석이 `ok` 초안 1문장을 반환 |
| 운영 재시작 복구 | `rollout-prod-2f84191d5e844a4aac6051f739c15272`의 도구 1건 완료, 결과 미완료를 확인한 뒤 요청을 끊고 Render AI 재시작 |
| 새 운영 인스턴스 | 이전 `znm7r`에서 새 `zvv7s`로 교체됨을 확인. 새 인스턴스에서 동일 분석이 HTTP 200, `runtime=langgraph`, `resumed=true`, `SUPPORTED`, 초안 1문장 반환 |
| 도구와 완료 응답 재사용 | 운영 재개 후 도구 기록은 1건. 완료 요청을 다시 보내도 같은 JSON 응답 반환 |

새 인스턴스가 준비된 뒤 health 요청은 144ms였고 재개 및 완료 응답 재사용 요청의 합은 12,943ms였다. 이 값은 Render 무료 서비스가 장시간 유휴로 잠든 뒤의 전체 기동 시간을 측정한 것이 아니다.

## .NET 워커와 원문 저장

기존 업무 데이터와 구분되는 `[운영 전환 검증]` 임시 재현 실행을 만들었다. 기존 검토를 재실행하거나 승인하지 않았다. 분석 ID와 같은 자문 잠금을 별도 세션에서 잠시 보유해 AI가 `ANALYSIS_BUSY`를 반환하도록 했다. 워커가 자동으로 재시도하는 동안 같은 StepRun ID와 고정 `InputJson`이 유지되는지 확인했다.

1. 긴 원문 사례: 단계 `28fd8ab6-7b12-42e9-aa9e-638e2a765f0b`가 첫 시도에서 경합 오류를 받고 두 번째 시도에 `NeedsReview`로 끝났다. 잘린 입력으로 표시한 사례에 대해 `UNCERTAIN`을 유지했고 초안은 만들지 않았다. 기존 본문 240자는 그대로 두고 1,360자의 추가 원문 구절 1개를 저장했다. 검토 API도 같은 추가 구절을 HTTP 200으로 반환했다. 초안이 없어 인용 패널에서 추가 원문을 여는 UI 동작은 이 운영 사례로 확인하지 않았다.
2. 정상 완료 사례: 단계 `4e234099-ae5e-4360-b239-d8ba502341ae`가 같은 경합 오류 후 두 번째 시도에 성공했다. `runtime=langgraph`, 초안 버전 1개, 고정 입력 유지와 검토 API의 HTTP 200을 확인했다.

두 임시 실행과 별도로 만든 법령 행은 활성 단계나 승인 기록이 없음을 확인한 뒤 삭제했다. 대응하는 공개 분석 체크포인트는 7일 보존 정책으로 정리한다. 실제 고객 안내를 승인하거나 발송하지 않았다.

## 정리 예약

Supabase의 `pg_cron`을 사용해 관리 역할이 매일 UTC `19:35`에 `agent_runtime.prune_expired()`를 실행하도록 설정했다. 기본 시간대가 UTC/GMT이면 KST 04:35다. 함수는 기존 Python 관리 명령과 같이 7일이 지난 분석의 체크포인트와 장부만 지우고, 해당 분석의 자문 잠금을 얻지 못하면 다음 실행으로 미룬다. 업무 테이블은 정리 대상이 아니다. 함수는 호출자의 권한으로 실행하고 PUBLIC 실행 권한을 제거했다.

격리 DB에서 만료 데이터 삭제, 잠긴 만료 데이터 보존과 새 데이터 보존을 확인했다. 독립 운영 SQL 검토가 지적한 오래된 후보의 재생성 경합을 막기 위해 잠금 획득 직후 존재 여부와 보존 기한을 다시 검사했다. 수정 SQL 재검토에 남은 지적은 없었다. 운영에서 임시 예약을 실제 실행해 `succeeded`를 확인한 뒤 임시 예약은 제거하고 일일 예약만 유지했다. 운영 최초 수동 실행의 삭제 수는 0건이었다. 예약 시간대는 `GMT`, 일일 작업 ID는 1이다.

## 실제 롤백과 최종 상태

1. 활성 업무 단계가 0개임을 확인하고 운영 AI를 `legacy`로 설정해 `dep-dcbqp3om7kps73d5cpqg`로 재배포했다. 같은 공개 입력의 실제 Cloudflare 분석이 HTTP 200과 `ok`를 반환했다. 기존 분석 장부의 도구 1회, HTTP 1회, 모델 4회, 공급자 시도 4회는 바뀌지 않았고 체크포인트도 보존됐다.
2. `langgraph`로 복귀해 `dep-dcbqq8s9v7es73c9b1cg`를 배포했다. 동일 분석 ID와 고정 입력을 다시 보내 이전의 완료 JSON이 그대로 반환되고 위 호출 수가 증가하지 않음을 확인했다.
3. 최종 API와 AI live 배포의 SHA는 모두 `ccedf352bd0bd51652acadc141e2e7ad985b3dd4`였다. API 배포는 `dep-dcbqkc6q1p3s73biieng`다. 이 문서 후속 변경의 배포는 GitHub Actions 이력에서 별도로 확인한다.
4. 최종 점검에서 활성 단계, 진행 중인 실행, 분석 중인 그룹과 임시 검증 업무 행은 모두 0개였다. 업무 DB 연결은 상한 60개 중 20개, 공개 분석 장부는 3개였다. 서비스 역할은 정리 함수도 실행할 수 없고 `public.analyses`는 남아 있지 않았다.
5. collect와 reset-demo를 다시 활성화했고 CI도 active임을 확인했다. 재시작 검증 인스턴스의 1분 간격 메모리 표본은 약 93~99MiB였고 한도는 512MiB다. 이는 부하 시험의 최대치가 아니다.

## 운영 정리 SQL

정리 함수의 운영 SQL은 아래에 보존한다. Supabase Cron 설치는 공식 절차를 따르고, 이 SQL은 관리 역할로 실행한다. 함수 교체와 예약은 런타임 서비스 역할의 작업이 아니다.

<details>
<summary>운영 정리 함수와 예약 SQL</summary>

```sql
CREATE OR REPLACE FUNCTION agent_runtime.prune_expired()
RETURNS integer LANGUAGE plpgsql SECURITY INVOKER
SET search_path=pg_catalog,agent_runtime AS $function$
DECLARE candidate_id text; removed integer := 0;
BEGIN
  FOR candidate_id IN SELECT analysis_id FROM agent_runtime.analyses WHERE created_at < now()-interval '7 days'
  LOOP
    IF NOT pg_try_advisory_xact_lock(hashtextextended(candidate_id,0)) THEN CONTINUE; END IF;
    IF NOT EXISTS (SELECT 1 FROM agent_runtime.analyses WHERE analysis_id=candidate_id AND created_at < now()-interval '7 days') THEN CONTINUE; END IF;
    DELETE FROM agent_runtime.checkpoint_writes WHERE split_part(thread_id,':',2)=candidate_id;
    DELETE FROM agent_runtime.checkpoint_blobs WHERE split_part(thread_id,':',2)=candidate_id;
    DELETE FROM agent_runtime.checkpoints WHERE split_part(thread_id,':',2)=candidate_id;
    DELETE FROM agent_runtime.analyses WHERE analysis_id=candidate_id;
    removed := removed + 1;
  END LOOP;
  RETURN removed;
END;
$function$;
REVOKE ALL ON FUNCTION agent_runtime.prune_expired() FROM PUBLIC;
SELECT cron.schedule(
  'lexwatch-agent-prune', '35 19 * * *',
  'SELECT agent_runtime.prune_expired();'
);
```

</details>

## 남은 측정과 적용 범위

- 이번 결과는 단일 운영 인스턴스와 소수의 공개 법령 입력을 확인한 것이다. 다중 인스턴스 부하나 실제 모델의 법률 정확도 벤치마크가 아니다.
- 무료 서비스의 장시간 유휴 후 첫 응답 시간은 추가 관찰 대상이다. 재시작 복구 검증과 혼동하지 않는다.
- 분석 중 저장 전에 완료된 외부 호출은 반복될 수 있다. 정확히 한 번 호출을 보장하지 않는다.
- 사람 승인과 업무 상태의 정본은 계속 .NET이다. 검토 채팅의 질문과 답변에는 체크포인터를 사용하지 않는다.
