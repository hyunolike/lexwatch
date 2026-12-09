# Gmail 실제 송수신 체험 사전 조사

조사일: 2026-12-09. 제품 구현과 계정 동의 전 자료다. 개인 메일 본문은 읽지 않았고 연결 계정의 프로필과 Cloud 프로젝트 이름만 확인했다.

## 권한과 동의

Google은 `gmail.send`를 발송 권한으로, `gmail.readonly`를 메일 읽기 권한으로 분류한다. 각각 sensitive와 restricted 범주다. 앱이 조회 대상을 시험 메시지로 제한해도 OAuth 읽기 권한 자체가 특정 라벨이나 특정 메시지로 축소되지는 않는다. [Gmail API 권한](https://developers.google.com/workspace/gmail/api/auth/scopes)

서버 OAuth는 클라이언트 정보와 콜백 주소, 인가 코드 교환이 필요하다. state와 토큰 만료·철회를 처리해야 한다. 외부 앱의 Testing 상태에서 offline refresh token은 일반적으로 7일 만료 제한이 있으므로, 임시 체험에서는 offline 권한과 장기 토큰을 요청하지 않는 방향을 제안한다. [서버 OAuth](https://developers.google.com/identity/protocols/oauth2/web-server), [토큰 만료](https://developers.google.com/identity/protocols/oauth2)

제한 권한을 쓰는 공개 앱에는 검증과 보안 평가가 요구될 수 있다. Google은 개인용·개발·조직 내부 등의 예외도 설명하므로 실제 대상과 배포 상태를 구분해야 한다. 개인 테스트 예외를 공개 다중 사용자 서비스 승인으로 해석하지 않는다. [제한 권한 검증과 예외](https://developers.google.com/identity/protocols/oauth2/production-readiness/restricted-scope-verification)

Web OAuth client는 Google Auth Platform에서 앱 유형과 허용 출처, 정확한 콜백 주소를 등록해야 한다. 이미 연결된 대화용 Gmail 도구는 제품 서버에 설치할 Web OAuth client나 토큰을 제공하지 않는다. [Google Web client 설정](https://developers.google.com/identity/oauth2/web/guides/get-google-api-clientid), [인증 정보 생성](https://developers.google.com/workspace/guides/create-credentials)

## 수신 확인과 상시 수집의 차이

Gmail은 초기 동기화, history 기반 증분 동기화와 push 알림을 지원한다. 오래된 historyId는 404로 만료될 수 있어 전체 동기화 복구가 필요하다. 이는 상시 업무메일 수집에 필요한 별도 책임이다. 첫 임시 체험은 이 앱이 만든 특정 메시지의 전달만 확인해 전체 메일함 수집과 구분한다. [동기화](https://developers.google.com/workspace/gmail/api/guides/sync), [push 알림](https://developers.google.com/workspace/gmail/api/guides/push)

## 기존 프로젝트와 작업 환경

공개 접수는 가상 역할 헤더와 공용 샘플 관계를 사용한다. 실제 토큰과 주소를 기존 공개 엔티티에 저장할 수 없으며 별도 소유자 세션과 응답이 필요하다. 현재 Next.js는 Netlify, .NET은 Render여서 브라우저가 API 출처의 쿠키에 직접 의존하는 대신 같은 출처 서버 경유를 검토한다.

기존 업무 위키의 `topics/oauth2.md`와 인증 구현 기록을 확인했다. 실제 Google 계정 정보와 기존 다른 Cloud 프로젝트 이름은 공개 저장소에 기재하지 않는다. 기존 프로젝트의 OAuth 설정과 키도 이 기능에 전용하지 않는다.
