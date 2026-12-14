"use client";
import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import type { ApiError, Role } from "@/lib/api";
import { completionLink, taskError, taskFetch, taskPost, TASK_ASSIGNEES, TASK_STATES, type TaskDetail, type TaskState } from "@/lib/responseTasks";
import { Button } from "@/components/ui/Button";
import { ConfirmDialog } from "@/components/ui/ConfirmDialog";
import { Callout } from "@/components/ds/Callout";
import { INPUT, ResponseTaskForm } from "./ResponseTaskForm";

const EVENT_FIELDS: Record<string, string> = { title: "제목", description: "설명", assigneeId: "담당자", dueOn: "기한", applicationOn: "적용일", applicationNote: "적용일 메모", applicationEvidenceId: "적용일 근거", state: "상태", completionNote: "완료 메모", completionUrl: "완료 링크", completedAt: "완료 시각" };
function eventValue(key: string, value: unknown) {
  if (value === null || value === undefined || value === "") return "없음";
  if (key === "state") return TASK_STATES[value as TaskState] ?? String(value);
  if (key === "assigneeId") return TASK_ASSIGNEES[String(value)] ?? String(value);
  return String(value);
}
export function ResponseTaskDetail({ id, role, onChanged }: { id: string; role: Role; onChanged: () => Promise<void> }) {
  const [data, setData] = useState<TaskDetail | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [editing, setEditing] = useState(false);
  const [busy, setBusy] = useState(false);
  const [reason, setReason] = useState("");
  const [note, setNote] = useState("");
  const [url, setUrl] = useState("");
  const mounted = useRef(true);
  const lock = useRef(false);
  useEffect(() => {
    mounted.current = true;
    const controller = new AbortController();
    void taskFetch<TaskDetail | ApiError>(role, `/${id}`, { signal: controller.signal }).then(result => {
      if (controller.signal.aborted) return;
      if (!result.waking && result.status === 200) setData(result.data as TaskDetail);
      else setError(result.waking ? "업무를 불러오지 못했습니다. 새로고침해 주세요." : taskError(result.status, result.data as ApiError));
    });
    return () => { mounted.current = false; controller.abort(); };
  }, [id, role]);
  async function reload() {
    const response = await taskFetch<TaskDetail | ApiError>(role, `/${id}`);
    if (!mounted.current) return;
    if (!response.waking && response.status === 200) { setData(response.data as TaskDetail); setEditing(false); }
    else {
      if (!response.waking && response.status === 404) setData(null);
      setError(response.waking ? "최신 업무를 불러오지 못했습니다." : taskError(response.status, response.data as ApiError));
    }
  }
  async function transition(state: TaskState) {
    if (!data || lock.current) return;
    lock.current = true; setBusy(true); setError(null);
    try {
      const response = await taskPost<ApiError>(role, `/${id}/transition`, { version: data.task.version, state, reason,
        completionNote: state === "Completed" ? note || null : null, completionUrl: state === "Completed" ? url || null : null });
      if (!mounted.current) return;
      if (response.waking) { setError("저장 결과가 불명확합니다. 새로고침으로 현재 상태를 먼저 확인해 주세요."); return; }
      if (response.status >= 400) { setError(taskError(response.status, response.data)); if (response.status === 409) await reload(); return; }
      setNote(""); setUrl(""); setReason(""); await reload(); await onChanged();
    } finally { lock.current = false; if (mounted.current) setBusy(false); }
  }
  if (!data) return <section className="rounded-lg border border-line p-5">{error ? <Callout tone="danger" live>{error}</Callout> : <p aria-busy="true">업무를 불러오고 있습니다.</p>}</section>;
  const task = data.task;
  const active = task.state === "Todo" || task.state === "InProgress";
  const canWrite = role !== "admin" && task.canWrite;
  const link = completionLink(task.completionUrl);
  return <section className="min-w-0 space-y-5 rounded-lg border border-line bg-surface-raised p-5" aria-labelledby="task-detail-title">
    <div className="space-y-2"><span className="text-label text-brand-fg">{TASK_STATES[task.state]}{task.isReplay ? " · 재현 검토 기반" : ""}</span><h2 id="task-detail-title" className="break-words font-serif text-title-md">{task.title}</h2><Link href={`/reviews/${task.reviewId}`} className="text-label underline underline-offset-4">{task.lawName} 검토와 원래 근거 보기</Link></div>
    {error && <Callout tone="danger" live>{error}</Callout>}
    <p className="whitespace-pre-wrap break-words text-ui">{task.description || "업무 설명이 없습니다."}</p>
    <dl className="grid gap-3 rounded-md bg-surface-sunken p-4 text-ui sm:grid-cols-2">
      <div><dt className="text-caption text-ink-muted">가상 담당자</dt><dd>{TASK_ASSIGNEES[task.assigneeId ?? ""] ?? "미배정"}</dd></div>
      <div><dt className="text-caption text-ink-muted">내부 업무 기한</dt><dd>{task.dueOn ?? "미지정"}{task.dueClass === "overdue" ? " · 기한 초과" : task.dueClass === "due_soon" ? " · 7일 이내" : ""}</dd></div>
      <div><dt className="text-caption text-ink-muted">법령 대표 시행일</dt><dd>{task.effectiveDate ?? "미확인"}</dd></div>
      <div><dt className="text-caption text-ink-muted">사람이 확인한 적용일</dt><dd>{task.applicationOn ?? "적용 시점 확인 필요"}</dd></div>
    </dl>
    {task.applicationNote && <p className="text-ui">적용일 확인: {task.applicationNote} ({task.applicationEvidenceId})</p>}
    {(task.completionNote || link) && <Callout tone="success" title="완료 근거"><p className="whitespace-pre-wrap break-words">{task.completionNote}</p>{link && <a href={link} target="_blank" rel="noopener noreferrer" className="underline">완료 근거 링크 열기</a>}<p className="mt-2 text-caption">이 업무의 완료 기록이며 법령 준수 전체가 확인됐다는 뜻은 아닙니다.</p></Callout>}
    {canWrite && <div className="space-y-3">
      {active && <Button disabled={busy} onClick={() => setEditing(v => !v)}>업무 내용 수정</Button>}
      {editing && <ResponseTaskForm key={task.version} role={role} reviewId={task.reviewId} detail={data} onClose={() => setEditing(false)} onSaved={() => { void reload(); void onChanged(); }} />}
      <label className="block space-y-1 text-label">상태 변경 사유 (취소·재개·할 일로 되돌릴 때 필수)<textarea className={INPUT} rows={2} maxLength={1000} value={reason} onChange={e => setReason(e.target.value)} /></label>
      {active && <div className="space-y-3"><label className="block space-y-1 text-label">완료 메모<textarea className={INPUT} rows={2} maxLength={1000} value={note} onChange={e => setNote(e.target.value)} /></label><label className="block space-y-1 text-label">완료 근거 링크 (HTTPS)<input className={INPUT} type="url" maxLength={2000} value={url} onChange={e => setUrl(e.target.value)} /></label><p className="text-caption text-ink-muted">완료할 때 메모 또는 링크 중 하나가 필요합니다.</p></div>}
      <div className="flex flex-wrap gap-2">{(active ? [task.state === "Todo" ? "InProgress" : "Todo", "Completed", "Cancelled"] : ["Todo"]).map(value => {
        const state = value as TaskState;
        const label = !active ? "업무 재개" : state === "Todo" ? "할 일로 되돌리기" : state === "InProgress" ? "업무 시작" : state === "Completed" ? "완료 기록" : "업무 취소";
        return <ConfirmDialog key={state} trigger={<Button disabled={busy} variant={state === "Completed" ? "primary" : "secondary"}>{label}</Button>} title={`${label} 확인`} description="입력한 사유와 근거를 함께 기록합니다. 원래 법령 검토의 승인 상태는 바뀌지 않습니다." confirmLabel={label} onConfirm={() => transition(state)} />;
      })}<Button disabled={busy} onClick={() => void reload()}>최신 상태 확인</Button></div>
    </div>}
    <details><summary className="cursor-pointer text-label">생성 당시 근거 ({data.evidence.length}개, 초안 v{task.draftVersion})</summary><div className="mt-3 space-y-4">{data.evidence.map(e => <article key={e.id}><h3 className="text-label">{e.title}{e.isReplay ? " · 재현 근거" : ""}</h3><p className="max-h-60 overflow-auto whitespace-pre-wrap break-words text-ui">{e.body}</p></article>)}</div></details>
    <section aria-label="업무 변경 이력" className="space-y-3 border-t border-line pt-4"><h3 className="text-title-sm">변경 이력</h3><ol className="space-y-4">{data.events.map(event => <li key={event.id} className="space-y-1 text-caption">
      <p>#{event.sequence} {event.kind === "created" ? "업무 생성" : event.kind === "updated" ? "내용 변경" : "상태 변경"} · {event.actorRole === "partner" ? "파트너 역할" : "변호사 역할"} · {new Date(event.at).toLocaleString("ko-KR", { timeZone: "Asia/Seoul" })}</p>
      {event.reason && <p className="break-words text-ui">사유: {event.reason}</p>}
      <ul className="space-y-1 text-ink-muted">{Object.keys(EVENT_FIELDS).filter(key => JSON.stringify(event.before?.[key]) !== JSON.stringify(event.after[key])).map(key => <li key={key} className="break-words">{EVENT_FIELDS[key]}: {eventValue(key, event.before?.[key])} → {eventValue(key, event.after[key])}</li>)}</ul>
    </li>)}</ol></section>
  </section>;
}
