# Gmail 체험 구현과 연결 검증

- 범위: 사용자가 승인한 가상 모드 및 본인 Gmail 고정 시험 메일의 20분 임시 체험
- 상태: 구현과 로컬 검증 완료. 독립 최종 검토 지적 사항의 수정·검증 완료. 배포와 Google Web OAuth 설정 및 최종 동의는 진행 중
- 브랜치: `feat/gmail-experience`
- 코드: `e70a40c` 임시 세션·Gmail 어댑터, `6266760` 발송 장부·개인 접수, `c8570f9` 표준 OIDC·서버 경유, `c339172` 화면

## 자동 검사

| 범위 | 실행 및 확인 결과 |
|---|---|
| .NET 전체 | 실제 loopback PostgreSQL에서 `Category!=eval`, 455 통과, 실패 0, 생략 0 |
| 임시 세션과 Gmail HTTP | 만료·로그아웃·재시작·100세션 상한, 요청별 Bearer, self MIME, 한 번 send, 정확한 Message-ID 검색과 INBOX/마커/주소 대조, 400/401/403/429/500/타임아웃과 잘못된 JSON |
| 한도와 개인 상태 | 동시 16건 중 10건만 장부 예약, 동일 키 한 번, 재연결 뒤 재사용 거절, 24시간 정리, 미수신 시 접수 없음, 로그아웃 중 세션 부활 없음, 공개 초기화 분리, 가상 심사·보완·읽음·완료 |
| OIDC와 API | 가짜 discovery·RSA 서명·backchannel로 정상 code, PKCE와 고정 callback, state·nonce·audience·issuer·만료·서명 위조 거절, 다른 브라우저와 재사용 거절, 이메일 미확인·허용 계정 밖·부분 권한 거절 |
| 웹 서버 경유 | 16개 검사: 허용 경로·메서드, 인코딩 경로, 외부 Location, 다중 Set-Cookie, 공개 역할·Authorization 제거, 동일 출처와 요청 크기, no-store |
| 웹 전체 | Vitest 400 통과, CSS 13 통과, TypeScript·ESLint·Next.js 운영 빌드 통과 |
| AI 회귀와 계약 | 실제 PostgreSQL을 사용하는 Python 315 통과. OpenAPI와 생성 C# 클라이언트 일치 |
| API Docker | 운영 이미지 빌드 통과 |
| 웹 Docker | 로컬 Docker 디스크의 ENOSPC로 실패했으나 [초기 브랜치 CI](https://github.com/hyunolike/lexwatch/actions/runs/48300429559)의 깨끗한 러너에서 API·AI·웹 Docker 3종 모두 통과. 검토 수정 커밋의 CI도 병합 전 확인 |

초기 실패 검사 후 구현을 추가했다. Gmail 400과 배열 JSON, 웹 경유의 502 발송 결과 미확인, 처음 방문과 연결 만료 구분도 실패를 확인한 뒤 수정했다. 로컬 CSS 검사의 포트 사용이 샌드박스로 거절돼 승인된 환경에서 재실행했으며 13개가 통과했다.

## 브라우저 검증

실제 Next.js 경유 경로와 .NET API·PostgreSQL을 사용하고 Gmail 부분만 로컬 WAF/Kestrel의 가짜 공급자로 대체했다. 이 검증 서버와 세션 발급은 버전 관리 대상이 아닌 작업용 파일이며 제품 코드에 우회 로그인이나 가짜 공급자 경로를 추가하지 않았다.

- 미연결 안내, 넓은 Gmail 읽기 권한과 테스트 사용자 제한, 20분 및 재시작 제약 확인
- 390px 다크 모드에서 본인 주소와 고정 미리보기 표시, 가로 넘침 없음
- 발송 확인 창의 최초 포커스는 취소, Tab과 Enter로 확인. 공급자 send 호출은 1회
- Sent 상태에서는 개인 접수와 알림 없음. 별도 수신본이 INBOX에서 확인된 뒤 가상 접수 생성
- 개인 화면의 진행 심사로 담당자 배정, 알림 읽음 후에도 배정 상태 유지, 별도 완료 처리
- 세션 제거 뒤 401에서 실제 주소와 개인 접수 표시 삭제 및 재연결 안내
- 가상 모드로 이동해 기존 역할 기반 접수 화면 유지 확인
- 처음 방문한 브라우저에는 만료된 연결이 있다고 안내하지 않는 것을 재확인

## 실제 Google 설정과 운영

| 항목 | 상태 |
|---|---|
| 전용 Cloud 프로젝트 | `lexwatch-mail-trial-261209` 생성, Gmail API 활성화. 다른 프로젝트와 과금 연결 변경 없음 |
| Web OAuth / Testing 사용자 | 설정 전 |
| API·웹 서버 환경변수 | 전용 gateway, HMAC 키와 origin 준비. 실제 모드는 false이며 Google 값은 설정 전 |
| PR·CI·운영 배포 | 진행 전 |
| 계정 소유자의 최종 Google 동의 | 수행 전 |
| 실제 self 메일 1건 발송·INBOX·개인 접수 | 수행 전 |

가짜 공급자 검사를 실제 Google 송수신 성공으로 해석하지 않는다. 실제 토큰과 계정 주소, 메일 원문은 이 문서에 기록하지 않는다. 운영 확인 뒤 상태와 증거 링크만 갱신한다.

[독립 최종 검토 및 한 번의 수정 기록](2026-12-09-final-review.md). 실제 프레임워크 nonce 쿠키의 TypeScript BFF 왕복을 통과했고, 브라우저에서도 SendUnknown 경고의 새로고침 유지와 지연된 자동 수신 조회 중 logout204 및 이전 조회401, 개인 정보 표시 삭제를 확인했다.
