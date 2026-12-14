import { afterEach, expect, it, vi } from "vitest";
import { clearPending, completionLink, loadPending, makePending, savePending, taskError, taskFetch, taskPost, taskQuery, taskFieldDifferences, type TaskCreate } from "./responseTasks";

afterEach(() => vi.unstubAllGlobals());
const body: Omit<TaskCreate, "requestId"> = { reviewId: "review-1", draftVersion: 1, contextVersion: "hash", title: "가상 업무", description: "", assigneeId: null, dueOn: null, applicationOn: null, applicationNote: null, applicationEvidenceId: null, evidenceIds: ["law:1"] };
it("쿠키가 바뀌어도 읽기와 쓰기에 화면 역할을 고정한다", async () => {
  const fetch = vi.fn().mockResolvedValue(Response.json({})); vi.stubGlobal("fetch", fetch); vi.stubGlobal("document", { cookie: "lw_role=partner" });
  await taskFetch("lawyer", ""); await taskPost("lawyer", "/id/update", { version: 3 });
  for (const [, init] of fetch.mock.calls) { expect(new Headers(init.headers).get("X-Demo-Role")).toBe("lawyer"); expect(init.cache).toBe("no-store"); }
});
it("TASK_BUSY 503과 실제 잠든 서버를 구분한다", async () => {
  const fetch = vi.fn().mockResolvedValueOnce(Response.json({ code: "TASK_BUSY" }, { status: 503 })).mockResolvedValueOnce(new Response("starting", { status: 503 })); vi.stubGlobal("fetch", fetch);
  expect(await taskFetch("lawyer", "")).toMatchObject({ waking: false, status: 503, data: { code: "TASK_BUSY" } });
  expect(await taskFetch("lawyer", "")).toEqual({ waking: true });
});
it("결과가 불명확한 제출은 입력 변경과 독립된 같은 UUID와 본문으로 복구한다", () => {
  const storage = new Map<string, string>(); vi.stubGlobal("sessionStorage", { getItem: (k: string) => storage.get(k), setItem: (k: string, v: string) => storage.set(k, v), removeItem: (k: string) => storage.delete(k) });
  const input = { ...body, evidenceIds: ["law:1"] }; const pending = makePending("lawyer", input, () => "same-request");
  input.title = "수정한 내용"; input.evidenceIds.push("other");
  expect(savePending(pending)).toBe(true); expect(loadPending("partner", "review-1")).toBeNull();
  expect(loadPending("lawyer", "review-1")?.body).toMatchObject({ title: "가상 업무", requestId: "same-request", evidenceIds: ["law:1"] });
  clearPending("lawyer", "review-1", "same-request"); expect(loadPending("lawyer", "review-1")).toBeNull();
});
it("이전 생성의 늦은 응답이 새 요청의 복구 정보를 지우지 않는다", () => {
  const storage = new Map<string, string>(); vi.stubGlobal("sessionStorage", { getItem: (k: string) => storage.get(k), setItem: (k: string, v: string) => storage.set(k, v), removeItem: (k: string) => storage.delete(k) });
  savePending(makePending("lawyer", body, () => "new-request"));
  clearPending("lawyer", "review-1", "old-request");
  expect(loadPending("lawyer", "review-1")?.body.requestId).toBe("new-request");
});
it("충돌 비교는 제목과 기한 이외에 담당자와 적용일 근거도 빠짐없이 보여 준다", () => {
  const changes = taskFieldDifferences(body, { ...body, assigneeId: "demo-finance", applicationOn: "2027-01-01", applicationNote: "부칙 확인", applicationEvidenceId: "law:other" });
  expect(changes.map(c => c.key)).toEqual(["assigneeId", "applicationOn", "applicationNote", "applicationEvidenceId"]);
});
it("브라우저 저장 거절은 생성 시도를 깨뜨리지 않는다", () => {
  vi.stubGlobal("sessionStorage", { getItem: () => { throw Error(); }, setItem: () => { throw Error(); } });
  expect(savePending(makePending("lawyer", body, () => "id"))).toBe(false); expect(loadPending("lawyer", "review-1")).toBeNull();
});
it("초기화와 충돌에서 재시도 판단을 돕고 서버 예외를 노출하지 않는다", () => {
  expect(taskError(404, {})).toContain("초기화"); expect(taskError(409, { code: "TASK_CHANGED" })).toContain("최신");
  expect(taskError(500, { message: "SQL secret" })).not.toContain("SQL");
  expect(taskQuery({ reviewId: "a&b", offset: 0, group: null })).toBe("?reviewId=a%26b&offset=0");
});
it("완료 근거는 사용자 정보 없는 HTTPS만 링크로 연다", () => {
  for (const value of ["javascript:alert(1)", "https://user:secret@a.test", "http://a.test", "https://a.test/ a"]) expect(completionLink(value)).toBeNull();
  expect(completionLink("https://a.test/proof")).toBe("https://a.test/proof");
});
