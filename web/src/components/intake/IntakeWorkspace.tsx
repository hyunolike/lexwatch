"use client";
import { useEffect, useRef, useState } from "react";
import { Mail, Bell, RefreshCw } from "lucide-react";
import type { Role } from "@/lib/api";
import { intakeFetch, intakePost, intakeStatus, type IntakeList } from "@/lib/intake";
import { Button } from "@/components/ui/Button";
import { Callout } from "@/components/ds/Callout";
import { CARD, EmptyState } from "@/components/ds/layout";
import { IntakeDetailPanel, IntakeStateBadge } from "./IntakeDetail";

export function IntakeWorkspace({role,initial}:{role:Role;initial:IntakeList}) {
  const [data,setData] = useState(initial);
  const [samples,setSamples] = useState<{id:string;title:string}[]>([]);
  const [sample,setSample] = useState("new-clear");
  const [selected,setSelected] = useState<string|null>(null);
  const [revision,setRevision] = useState(0);
  const [busy,setBusy] = useState(false);
  const [feedback,setFeedback] = useState<{ok:boolean;message:string}|null>(null);
  const lock = useRef(false);
  useEffect(() => {
    const ctrl = new AbortController();
    void intakeFetch<{id:string;title:string}[]>(role,"/scenarios",{signal:ctrl.signal}).then(r=>{
      if (!ctrl.signal.aborted && !r.waking && r.status===200) setSamples(r.data);
    });
    return () => ctrl.abort();
  },[role]);
  async function reload() {
    const r=await intakeFetch<IntakeList>(role,"");
    if (!r.waking && r.status===200) {setData(r.data);setRevision(n=>n+1);return true;}
    setFeedback({ok:false,message:"최신 목록을 불러오지 못했습니다. 새로고침해 주세요."});return false;
  }
  async function act(path:string) {
    if(lock.current) return; lock.current=true;setBusy(true);setFeedback(null);
    try { const result=await intakePost(role,path);setFeedback(result);if(result.ok) await reload(); }
    finally {lock.current=false;setBusy(false);}
  }
  return <div className="space-y-6">
    <section className={`${CARD} space-y-3 p-4`} aria-labelledby="sample-heading">
      <h2 id="sample-heading" className="flex items-center gap-2 text-title-sm text-ink"><Mail aria-hidden className="size-5" />샘플 메일 접수</h2>
      <p className="text-ui text-ink-muted">{role==="partner"?"파트너는 신규 의뢰의 관계를 심사하고 진행 여부를 기록합니다.":role==="lawyer"?"변호사는 배정된 접수와 기존 사건 연락을 확인합니다. 신규 의뢰 심사는 파트너로 전환해 주세요.":"관리자는 샘플을 접수할 수 있습니다. 상세 심사는 파트너, 배정 후 처리는 변호사로 전환해 주세요."}</p>
      <div className="flex flex-wrap items-end gap-3">
        <label className="min-w-0 flex-1 space-y-1 text-label text-ink" htmlFor="intake-sample">메일 사례
          <select id="intake-sample" value={sample} onChange={e=>setSample(e.target.value)} disabled={busy||samples.length===0} className="block h-10 w-full rounded-md border border-line-strong bg-surface px-2 text-ui">
            {samples.map(s=><option key={s.id} value={s.id}>{s.title}</option>)}
          </select>
        </label>
        <Button variant="primary" loading={busy} disabled={samples.length===0} onClick={()=>act(`/samples/${sample}`)}>샘플 접수</Button>
      </div>
      <p className="text-caption text-ink-subtle">같은 샘플은 중복으로 접수되지 않습니다. 데이터는 매일 초기화됩니다.</p>
    </section>
    {feedback && <Callout tone={feedback.ok?"success":"danger"} live>{feedback.ok?"접수 상태를 저장했습니다. 역할에 맞는 목록과 알림에서 확인해 주세요.":feedback.message}</Callout>}
    <div className="grid items-start gap-5 lg:grid-cols-[minmax(17rem,1fr)_minmax(0,1.6fr)]">
      <section className={`${CARD} min-w-0`} aria-labelledby="intake-list-heading">
        <div className="flex items-center justify-between gap-2 border-b border-line p-4">
          <h2 id="intake-list-heading" className="text-title-sm text-ink">{role==="partner"?"접수와 심사":"담당 접수"} <span className="text-ink-muted">{data.requests.length}</span></h2>
          <Button size="sm" disabled={busy} onClick={()=>void reload()} aria-label="접수 목록 새로고침"><RefreshCw aria-hidden className="size-4" /></Button>
        </div>
        {data.requests.length===0?<EmptyState pose="empty-queue" title="표시할 접수가 없어요" description={role==="lawyer"?"기존 고객 연락을 접수하거나 파트너가 신규 의뢰를 배정하면 여기에 나타납니다.":"샘플을 접수한 뒤 파트너 역할에서 심사해 보세요."} />:
          <ul className="divide-y divide-line">{data.requests.map(r=><li key={r.id}><button type="button" aria-pressed={selected===r.id} onClick={()=>setSelected(r.id)} className={`w-full space-y-2 p-4 text-left ${selected===r.id?"bg-surface-sunken":"hover:bg-surface-sunken"}`}>
            <IntakeStateBadge status={r.status} /><p className="break-keep text-ui text-ink">{r.subject}</p><p className="text-caption text-ink-muted">{r.owner==="labor-lawyer"?"기존 사건 담당자":r.owner?"접수 담당자":intakeStatus(r.status)}</p>
          </button></li>)}</ul>}
      </section>
      {selected?<IntakeDetailPanel key={`${selected}:${revision}`} role={role} id={selected} onChanged={reload} />:<div className={`${CARD} p-6 text-ui text-ink-muted`}>목록에서 접수를 선택하면 메일과 확인 결과, 다음 처리 단계를 볼 수 있습니다.</div>}
    </div>
    <section className={`${CARD} space-y-3 p-4`} aria-labelledby="intake-notices-heading">
      <h2 id="intake-notices-heading" className="flex items-center gap-2 text-title-sm text-ink"><Bell aria-hidden className="size-5" />내부 알림 <span className="text-ink-muted">{data.notices.filter(n=>!n.readAt).length}개 읽지 않음</span></h2>
      <p className="text-caption text-ink-muted">알림 읽음과 심사 결정, 접수 처리 완료는 별도로 기록합니다.</p>
      {data.notices.length===0?<p className="text-ui text-ink-subtle">현재 역할에 도착한 알림이 없습니다.</p>:<ul className="divide-y divide-line">{data.notices.map(n=><li key={n.id} className="flex flex-wrap items-center justify-between gap-2 py-3">
        <button type="button" onClick={()=>setSelected(n.requestId)} className="rounded-sm text-left text-ui text-ink underline underline-offset-4">{n.kind==="assigned"?"담당 접수가 배정됐습니다":"심사가 필요한 접수가 있습니다"}</button>
        {n.readAt?<span className="text-caption text-ink-subtle">읽음</span>:<Button size="sm" disabled={busy} onClick={()=>act(`/notices/${n.id}/read`)}>읽음 표시</Button>}
      </li>)}</ul>}
    </section>
  </div>;
}
