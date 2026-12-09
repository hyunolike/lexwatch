"use client";
import { useCallback, useEffect, useRef, useState } from "react";
import { Button, buttonVariants } from "@/components/ui/Button";
import { ConfirmDialog } from "@/components/ui/ConfirmDialog";
import { Callout } from "@/components/ds/Callout";
import { CARD } from "@/components/ds/layout";
import { MailTrialDetail } from "./MailTrialDetail";
import { MailTrialClient, MailTrialError, TRIAL_COPY, mailStateLabel, shouldPollReceipt, trialErrorMessage, hasUnconfirmedSend, type MailTrialConfig, type MailTrialList, type MailTrialRun, type MailTrialSession } from "@/lib/mailTrial";

const empty = (): MailTrialList => ({ runs: [], notices: [] });
export function MailTrialWorkspace({ authError }: { authError: boolean }) {
  const [config, setConfig] = useState<MailTrialConfig | null>(null);
  const [session, setSession] = useState<MailTrialSession | null>(null);
  const [list, setList] = useState<MailTrialList>(empty);
  const [selected, setSelected] = useState<string | null>(null);
  const [scenario, setScenario] = useState("new-clear");
  const [busy, setBusy] = useState(false);
  const [loading, setLoading] = useState(true);
  const [feedback, setFeedback] = useState<string | null>(authError ? "Google 연결을 완료하지 못했습니다. 테스트 계정과 필요한 Gmail 권한을 확인해 주세요." : null);
  const [uncertain, setUncertain] = useState(false);
  const lock = useRef(false);
  const pollLock = useRef(false);
  const [client] = useState(() => new MailTrialClient(wasConnected => {
    setSession(null);setList(empty());setSelected(null);setUncertain(false);
    if (wasConnected) setFeedback("연결이 끝났습니다. Google로 다시 연결해 주세요.");
  }));
  const refresh = useCallback(async () => {
    const next = await client.request<MailTrialList>("/runs");setList(next);return next;
  }, [client]);
  useEffect(() => {
    let live = true;
    void (async () => {
      try {
        const cfg = await client.request<MailTrialConfig>("/config");if (!live) return;setConfig(cfg);
        if (!cfg.ready) return;
        const current = await client.request<MailTrialSession>("/session");if (!live) return;
        client.attach(current.csrf);setSession(current);
        const next = await client.request<MailTrialList>("/runs");if (live) setList(next);
      } catch (e) { if (live && !(e instanceof MailTrialError && e.status === 401)) setFeedback(trialErrorMessage(e)); }
      finally { if (live) setLoading(false); }
    })();
    return () => { live = false; };
  }, [client]);
  useEffect(() => {
    if (!session) return;
    const timeout = setTimeout(() => client.clear(), Math.max(0, Date.parse(session.expiresAt) - Date.now()));
    return () => clearTimeout(timeout);
  }, [session, client]);
  useEffect(() => {
    if (!session) return;
    let active = true;
    const timer = setInterval(() => {
      if (lock.current || pollLock.current) return;
      const pending = list.runs.filter(r => shouldPollReceipt(r, Date.now(), Date.parse(session.expiresAt)));
      if (!pending.length) return;
      pollLock.current = true;
      void (async () => {
        try {
          for (const run of pending) await client.request<MailTrialRun>(`/runs/${run.id}/check`, { method: "POST" });
          if (active) await refresh();
        } catch (e) { if (active) setFeedback(trialErrorMessage(e)); }
        finally { pollLock.current = false; }
      })();
    }, 15_000);
    return () => { active = false;clearInterval(timer); };
  }, [client, list.runs, refresh, session]);

  async function perform(operation: () => Promise<void>) {
    if (lock.current) return;lock.current = true;setBusy(true);setFeedback(null);
    try { await operation(); } catch (e) { setFeedback(trialErrorMessage(e)); }
    finally { lock.current = false;setBusy(false); }
  }
  async function send() {
    await perform(async () => {
      const requestId = crypto.randomUUID();
      try {
        const run = await client.request<MailTrialRun>("/send", { method: "POST", body: { requestId, scenarioId: scenario } });
        setSelected(run.id);setSession(current => current ? { ...current, remainingAttempts: run.remainingAttempts ?? current.remainingAttempts } : null);
        await refresh();
      } catch (e) {
        if (e instanceof MailTrialError && e.code === "MAIL_TRIAL_SEND_UNCONFIRMED") setUncertain(true);
        throw e;
      }
    });
  }
  async function disconnect() {
    // Logout must never be silently skipped because a background receipt poll holds a lock.
    setBusy(true);setFeedback(null);
    try { await client.disconnect(); } catch (e) { setFeedback(trialErrorMessage(e)); }
    finally { setBusy(false); }
  }
  const chosen = list.runs.find(r => r.id === selected);
  const preview = session?.samples.find(s => s.scenarioId === scenario);
  const sendUnconfirmed = hasUnconfirmedSend(list.runs, uncertain);
  return <div className="space-y-5">
    <Callout tone="info" title="실제 Gmail 송수신, 가상 관계 검사">{TRIAL_COPY.relationship}</Callout>
    {feedback && <Callout tone="warning" live>{feedback}</Callout>}
    {loading ? <p role="status" className="text-ui text-ink-muted">체험 연결 상태를 확인하고 있습니다.</p> : !session ? <section className={`${CARD} space-y-4 p-4 sm:p-5`} aria-labelledby="gmail-connect-heading">
      <h2 id="gmail-connect-heading" className="text-title-sm text-ink">본인 Gmail로 시험 메일을 보내 보세요</h2>
      <p className="text-ui text-ink">Google에서 확인한 본인 주소로만 고정 시험 메일을 보냅니다. 외부 상대방의 주소나 자유 본문을 입력할 수 없습니다.</p>
      <p className="text-ui text-ink-muted">{TRIAL_COPY.permission}</p><p className="text-ui text-ink-muted">{TRIAL_COPY.expiry}</p>
      <p className="text-caption text-ink-muted">Google OAuth 테스트 계정으로 등록된 계정만 연결할 수 있습니다. 하루 발송 시도는 계정별 10회이며, 실패한 시도도 포함합니다.</p>
      {config?.ready ? <form action="/api/mail-trial/connect" method="post"><button type="submit" className={buttonVariants({ variant: "primary" })}>Google로 연결</button></form> : <Callout tone="warning">실제 메일 연결 설정을 준비 중입니다. 가상 체험은 바로 이용할 수 있습니다.</Callout>}
    </section> : <>
      <section className={`${CARD} flex flex-wrap items-start justify-between gap-3 p-4`} aria-label="개인 Gmail 연결">
        <div className="min-w-0 space-y-1"><p className="break-all text-label text-ink">받는 주소: {session.email}</p><p className="text-caption text-ink-muted">연결 종료 {new Date(session.expiresAt).toLocaleTimeString("ko-KR")} / 오늘 남은 발송 시도 {session.remainingAttempts}회</p><p className="text-caption text-ink-muted">상단의 공개 보기 역할과 관계없이 이 브라우저의 개인 체험만 표시합니다.</p></div>
        <ConfirmDialog trigger={<Button disabled={busy}>연결 종료</Button>} title="이 브라우저의 연결을 종료할까요?" description="개인 접수와 체험 기록이 사라집니다. Gmail 원본 메일과 Google 권한, 다른 브라우저의 연결은 유지됩니다. 이미 처리 중인 메일은 도착할 수 있습니다." confirmLabel="연결 종료" onConfirm={disconnect} />
      </section>
      <details className={`${CARD} p-4 text-ui text-ink-muted`}><summary className="cursor-pointer text-label text-ink">권한과 보관 범위 확인</summary><div className="mt-3 space-y-2"><p>{TRIAL_COPY.permission}</p><p>{TRIAL_COPY.expiry}</p><p>메일 주소와 Google 토큰, 개인 접수는 DB나 AI에 저장하지 않습니다. 중복 발송과 한도 검사용 HMAC 식별자 및 시도 시각만 24시간 보관합니다.</p></div></details>
      <section className={`${CARD} space-y-4 p-4 sm:p-5`} aria-labelledby="trial-send-heading">
        <h2 id="trial-send-heading" className="text-title-sm text-ink">시험 메일 선택</h2>
        <label className="block space-y-1 text-label text-ink">가상 시나리오<select value={scenario} disabled={busy} onChange={e => setScenario(e.target.value)} className="block h-10 w-full rounded-md border border-line-strong bg-surface px-2 text-ui">{session.samples.map(sample => <option key={sample.scenarioId} value={sample.scenarioId}>{sample.title}</option>)}</select></label>
        {preview && <div className="space-y-2 rounded-md bg-surface-sunken p-3"><p className="break-words text-label text-ink">{preview.subject}</p><p className="whitespace-pre-wrap break-words text-ui text-ink">{preview.body}</p></div>}
        {sendUnconfirmed && <Callout tone="warning">이전 요청의 발송 여부를 확인하지 못했습니다. 먼저 아래의 발송 상태와 Gmail을 확인해 주세요. 새 시험 메일은 별도의 실제 메일을 추가로 보냅니다.</Callout>}
        <ConfirmDialog trigger={<Button variant="primary" disabled={busy || session.remainingAttempts <= 0}>{sendUnconfirmed ? "새 시험 메일 추가" : "본인 Gmail로 실제 발송"}</Button>} title="본인 Gmail로 시험 메일을 보낼까요?" description={`${session.email}로 선택한 고정 시험 메일 한 통을 실제 발송합니다. ${sendUnconfirmed ? "이전 메일이 이미 발송됐을 수 있으며 이번 메일은 별도로 추가됩니다. " : ""}Gmail 발송 완료와 INBOX 수신 확인은 따로 표시합니다.`} confirmLabel="실제 메일 한 통 발송" onConfirm={send} />
      </section>
      <div className="flex flex-wrap items-center justify-between gap-2"><h2 className="text-title-sm text-ink">개인 체험함</h2><Button disabled={busy} onClick={() => perform(async () => {
        await refresh();const current = await client.request<MailTrialSession>("/session");setSession(current);
      })}>발송 상태 새로 확인</Button></div>
      <p className="text-caption text-ink-muted">발송 뒤 2분 동안 15초 간격으로 수신을 확인합니다. 이후에는 해당 메일의 수신을 직접 다시 확인할 수 있습니다. 접수와 알림은 INBOX 확인 후에 생성됩니다.</p>
      {!list.runs.length && <p className="text-ui text-ink-muted">이 연결에서 보낸 시험 메일이 없습니다.</p>}
      <div className="grid gap-5 lg:grid-cols-[minmax(0,1fr)_minmax(0,1.4fr)]">
        <div className="min-w-0 space-y-3">{list.runs.map(run => <button key={run.id} onClick={() => setSelected(run.id)} aria-pressed={selected === run.id} className={`${CARD} block w-full space-y-2 p-4 text-left hover:bg-surface-sunken ${selected === run.id ? "ring-2 ring-brand" : ""}`}><span className="block text-label text-ink">{run.title}</span><span className="block text-caption text-ink-muted">{mailStateLabel(run.mailState)}</span>{run.intake && <span className="block text-caption text-success">가상 접수 심사 생성됨</span>}</button>)}</div>
        {chosen && <div className="min-w-0 space-y-4"><section className={`${CARD} space-y-3 p-4`}><h3 className="text-title-sm text-ink">{chosen.title}</h3><p role="status" className="text-ui text-ink">{mailStateLabel(chosen.mailState)}</p>{chosen.errorMessage && <Callout tone="warning">{chosen.errorMessage}</Callout>}
          {["Sent", "SendUnknown"].includes(chosen.mailState) && <Button disabled={busy} onClick={() => perform(async () => { await client.request(`/runs/${chosen.id}/check`, { method: "POST" });await refresh(); })}>이 메일 수신 확인</Button>}
          {!chosen.intake && <p className="text-caption text-ink-muted">INBOX 수신이 확인되기 전에는 접수와 담당자 알림을 만들지 않습니다.</p>}
        </section>{chosen.intake && <MailTrialDetail key={`${chosen.id}:${chosen.intake.version}`} data={chosen.intake} busy={busy} act={(suffix, body) => perform(async () => { await client.request(`/runs/${chosen.id}/${suffix}`, { method: "POST", body });await refresh(); })} />}</div>}
      </div>
      {list.notices.length > 0 && <section className={`${CARD} space-y-3 p-4`} aria-labelledby="trial-notices-heading"><h2 id="trial-notices-heading" className="text-title-sm text-ink">개인 체험 알림</h2><p className="text-caption text-ink-muted">가상 심사자와 담당자 알림입니다. 읽음 표시는 접수 처리 완료와 별개입니다.</p>{list.notices.map(notice => <div key={notice.id} className="flex flex-wrap items-center justify-between gap-2 border-t border-line pt-3"><button className="text-ui text-brand underline underline-offset-4" onClick={() => setSelected(notice.requestId)}>{list.runs.find(r => r.id === notice.requestId)?.title} / {notice.kind === "assigned" ? "가상 담당자 배정" : "가상 심사 필요"}</button><Button size="sm" disabled={busy || !!notice.readAt} onClick={() => perform(async () => { await client.request(`/runs/${notice.id}/read`, { method: "POST" });await refresh(); })}>{notice.readAt ? "읽음" : "읽음 표시"}</Button></div>)}</section>}
    </>}
  </div>;
}
