import type { IntakeDetail, IntakeNotice } from "./intake";

export type MailState = "Sending" | "Sent" | "SendUnknown" | "Failed" | "Received";
export interface MailTrialRun { id: string; requestId: string; scenarioId: string; title: string; mailState: MailState; createdAt: string; checkedAt: string | null; errorCode: string | null; errorMessage: string | null; remainingAttempts: number | null; intake: IntakeDetail | null }
export interface MailTrialList { runs: MailTrialRun[]; notices: IntakeNotice[] }
export interface MailTrialSession { email: string; csrf: string; expiresAt: string; remainingAttempts: number; samples: { scenarioId: string; title: string; subject: string; body: string }[] }
export interface MailTrialConfig { ready: boolean; sessionMinutes: number; dailyAttempts: number; testAccountsOnly: boolean }
export const TRIAL_COPY = {
  relationship: "메일 발송과 INBOX 수신은 실제 Gmail에서 확인합니다. 의뢰인, 사건과 관계 검사는 가상 자료이며 실제 고객 확인이나 수임 승낙이 아닙니다.",
  permission: "Google 동의 화면의 Gmail 읽기 권한은 메일함 전체를 읽을 수 있는 범위입니다. LexWatch는 이 체험에서 만든 시험 메일의 수신 여부만 조회하며 다른 메일과 첨부를 가져오지 않습니다.",
  expiry: "연결은 최대 20분입니다. 만료, 연결 종료나 서버 재시작 후 개인 체험 기록이 사라집니다. Gmail에 도착한 메일과 Google에서 허용한 권한은 그대로 남습니다.",
};
export const mailStateLabel = (state: string) => ({ Sending: "발송 처리 중", Sent: "발송됨 · 수신 미확인", SendUnknown: "발송 결과 미확인", Failed: "발송 실패", Received: "INBOX 수신 확인" }[state] ?? "상태 확인 필요");
export function shouldPollReceipt(run: Pick<MailTrialRun, "mailState" | "createdAt">, now: number, expiresAt: number) {
  return ["Sent", "SendUnknown"].includes(run.mailState) && now < expiresAt && now - Date.parse(run.createdAt) < 120_000;
}
export const hasUnconfirmedSend = (runs: Pick<MailTrialRun, "mailState">[], lostResponse: boolean) => lostResponse || runs.some(run => run.mailState === "SendUnknown" || run.mailState === "Sending");
export class MailTrialError extends Error {
  constructor(public status: number, public code: string, message: string) { super(message); }
}
export function trialErrorMessage(error: unknown) {
  if (!(error instanceof MailTrialError)) return "연결 처리를 완료하지 못했습니다. 상태를 다시 확인해 주세요.";
  if (error.status === 401) return "연결이 끝났습니다. Google로 다시 연결해 주세요.";
  if (error.code === "MAIL_TRIAL_SEND_UNCONFIRMED") return "이미 발송됐을 수 있습니다. 자동으로 다시 보내지 않습니다. 발송 상태와 Gmail을 먼저 확인해 주세요.";
  if (error.status >= 500) return "처리 결과를 확인하지 못했습니다. 발송은 자동 재시도하지 않습니다. 상태를 다시 확인해 주세요.";
  return error.message;
}

/** All credentials stay in memory or HttpOnly cookies. No public demo role and no automatic retries. */
export class MailTrialClient {
  private csrf: string | null = null;
  private generation = 0;
  constructor(private readonly onExpired: (wasConnected: boolean) => void) {}
  attach(csrf: string) { this.csrf = csrf; this.generation++; }
  clear() { const wasConnected = this.csrf !== null; this.csrf = null; this.generation++; this.onExpired(wasConnected); }
  async disconnect() {
    try { await this.request("/logout", { method: "POST" }); this.clear(); }
    catch (error) { if (!(error instanceof MailTrialError && error.status === 401)) throw error; }
  }
  async request<T>(path: string, options: { method?: "GET" | "POST"; body?: unknown } = {}): Promise<T> {
    if (!path.startsWith("/") || path.startsWith("//")) throw new MailTrialError(400, "INVALID_REQUEST", "요청 경로가 올바르지 않습니다.");
    const method = options.method ?? "GET"; const generation = this.generation;
    if (method === "POST" && !this.csrf) throw new MailTrialError(401, "MAIL_TRIAL_EXPIRED", "Google로 다시 연결해 주세요.");
    const headers = new Headers(); if (this.csrf) headers.set("X-Mail-Trial-CSRF", this.csrf);
    if (options.body !== undefined) headers.set("Content-Type", "application/json");
    let response: Response;
    try {
      response = await fetch(`/api/mail-trial${path}`, { method, headers, credentials: "same-origin", cache: "no-store", ...(options.body === undefined ? {} : { body: JSON.stringify(options.body) }) });
    } catch {
      throw new MailTrialError(502, path === "/send" ? "MAIL_TRIAL_SEND_UNCONFIRMED" : "MAIL_TRIAL_UNAVAILABLE", "처리 결과를 확인하지 못했습니다.");
    }
    if (generation !== this.generation) throw new MailTrialError(401, "MAIL_TRIAL_EXPIRED", "이전 연결의 응답입니다.");
    const data = response.status === 204 ? null : await response.json().catch(() => null);
    if (generation !== this.generation) throw new MailTrialError(401, "MAIL_TRIAL_EXPIRED", "이전 연결의 응답입니다.");
    if (response.status === 401 || data?.errorCode === "GMAIL_RECONNECT_REQUIRED") {
      this.clear(); throw new MailTrialError(401, "MAIL_TRIAL_EXPIRED", "Google로 다시 연결해 주세요.");
    }
    if (path === "/send" && response.status >= 500) throw new MailTrialError(502, "MAIL_TRIAL_SEND_UNCONFIRMED", "발송 결과를 확인하지 못했습니다.");
    if (!response.ok) throw new MailTrialError(response.status, data?.code ?? "MAIL_TRIAL_UNAVAILABLE", data?.message ?? "요청을 처리할 수 없습니다.");
    if (response.status !== 204 && data === null) throw new MailTrialError(502, path === "/send" ? "MAIL_TRIAL_SEND_UNCONFIRMED" : "MAIL_TRIAL_UNAVAILABLE", "응답을 확인하지 못했습니다.");
    return data as T;
  }
}
