# Deep Agents SDK 확인

- 확인일: 2026-12-09
- 상태: 공식 문서, PyPI 메타데이터와 배포 소스 확인. 의존성 설치와 실행 실험은 설계 승인 이후.

## 확인한 자료

- [Deep Agents 개요](https://docs.langchain.com/oss/python/deepagents/overview)
- [구성 변경](https://docs.langchain.com/oss/python/deepagents/customization)
- [가상 파일 저장소](https://docs.langchain.com/oss/python/deepagents/backends)
- [하위 에이전트](https://docs.langchain.com/oss/python/deepagents/subagents)
- [PyPI 패키지 정보](https://pypi.org/project/deepagents/0.7.46/)

PyPI의 확인 당시 버전은 `0.7.46`이다. Python 3.11 이상이 필요하며 이 프로젝트의 Python 3.12와 버전 조건이 겹친다. 배포 소스의 SHA-256은 `414ab90f0a04c1828fab299a430bb2d282af2ec7edf56099bbaa9a14ee34db72`다. 버전 조건 일치는 실제 설치·실행 호환성의 검증 결과가 아니다.

필수 의존성에는 `langchain>=1.5.2,<2`, `langchain-core>=1.9.1,<2`, `langgraph>=1.2.25,<2`, `langchain-anthropic`, `langchain-google-genai`, `langsmith` 등이 있다. 현재 고정된 `langgraph==1.2.25`는 선언된 조건에 포함된다. 의존성과 이미지 크기, 메모리, 공급자 어댑터의 호환성은 실제 설치 후 측정해야 한다.

## SDK 소스에서 확인한 연결점

- `create_deep_agent`는 초기화된 `BaseChatModel`, 도구, middleware, `state_schema`, `backend`, 하위 에이전트와 `checkpointer`를 받으며 컴파일된 LangGraph를 반환한다.
- 기본 `StateBackend`는 분석 thread의 그래프 상태에 파일을 두며, 별도 host filesystem backend나 sandbox를 연결하지 않아도 동작한다.
- 동기 기본 하위 에이전트는 자동으로 추가될 수 있다. 이를 막는 공식 설정은 모델 하네스 프로필의 `general_purpose_subagent.enabled=False`다. 사용자 지정 하위 에이전트의 middleware는 주 에이전트 설정이 자동 상속된다고 가정할 수 없다.
- 파일 도구 제한은 사용자 지정 `FilesystemMiddleware`의 도구 허용 목록과 backend 정책으로 구현한다. 도구를 모델에게 숨기는 것만으로 실제 실행 권한 검사까지 완료됐다고 보지 않는다.
- `CompiledSubAgent`는 직접 구성한 그래프를 받을 수 있다. 동기 task 도구는 일부 예약 키와 private 상태를 제외한 변경된 사용자 상태를 부모에 돌려준다. 따라서 근거와 호출 기록은 private로 표시하지 않은 명시적 공유 상태와 충돌 검사 병합이 필요하다.
- 작업 계획은 명시적으로 Todo middleware를 구성한다. 라이브러리의 이름이나 기본 프롬프트만으로 계획이 관찰된다고 주장하지 않는다.

## 기존 코드에서 확인한 주의점

- [privacy.py](../../../ai/app/agent/privacy.py)는 JSON 형태가 아닌 객체를 거절한다. SDK의 메시지 객체를 그대로 넘기면 저장이 실패한다. 공개 직렬화 계층과 복구 codec의 왕복 검사가 필요하다.
- [checkpoints.py](../../../ai/app/agent/checkpoints.py)는 채널 값뿐 아니라 pending writes와 메타데이터도 검사한다. 이 경계를 부모와 자식 그래프에서 유지해야 한다.
- [runtime.py](../../../ai/app/agent/runtime.py), [loop.py](../../../ai/app/agent/loop.py), [main.py](../../../ai/app/main.py)는 현재 `langgraph`만 영속 모드로 인식한다. 새 모드가 모두 같은 경계에 연결돼야 한다.
- [.NET 분석 단계](../../../backend/src/LexWatch.Api/Workflow/Steps/AnalyzeStep.cs)는 이력 요약에 허용하는 runtime 값이 제한돼 있다. Python 응답에 값만 추가해서는 이력에 나타나지 않는다.

## 구현 전에는 확인되지 않은 것

공급자별 도구 메시지 변환과 호출 연결, 중첩된 하네스 및 하위 에이전트의 checkpoint namespace 재개, 제한 backend와 상태 reducer의 실행 호환성, 512MiB 운영 서비스에서의 메모리 여유는 아직 실험하지 않았다. 모두 구현 및 운영 활성화의 필수 검증 항목으로 둔다.
