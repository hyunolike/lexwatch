import { afterEach, describe, expect, it, vi } from "vitest";
import { intakeStatus, intakeError, decisionReason, eventLabel, intakeFetch, intakePost, findingEvidence } from "./intake";
afterEach(()=>vi.unstubAllGlobals());

it("다른 탭의 쿠키 변경에도 화면 역할을 모든 요청에 고정한다",async()=>{
  const fetchMock=vi.fn().mockImplementation(()=>Promise.resolve(Response.json({})));
  vi.stubGlobal("fetch",fetchMock);vi.stubGlobal("document",{cookie:"lw_role=partner"});
  await intakeFetch("lawyer","");await intakeFetch("lawyer","/some-id");await intakePost("lawyer","/some-id/complete",{version:12});
  expect(fetchMock).toHaveBeenCalledTimes(3);
  for(const [,init] of fetchMock.mock.calls) expect(new Headers(init.headers).get("X-Demo-Role")).toBe("lawyer");
});
it("파트너 검사 근거에 실제 일치 당사자와 기록, 일치 방식을 표시한다",()=>{
  expect(findingEvidence({partyId:"nuri",recordTitle:"consult-1 상담 기록",matchBasis:"확인 당사자 ID 일치"},[{id:"nuri",name:"누리캐피탈",emails:[],aliases:[]}])).toEqual(["누리캐피탈","consult-1 상담 기록","확인 당사자 ID 일치"]);
});

describe("업무지원 표시와 오류 계약", () => {
  it("보류를 수임 불가 확정으로 표시하지 않고 모든 상태를 구분한다", () => {
    expect(intakeStatus("ConflictHold")).toBe("심사 보류");
    expect(intakeStatus("Declined")).toBe("수임 제한");
    expect(intakeStatus("NeedsInformation")).toBe("정보 보완");
    expect(intakeStatus("NeedsReview")).toBe("접수 검토");
    expect(intakeStatus("Assigned")).toBe("담당자 배정");
    expect(intakeStatus("Completed")).toBe("처리 완료");
    expect(intakeStatus("Unknown")).toBe("상태 확인 필요");
  });
  it("오래된 화면에서는 자동 재승인하지 않고 새로 열도록 안내한다", () => {
    expect(intakeError(409,{code:"CHECK_STALE"})).toContain("재검사");
    expect(intakeError(409,{code:"REQUEST_CHANGED"})).toContain("다시");
    expect(intakeError(500,{message:"SQL private data"})).not.toContain("SQL");
    expect(intakeError(403,{})).toContain("역할");
  });
  it("결정 종류에 맞는 서버 사유만 전송한다", () => {
    expect(decisionReason("clear","prior_history_reviewed")).toBe("prior_history_reviewed");
    expect(decisionReason("clear",null)).toBeNull();
    expect(decisionReason("clear","bad")).toBeNull();
    expect(decisionReason("decline",null)).toBe("representation_restricted");
    expect(decisionReason("request_information",null)).toBe("requires_information");
  });
  it("읽음과 접수 처리 이벤트는 별개다", () => {
    expect(eventLabel("assigned")).toBe("담당자 배정");
    expect(eventLabel("request_information")).toBe("정보 보완 요청");
    expect(eventLabel("completed")).toBe("접수 처리 완료");
  });
});
