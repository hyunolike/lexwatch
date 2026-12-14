"use client";
import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import type { ApiError, Role } from "@/lib/api";
import { taskError, taskFetch, taskPost, taskQuery, TASK_ASSIGNEES, TASK_STATES, type TaskList } from "@/lib/responseTasks";
import { Button } from "@/components/ui/Button";
import { Callout } from "@/components/ds/Callout";
import { INPUT, ResponseTaskForm } from "./ResponseTaskForm";
import { ResponseTaskDetail } from "./ResponseTaskDetail";

export function ResponseTaskWorkspace({ role, initial, reviewId, create }: { role: Role; initial: TaskList; reviewId: string | null; create: boolean }) {
  const [data, setData] = useState(initial);
  const [selected, setSelected] = useState<string | null>(null);
  const [group, setGroup] = useState("");
  const [state, setState] = useState("");
  const [due, setDue] = useState("all");
  const [offset, setOffset] = useState(0);
  const [creating, setCreating] = useState(create && role !== "admin");
  const [sourceId, setSourceId] = useState(reviewId ?? "");
  const [sources, setSources] = useState<{ id: string; lawName: string; groupCode: string }[]>([]);
  const [sourceOffset, setSourceOffset] = useState(0);
  const [sourceTotal, setSourceTotal] = useState(0);
  const [error, setError] = useState<string | null>(null);
  const [revision, setRevision] = useState(0);
  const [busy, setBusy] = useState(false);
  const generation = useRef(0);
  const alive = useRef(true);
  const noticeLock = useRef(false);
  const query = taskQuery({ reviewId, group, state, due, offset, limit: 50 });
  const currentQuery = useRef(query);
  useEffect(() => { alive.current = true; return () => { alive.current = false; }; }, []);
  useEffect(() => {
    currentQuery.current = query;
    const controller = new AbortController();
    const current = ++generation.current;
    void taskFetch<TaskList | ApiError>(role, query, { signal: controller.signal }).then(result => {
      if (controller.signal.aborted || current !== generation.current) return;
      setBusy(false);
      if (!result.waking && result.status === 200) { setData(result.data as TaskList); setError(null); }
      else setError(result.waking ? "목록을 불러오지 못했습니다. 새로고침해 주세요." : taskError(result.status, result.data as ApiError));
    });
    return () => controller.abort();
  }, [query, role]);
  useEffect(() => {
    if (!creating || reviewId) return;
    const controller = new AbortController();
    void taskFetch<{ sources: typeof sources; total: number } | ApiError>(role, `/sources${taskQuery({ offset: sourceOffset, limit: 20 })}`, { signal: controller.signal }).then(result => {
      if (controller.signal.aborted) return;
      if (!result.waking && result.status === 200) { const value = result.data as { sources: typeof sources; total: number }; setSources(value.sources); setSourceTotal(value.total); }
      else setError("승인된 검토 목록을 불러오지 못했습니다.");
    });
    return () => controller.abort();
  }, [creating, reviewId, role, sourceOffset]);
  async function reload() {
    const current = ++generation.current;
    setBusy(true);
    const requestedQuery = currentQuery.current;
    const result = await taskFetch<TaskList | ApiError>(role, requestedQuery);
    if (!alive.current || current !== generation.current || requestedQuery !== currentQuery.current) return;
    setBusy(false);
    if (!result.waking && result.status === 200) { setData(result.data as TaskList); setError(null); }
    else setError(result.waking ? "목록을 다시 불러오지 못했습니다." : taskError(result.status, result.data as ApiError));
  }
  const chooseFilter = (update: () => void) => { setBusy(true); update(); setOffset(0); setSelected(null); setCreating(false); };
  async function readNotice(id: string) {
    if (noticeLock.current) return;
    noticeLock.current = true;
    try {
      const result = await taskPost<ApiError>(role, `/notices/${id}/read`);
      if (!alive.current) return;
      if (result.waking || result.status >= 400) setError(result.waking ? "알림 상태를 확인하지 못했습니다." : taskError(result.status, result.data));
      else await reload();
    } finally { noticeLock.current = false; }
  }
  return <div className="space-y-5">
    <Callout tone="info">가상 담당자와 공개 검토로 체험하는 업무 관리입니다. 데이터는 일일 데모 초기화 때 삭제되며 장기 보관되지 않습니다. 현재 기한 판정일: {data.today} (한국 시간)</Callout>
    {error && <Callout tone="danger" live>{error}</Callout>}
    <div className="flex flex-wrap items-end gap-3">
      <label className="text-label">그룹<select className={INPUT} value={group} onChange={e => chooseFilter(() => setGroup(e.target.value))}><option value="">전체 그룹</option><option value="labor">노동</option><option value="privacy">개인정보</option><option value="finance">금융</option></select></label>
      <label className="text-label">상태<select className={INPUT} value={state} onChange={e => chooseFilter(() => setState(e.target.value))}><option value="">전체 상태</option>{Object.entries(TASK_STATES).map(([key, label]) => <option key={key} value={key}>{label}</option>)}</select></label>
      <label className="text-label">기한<select className={INPUT} value={due} onChange={e => chooseFilter(() => setDue(e.target.value))}><option value="all">전체 기한</option><option value="overdue">기한 초과</option><option value="soon">7일 이내</option><option value="undated">기한 미지정</option></select></label>
      <Button disabled={busy} onClick={() => void reload()}>새로고침</Button>
      {role !== "admin" && <Button variant="primary" onClick={() => setCreating(v => !v)}>대응 업무 만들기</Button>}
      {reviewId && <Link href="/response-tasks" className="text-label underline">모든 검토의 업무 보기</Link>}
    </div>
    {creating && role !== "admin" && <div className="space-y-3">
      {!reviewId && <div className="space-y-2"><label className="block text-label">승인된 검토 선택<select className={INPUT} value={sourceId} onChange={e => setSourceId(e.target.value)}><option value="">검토를 선택해 주세요</option>{sources.map(source => <option key={source.id} value={source.id}>{source.lawName} ({source.groupCode})</option>)}</select></label><div className="flex gap-2"><Button size="sm" disabled={sourceOffset === 0} onClick={() => { setSourceId(""); setSourceOffset(n => Math.max(0, n - 20)); }}>이전 검토</Button><Button size="sm" disabled={sourceOffset + 20 >= sourceTotal} onClick={() => { setSourceId(""); setSourceOffset(n => n + 20); }}>다음 검토</Button></div>{sourceTotal === 0 && <p className="text-ui">최종 승인된 검토가 없습니다. <Link href="/" className="underline">승인 대기함</Link>에서 먼저 검토를 승인해 주세요.</p>}</div>}
      {sourceId && <ResponseTaskForm key={`${role}:${sourceId}`} role={role} reviewId={sourceId} onClose={() => setCreating(false)} onSaved={id => { setCreating(false); setSelected(id); setRevision(n => n + 1); void reload(); }} />}
    </div>}
    <div className="grid items-start gap-5 lg:grid-cols-[minmax(16rem,1fr)_minmax(0,1.7fr)]">
      <section className="min-w-0 rounded-lg border border-line bg-surface-raised" aria-label="대응 업무 목록" aria-busy={busy}>
        <h2 className="border-b border-line p-4 text-title-sm">대응 업무 {data.total}개</h2>
        {data.tasks.length ? <ul className="divide-y divide-line">{data.tasks.map(task => <li key={task.id}><button className={`w-full space-y-2 p-4 text-left ${task.id === selected ? "bg-surface-sunken" : "hover:bg-surface-sunken"}`} aria-pressed={selected === task.id} onClick={() => setSelected(task.id)}>
          <p className="text-caption text-brand-fg">{TASK_STATES[task.state]}{task.dueClass === "overdue" ? " · 기한 초과" : ""}</p><p className="break-words text-ui">{task.title}</p><p className="text-caption text-ink-muted">{task.lawName} · {TASK_ASSIGNEES[task.assigneeId ?? ""] ?? "미배정"}</p><p className="text-caption text-ink-muted">내부 기한 {task.dueOn ?? "미지정"}</p>
        </button></li>)}</ul> : <p className="p-5 text-ui text-ink-muted">표시할 업무가 없습니다. 승인된 검토에서 대응 업무를 만들거나 필터를 바꿔 주세요.</p>}
        <div className="flex items-center justify-between gap-2 border-t border-line p-3"><Button size="sm" disabled={busy || offset === 0} onClick={() => { setSelected(null); setOffset(n => Math.max(0, n - 50)); }}>이전</Button><span className="text-caption">{data.total === 0 ? "0" : `${offset + 1}–${Math.min(offset + data.tasks.length, data.total)}`}</span><Button size="sm" disabled={busy || offset + 50 >= data.total} onClick={() => { setSelected(null); setOffset(n => n + 50); }}>다음</Button></div>
      </section>
      {selected ? <ResponseTaskDetail key={`${role}:${selected}:${revision}`} id={selected} role={role} onChanged={reload} /> : <p className="rounded-lg border border-line p-6 text-ui text-ink-muted">업무를 선택하면 날짜와 근거, 변경 이력을 확인할 수 있습니다.</p>}
    </div>
    <section className="space-y-3 rounded-lg border border-line bg-surface-raised p-5" aria-label="대응 업무 기한 알림"><h2 className="text-title-sm">현재 페이지의 기한 알림</h2><p className="text-caption text-ink-muted">읽음 표시와 업무 완료는 별도입니다. 기한이 없는 업무와 종료된 업무는 알리지 않습니다.</p>
      {data.notices.length === 0 ? <p className="text-ui">현재 페이지에 유효한 기한 알림이 없습니다.</p> : <ul className="divide-y divide-line">{data.notices.map(notice => <li key={notice.id} className="flex flex-wrap items-center justify-between gap-2 py-3"><button className="text-left text-ui underline" onClick={() => setSelected(notice.taskId)}>{notice.kind === "overdue" ? "기한 초과" : "기한 7일 이내"}: {data.tasks.find(t => t.id === notice.taskId)?.title} ({notice.dueOn})</button>{notice.readAt ? <span className="text-caption">읽음</span> : role !== "admin" && <Button size="sm" onClick={() => void readNotice(notice.id)}>읽음 표시</Button>}</li>)}</ul>}
    </section>
  </div>;
}
