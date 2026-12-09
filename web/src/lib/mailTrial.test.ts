import { afterEach, expect, it, vi } from "vitest";
import { MailTrialClient, MailTrialError, mailStateLabel, shouldPollReceipt, trialErrorMessage, hasUnconfirmedSend, TRIAL_COPY } from "./mailTrial";
afterEach(() => vi.unstubAllGlobals());
it("disconnect is sent even during a slow receipt poll and invalidates its response", async () => {
  let finish!: (r: Response) => void;
  const fetcher = vi.fn().mockImplementationOnce(() => new Promise<Response>(resolve => { finish = resolve; })).mockResolvedValueOnce(new Response(null,{status:204}));
  vi.stubGlobal("fetch",fetcher);const expired=vi.fn();const client=new MailTrialClient(expired);client.attach("csrf");
  const pending=client.request("/runs/id/check",{method:"POST"});await client.disconnect();
  expect(fetcher.mock.calls[1][0]).toBe("/api/mail-trial/logout");expect(expired).toHaveBeenCalledWith(true);
  finish(Response.json({mailState:"Received"}));await expect(pending).rejects.toMatchObject({status:401});
});
it("unresolved SendUnknown survives reload and warns before an additional send", () => {
  expect(hasUnconfirmedSend([{mailState:"SendUnknown"}],false)).toBe(true);
  expect(hasUnconfirmedSend([{mailState:"Received"}],true)).toBe(true);
  expect(hasUnconfirmedSend([{mailState:"Received"}],false)).toBe(false);
});

it("real delivery and fictional relationship checks have distinct labels", () => {
  expect(mailStateLabel("Sent")).toContain("수신 미확인");
  expect(mailStateLabel("Received")).toContain("INBOX");
  expect(mailStateLabel("SendUnknown")).toContain("결과 미확인");
  expect(TRIAL_COPY.relationship).toContain("가상");expect(TRIAL_COPY.permission).toContain("전체");
});
it("uses only same-origin credentials and the session CSRF, ignoring public demo role", async () => {
  const fetcher = vi.fn().mockResolvedValue(Response.json({ mailState: "Sent" }));vi.stubGlobal("fetch", fetcher);
  vi.stubGlobal("document", { cookie: "lw_role=partner" });
  const client = new MailTrialClient(vi.fn()); client.attach("private-csrf");
  await client.request("/send", { method: "POST", body: { requestId: "fixed-key", scenarioId: "new-clear" } });
  const [url, init] = fetcher.mock.calls[0];expect(url).toBe("/api/mail-trial/send");expect(init.credentials).toBe("same-origin");
  const headers = new Headers(init.headers);expect(headers.get("X-Mail-Trial-CSRF")).toBe("private-csrf");expect(headers.get("X-Demo-Role")).toBeNull();
  expect(fetcher).toHaveBeenCalledTimes(1);
});
it("a lost send response never triggers automatic resend", async () => {
  const fetcher = vi.fn().mockRejectedValue(new Error("private-network-detail"));vi.stubGlobal("fetch", fetcher);
  const client = new MailTrialClient(vi.fn());client.attach("csrf");
  await expect(client.request("/send", { method: "POST", body: {} })).rejects.toMatchObject({ code: "MAIL_TRIAL_SEND_UNCONFIRMED" });
  expect(fetcher).toHaveBeenCalledTimes(1);expect(trialErrorMessage(new Error("private-network-detail"))).not.toContain("private-");
});
it("a gateway failure after send remains an uncertain outcome", async () => {
  const fetcher = vi.fn().mockResolvedValue(Response.json({ code: "MAIL_TRIAL_UNAVAILABLE" }, { status: 502 }));vi.stubGlobal("fetch", fetcher);
  const client = new MailTrialClient(vi.fn());client.attach("csrf");
  await expect(client.request("/send", { method: "POST", body: {} })).rejects.toMatchObject({ code: "MAIL_TRIAL_SEND_UNCONFIRMED" });
  expect(fetcher).toHaveBeenCalledOnce();
});
it("401 clears session ownership and late responses cannot restore private data", async () => {
  const expire = vi.fn();let finish!: (r: Response) => void;
  const fetcher = vi.fn().mockImplementationOnce(() => new Promise<Response>(resolve => { finish = resolve; }))
    .mockResolvedValueOnce(Response.json({ code: "MAIL_TRIAL_EXPIRED" }, { status: 401 }));vi.stubGlobal("fetch", fetcher);
  const client = new MailTrialClient(expire);client.attach("csrf");const late = client.request("/runs");
  await expect(client.request("/session")).rejects.toMatchObject({ status: 401 });expect(expire).toHaveBeenCalledTimes(1);
  finish(Response.json({ runs: [{ id: "private-old-run" }] }));await expect(late).rejects.toBeInstanceOf(MailTrialError);
  await expect(client.request("/send", { method: "POST", body: {} })).rejects.toMatchObject({ status: 401 });expect(fetcher).toHaveBeenCalledTimes(2);
});
it("Google reconnect failures also clear the client state", async () => {
  vi.stubGlobal("fetch", vi.fn().mockResolvedValue(Response.json({ errorCode: "GMAIL_RECONNECT_REQUIRED" })));
  const expired = vi.fn();const client = new MailTrialClient(expired);client.attach("csrf");
  await expect(client.request("/runs/one/check", { method: "POST" })).rejects.toMatchObject({ status: 401 });expect(expired).toHaveBeenCalledOnce();
});
it("distinguishes a guest from a connection that just expired", () => {
  const expired = vi.fn();const client = new MailTrialClient(expired);
  client.clear();expect(expired).toHaveBeenLastCalledWith(false);
  client.attach("csrf");client.clear();expect(expired).toHaveBeenLastCalledWith(true);
});
it("receipt polling stops at two minutes, expiry, or a final mail state", () => {
  const createdAt = "2026-12-09T00:00:00Z";const start = Date.parse(createdAt);
  expect(shouldPollReceipt({ mailState: "Sent", createdAt }, start + 119000, start + 1200000)).toBe(true);
  expect(shouldPollReceipt({ mailState: "SendUnknown", createdAt }, start + 120000, start + 1200000)).toBe(false);
  expect(shouldPollReceipt({ mailState: "Received", createdAt }, start + 1000, start + 1200000)).toBe(false);
  expect(shouldPollReceipt({ mailState: "Sent", createdAt }, start + 1000, start + 1000)).toBe(false);
});
