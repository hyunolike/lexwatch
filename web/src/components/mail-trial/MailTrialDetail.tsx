"use client";
import { useState } from "react";
import { Button } from "@/components/ui/Button";
import { ConfirmDialog } from "@/components/ui/ConfirmDialog";
import { Callout } from "@/components/ds/Callout";
import { CARD } from "@/components/ds/layout";
import { IntakeStateBadge } from "@/components/intake/IntakeDetail";
import { decisionReason, eventLabel, findingEvidence, type IntakeDetail } from "@/lib/intake";

export function MailTrialDetail({ data: d, busy, act }: { data: IntakeDetail; busy: boolean; act: (suffix: string, body?: unknown) => Promise<void> }) {
  const [client, setClient] = useState(d.input.clientId ?? "");
  const [opponent, setOpponent] = useState(d.input.opponentId ?? "");
  const [action, setAction] = useState(d.actions.includes("clear") ? "clear" : "request_information");
  const name = (id: string | null) => d.partyOptions.find(p => p.id === id)?.name ?? "확인 필요";
  const decisions = [{ id: "clear", label: d.clearReason === "prior_history_reviewed" ? "과거 이력의 관련성 검토 후 진행" : "현재 검사 범위 검토 후 진행" }, { id: "request_information", label: "당사자와 사건 정보 보완 요청" }, { id: "decline", label: "수임 제한으로 처리" }].filter(a => d.actions.includes(a.id));
  return <section className={`${CARD} space-y-5 p-4 sm:p-5`} aria-labelledby="trial-intake-heading">
    <div className="space-y-2"><p className="text-caption text-ink-muted">수신 확인 후 생성된 개인 체험 접수</p><h3 id="trial-intake-heading" className="text-title-sm text-ink">가상 관계 검사와 심사</h3><IntakeStateBadge status={d.status} /></div>
    <div className="space-y-1 text-ui text-ink"><p>가상 의뢰인: {name(d.input.clientId)}</p><p>가상 상대방: {name(d.input.opponentId)}</p><p className="break-all text-caption text-ink-muted">시나리오의 가상 발신자: {d.input.sender}</p></div>
    <p className="whitespace-pre-wrap rounded-md bg-surface-sunken p-3 text-ui text-ink">{d.input.body}</p>
    {d.findings.map((f, index) => <Callout key={`${f.code}:${index}`} tone={f.blocksClear ? "warning" : "info"}><p>{f.summary}</p><ul className="mt-2 space-y-1 text-caption">{findingEvidence(f, d.partyOptions).map(line => <li key={line}>{line}</li>)}</ul></Callout>)}
    {d.status === "NeedsReview" && <Callout tone="info">현재 가상 자료에서 충돌 후보를 찾지 못했습니다. 검사 범위를 검토한 뒤 진행 여부를 기록해 주세요.</Callout>}
    {d.correction && (d.correction.clientOptions.length > 0 || d.correction.opponentOptions.length > 0) && <fieldset disabled={busy} className="space-y-3 rounded-md border border-line p-3"><legend className="px-1 text-label text-ink">가상 보완 자료로 재검사</legend>
      {d.correction.identityEvidence && <Callout tone="info">{d.correction.identityEvidence.note}</Callout>}
      {[{ label: "가상 의뢰인 확인", ids: d.correction.clientOptions, value: client, set: setClient }, { label: "가상 상대방 확인", ids: d.correction.opponentOptions, value: opponent, set: setOpponent }].filter(x => x.ids.length).map(x => <label key={x.label} className="block space-y-1 text-label text-ink">{x.label}<select value={x.value} onChange={e => x.set(e.target.value)} className="block h-10 w-full rounded-md border border-line-strong bg-surface px-2 text-ui"><option value="">선택해 주세요</option>{x.ids.map(id => <option key={id} value={id}>{name(id)} ({d.partyOptions.find(p => p.id === id)?.emails[0]})</option>)}</select></label>)}
      <Button disabled={!client || !opponent} onClick={() => act("parties", { version: d.version, clientId: client, opponentId: opponent, matterId: d.input.matterId })}>보완 후 재검사</Button>
    </fieldset>}
    {d.actions.includes("recheck") && <Button disabled={busy} onClick={() => act("decisions", { version: d.version, action: "recheck", reasonCode: "" })}>관계 재검사</Button>}
    {decisions.length > 0 && <div className="space-y-3 border-t border-line pt-4"><label className="block space-y-1 text-label text-ink">가상 심사 처리<select value={action} onChange={e => setAction(e.target.value)} disabled={busy} className="block h-10 w-full rounded-md border border-line-strong bg-surface px-2 text-ui">{decisions.map(a => <option key={a.id} value={a.id}>{a.label}</option>)}</select></label>
      <ConfirmDialog trigger={<Button variant="primary" disabled={busy}>심사 결과 기록</Button>} title="가상 심사 결과를 기록할까요?" description={`${decisions.find(a => a.id === action)?.label ?? "선택한 처리"}. 진행과 수임 제한 결정은 되돌릴 수 없습니다. 심사 결과를 기록해도 외부 메일을 보내지 않습니다.`} confirmLabel="결과 기록" onConfirm={() => act("decisions", { version: d.version, action, reasonCode: decisionReason(action, d.clearReason) })} />
    </div>}
    {d.actions.includes("complete") && <ConfirmDialog trigger={<Button variant="primary" disabled={busy}>접수 처리 완료</Button>} title="개인 체험 접수를 완료할까요?" description="가상 담당자의 처리 표시입니다. 실제 수임 계약이나 법률 업무 완료를 뜻하지 않습니다." confirmLabel="처리 완료" onConfirm={() => act("complete", { version: d.version })} />}
    <div className="space-y-2 border-t border-line pt-4"><h4 className="text-label text-ink">개인 체험 이력</h4><ol className="space-y-2">{d.events.map((event, index) => <li key={index} className="border-l-2 border-line pl-3 text-ui text-ink">{event.kind === "received" ? "개인 체험 접수" : eventLabel(event.kind)}<p className="text-caption text-ink-muted">{new Date(event.at).toLocaleString("ko-KR")} / 가상 {event.actorRole === "lawyer" ? "담당자" : "심사자"}</p></li>)}</ol></div>
  </section>;
}
