"use client";
import { useRef, useState } from "react";
import type { Role } from "@/lib/api";
import { decisionReason, eventLabel, findingEvidence, intakeFetch, intakePost, intakeStatus, type IntakeDetail, type IntakeState } from "@/lib/intake";
import { WakeGate } from "@/components/WakeGate";
import { Button } from "@/components/ui/Button";
import { ConfirmDialog } from "@/components/ui/ConfirmDialog";
import { Callout } from "@/components/ds/Callout";
import { CARD } from "@/components/ds/layout";

const TONE:Record<IntakeState,string>={NeedsInformation:"bg-warning-bg text-warning",NeedsReview:"bg-info-bg text-info",ConflictHold:"bg-warning-bg text-warning",Assigned:"bg-success-bg text-success",Declined:"bg-danger-bg text-danger",Completed:"bg-surface-sunken text-ink-muted"};
export function IntakeStateBadge({status}:{status:IntakeState}) {
  return <span className={`inline-block rounded-sm px-2 py-1 text-caption ${TONE[status]??"bg-surface-sunken text-ink"}`}>{intakeStatus(status)}</span>;
}
export function IntakeDetailPanel({id,role,onChanged}:{id:string;role:Role;onChanged:()=>Promise<boolean>}) {
  return <WakeGate<IntakeDetail> label="접수 상세" load={()=>intakeFetch(role,`/${id}`)}>
    {({status,data},reload)=>status===200?<Detail role={role} data={data} onChanged={async()=>{await onChanged();reload();}} />:<Callout tone="warning">이 역할에서 볼 수 있는 접수가 없습니다. 목록을 새로 확인해 주세요.</Callout>}
  </WakeGate>;
}
function Detail({data:d,role,onChanged}:{data:IntakeDetail;role:Role;onChanged:()=>Promise<void>}) {
  const [busy,setBusy]=useState(false);
  const [feedback,setFeedback]=useState<{ok:boolean;message:string}|null>(null);
  const [client,setClient]=useState(d.input.clientId??"");
  const [opponent,setOpponent]=useState(d.input.opponentId??"");
  const [action,setAction]=useState("request_information");
  const lock=useRef(false);
  const names=new Map(d.partyOptions.map(p=>[p.id,p.name]));
  const party=(id:string|null)=>id?names.get(id)??id:"확인 필요";
  async function post(suffix:string,body:unknown) {
    if(lock.current) return;lock.current=true;setBusy(true);setFeedback(null);
    try {const result=await intakePost(role,`/${d.id}/${suffix}`,body);setFeedback(result);if(result.ok) await onChanged();}
    finally {lock.current=false;setBusy(false);}
  }
  const correctable=d.correction && (d.correction.clientOptions.length>0||d.correction.opponentOptions.length>0);
  const decisions=[...(d.actions.includes("clear")?[{id:"clear",label:d.clearReason==="prior_history_reviewed"?"과거 이력의 관련성 검토 후 진행":"현재 검사 범위 검토 후 진행"}]:[]),
    ...(d.actions.includes("request_information")?[{id:"request_information",label:"당사자와 사건 정보 보완 요청"}]:[]),
    ...(d.actions.includes("decline")?[{id:"decline",label:"수임 제한으로 처리"}]:[])];
  return <section className={`${CARD} min-w-0 space-y-5 p-4 sm:p-5`} aria-labelledby="intake-detail-heading">
    <div className="space-y-2"><IntakeStateBadge status={d.status}/><h2 id="intake-detail-heading" className="break-keep text-title-sm text-ink">{d.input.subject}</h2>
      <p className="break-all text-caption text-ink-muted">보낸 사람 {d.input.sender}</p></div>
    <p className="whitespace-pre-wrap break-words rounded-md bg-surface-sunken p-3 text-ui text-ink">{d.input.body}</p>
    <div className="space-y-2 text-ui text-ink"><h3 className="font-semibold">확인한 당사자</h3><p>의뢰인: {party(d.input.clientId)}</p><p>상대방: {party(d.input.opponentId)}</p>
      <p className="text-caption text-ink-muted">{d.input.kind==="ExistingCorrespondence"?"기존 사건의 발신자 참여 관계를 확인한 연락입니다.":"신규 의뢰는 관계 검사와 사람의 심사를 거쳐 배정합니다. 후보 미발견은 수임 계약을 뜻하지 않습니다."}</p>
    </div>
    {d.findings.length>0 && <div className="space-y-2"><h3 className="font-semibold text-ink">검사 근거</h3>{d.findings.map((f,i)=><Callout key={`${f.code}:${i}`} tone={f.blocksClear?"warning":"info"}><p>{f.summary}</p><ul className="mt-2 space-y-1 text-caption">{findingEvidence(f,d.partyOptions).map((line,j)=><li key={j}>{line}</li>)}</ul></Callout>)}</div>}
    {d.status==="NeedsReview" && <Callout tone="info">현재 가상 관계 정보에서 충돌 후보를 찾지 못했습니다. 심사 내용을 확인한 뒤 진행 여부를 기록해 주세요.</Callout>}
    {correctable && <fieldset className="space-y-3 rounded-md border border-line p-3" disabled={busy}><legend className="px-1 font-semibold text-ink">당사자 정보 보완</legend>
      {d.correction?.identityEvidence && <Callout tone="info" title="추가 확인 자료">{d.correction.identityEvidence.note}</Callout>}
      {([{label:"의뢰인 확인",value:client,set:setClient,ids:d.correction!.clientOptions},{label:"상대방 확인",value:opponent,set:setOpponent,ids:d.correction!.opponentOptions}] as const).filter(x=>x.ids.length>0).map(x=><label key={x.label} className="block space-y-1 text-label text-ink">{x.label}<select aria-label={x.label} value={x.value} onChange={e=>x.set(e.target.value)} className="block h-10 w-full rounded-md border border-line-strong bg-surface px-2 text-ui"><option value="">선택해 주세요</option>{x.ids.map(id=><option key={id} value={id}>{party(id)} ({d.partyOptions.find(p=>p.id===id)?.emails[0]})</option>)}</select></label>)}
      <Button disabled={!client||!opponent} onClick={()=>post("parties",{version:d.version,clientId:client,opponentId:opponent,matterId:d.input.matterId})}>보완 후 재검사</Button>
    </fieldset>}
    {d.actions.includes("recheck") && <Button disabled={busy} onClick={()=>post("recheck",{version:d.version})}>현재 관계로 재검사</Button>}
    {decisions.length>0 && <div className="space-y-3 border-t border-line pt-4"><h3 className="font-semibold text-ink">심사 처리</h3>
      <label className="block space-y-1 text-label text-ink">처리 사유<select aria-label="처리 사유" value={action} onChange={e=>setAction(e.target.value)} disabled={busy} className="block h-10 w-full rounded-md border border-line-strong bg-surface px-2 text-ui">{decisions.map(a=><option key={a.id} value={a.id}>{a.label}</option>)}</select></label>
      <ConfirmDialog trigger={<Button variant={action==="decline"?"danger":"primary"} disabled={busy}>심사 결과 기록</Button>} title="선택한 심사 결과를 기록할까요?" description={`${decisions.find(a=>a.id===action)?.label??"선택한 처리"}. 진행과 수임 제한 결정은 되돌릴 수 없습니다. 외부 메일은 발송하지 않습니다.`} confirmLabel="결과 기록" onConfirm={()=>post("decisions",{version:d.version,action,reasonCode:decisionReason(action,d.clearReason)})}/>
    </div>}
    {d.actions.includes("complete") && <ConfirmDialog trigger={<Button variant="primary" disabled={busy}>접수 처리 완료</Button>} title="이 접수의 처리를 완료할까요?" description="배정된 접수의 처리 표시입니다. 수임 계약 체결이나 법률 업무 완료를 의미하지 않습니다." confirmLabel="처리 완료" onConfirm={()=>post("complete",{version:d.version})}/>}
    {feedback && <Callout tone={feedback.ok?"success":"danger"} live>{feedback.message}</Callout>}
    <div className="space-y-3 border-t border-line pt-4"><h3 className="font-semibold text-ink">처리 이력</h3><ol className="space-y-3">{d.events.map((e,i)=><li key={i} className="border-l-2 border-line pl-3"><p className="text-ui text-ink">{eventLabel(e.kind)}</p><p className="text-caption text-ink-muted">{new Date(e.at).toLocaleString("ko-KR")} · {e.actorRole==="partner"?"파트너":e.actorRole==="lawyer"?"변호사":"관리자"}</p></li>)}</ol></div>
  </section>;
}
