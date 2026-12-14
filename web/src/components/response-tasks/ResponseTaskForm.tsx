"use client";
import { useEffect, useId, useRef, useState } from "react";
import type { ApiError, Role } from "@/lib/api";
import { clearPending, loadPending, makePending, savePending, taskError, taskFetch, taskPost, taskFieldDifferences, TASK_ASSIGNEES, type PendingTask, type TaskContext, type TaskDetail, type TaskFields } from "@/lib/responseTasks";
import { Button } from "@/components/ui/Button";
import { Callout } from "@/components/ds/Callout";

export const INPUT = "block min-h-10 w-full rounded-md border border-line-strong bg-surface px-3 py-2 text-ui text-ink";
export function ResponseTaskForm({ role, reviewId, detail, onSaved, onClose }: { role: Role; reviewId: string; detail?: TaskDetail; onSaved: (id: string) => void; onClose: () => void }) {
  const headingId = useId();
  const [context, setContext] = useState<TaskContext | null>(null);
  const [values, setValues] = useState<TaskFields>(() => detail ? detail.task : { title: "", description: "", assigneeId: null, dueOn: null, applicationOn: null, applicationNote: null, applicationEvidenceId: null });
  const [evidenceIds, setEvidenceIds] = useState<string[]>(detail?.evidence.map(e => e.id) ?? []);
  const [confirmed, setConfirmed] = useState(!!detail?.task.applicationOn);
  const [reason, setReason] = useState("");
  const [pending, setPending] = useState<PendingTask | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [storageWarning, setStorageWarning] = useState(false);
  const [version, setVersion] = useState(detail?.task.version ?? 0);
  const [latest, setLatest] = useState<TaskDetail | null>(null);
  const mounted = useRef(true);
  const submitting = useRef(false);
  const titleRef = useRef<HTMLInputElement>(null);
  useEffect(() => { mounted.current = true; titleRef.current?.focus(); return () => { mounted.current = false; }; }, []);
  useEffect(() => {
    if (detail) return;
    const controller = new AbortController();
    void taskFetch<TaskContext | ApiError>(role, `/context/${reviewId}`, { signal: controller.signal }).then(result => {
      if (controller.signal.aborted) return;
      const recovered = loadPending(role, reviewId);
      if (recovered) { setPending(recovered); setValues(recovered.body); setEvidenceIds(recovered.body.evidenceIds); setConfirmed(!!recovered.body.applicationOn); }
      if (!result.waking && result.status === 200) setContext(result.data as TaskContext);
      else setError(result.waking ? "검토 자료를 불러오지 못했습니다. 화면을 다시 열어 주세요." : taskError(result.status, result.data as ApiError));
    });
    return () => controller.abort();
  }, [role, reviewId, detail]);
  const sources = detail?.evidence ?? context?.evidence ?? [];
  const field = <K extends keyof TaskFields>(key: K, value: TaskFields[K]) => setValues(previous => ({ ...previous, [key]: value }));
  async function submit() {
    if (submitting.current || role === "admin" || latest) return;
    if (!detail && !context && !pending) return;
    submitting.current = true; setBusy(true); setError(null);
    try {
      const fields = { title: values.title, description: values.description, assigneeId: values.assigneeId, dueOn: values.dueOn,
        applicationOn: confirmed ? values.applicationOn : null, applicationNote: confirmed ? values.applicationNote : null,
        applicationEvidenceId: confirmed ? values.applicationEvidenceId : null };
      let active = pending;
      if (!detail && !active) {
        active = makePending(role, { ...fields, reviewId, draftVersion: context!.draftVersion, contextVersion: context!.contextVersion, evidenceIds });
        setPending(active);
        if (!savePending(active)) setStorageWarning(true);
      }
      const result = detail
        ? await taskPost<{ id: string } | ApiError>(role, `/${detail.task.id}/update`, { ...fields, reason, version })
        : await taskPost<{ id: string } | ApiError>(role, "", active!.body);
      if (result.waking || (!result.waking && result.status >= 500)) {
        if (mounted.current) setError("저장 결과를 확인하지 못했습니다. 생성 중이었다면 입력을 유지한 채 같은 요청으로 다시 확인해 주세요.");
        return;
      }
      if (!detail) { clearPending(role, reviewId, active!.body.requestId); if (mounted.current) setPending(null); }
      if (!mounted.current) return;
      if (result.status >= 200 && result.status < 300) onSaved((result.data as { id: string }).id);
      else {
        setError(taskError(result.status, result.data as ApiError));
        if (detail && result.status === 409 && (result.data as ApiError)?.code === "TASK_CHANGED") {
          const fresh = await taskFetch<TaskDetail | ApiError>(role, `/${detail.task.id}`);
          if (mounted.current && !fresh.waking && fresh.status === 200) {
            setLatest(fresh.data as TaskDetail);
          }
        }
        titleRef.current?.focus();
      }
    } finally { submitting.current = false; if (mounted.current) setBusy(false); }
  }
  const locked = busy || pending !== null;
  return <section className="space-y-4 rounded-lg border border-line bg-surface-raised p-5" aria-labelledby={headingId}>
    <div className="flex items-center justify-between gap-3"><h2 id={headingId} className="text-title-sm">{detail ? "대응 업무 수정" : "대응 업무 만들기"}</h2><Button size="sm" disabled={busy} onClick={onClose}>닫기</Button></div>
    <p className="text-caption text-ink-muted">가상 업무만 입력해 주세요. 담당자는 가상 인물이며 실제 접속자의 신원을 뜻하지 않습니다.</p>
    <p className="text-ui">{detail?.task.lawName ?? context?.lawName} · 대표 시행일 {detail?.task.effectiveDate ?? context?.effectiveDate ?? "미확인"}</p>
    {pending && <Callout tone="warning">이전 제출 결과를 먼저 확인합니다. 내용을 바꾸지 않고 같은 요청으로 다시 확인해 주세요.</Callout>}
    {storageWarning && <Callout tone="warning">이 브라우저에서는 새로고침 뒤 제출을 복구할 수 없습니다. 결과 확인까지 화면을 유지해 주세요.</Callout>}
    {error && <Callout tone="danger" live>{error}</Callout>}
    {latest && <Callout tone="warning" title="현재 저장된 모든 변경 항목을 비교해 주세요">
      <p>입력은 유지했습니다. 아래 차이를 확인하기 전에는 다시 저장할 수 없습니다.</p>
      <dl className="my-3 space-y-2">{taskFieldDifferences({ ...values, applicationOn: confirmed ? values.applicationOn : null, applicationNote: confirmed ? values.applicationNote : null, applicationEvidenceId: confirmed ? values.applicationEvidenceId : null }, latest.task).map(diff => <div key={diff.key} className="break-words"><dt className="font-semibold">{diff.label}</dt><dd>현재 저장: {TASK_ASSIGNEES[diff.current ?? ""] ?? diff.current ?? "없음"}</dd><dd>내 입력: {TASK_ASSIGNEES[diff.input ?? ""] ?? diff.input ?? "없음"}</dd></div>)}</dl>
      <Button disabled={!["Todo", "InProgress"].includes(latest.task.state)} onClick={() => { setVersion(latest.task.version); setLatest(null); setError(null); }}>변경 차이를 확인하고 내 입력 유지</Button>
      {!["Todo", "InProgress"].includes(latest.task.state) && <p>종료된 업무입니다. 폼을 닫고 최신 업무를 확인해 주세요.</p>}
    </Callout>}
    {context && !detail && <details><summary className="cursor-pointer text-label">승인된 분석 참고하기</summary><ul className="mt-2 space-y-2 text-ui">{context.sentences.map((s, i) => <li key={i}>{s}<Button size="sm" disabled={locked} onClick={() => field("description", s)}>설명에 가져오기</Button></li>)}</ul></details>}
    <form className="space-y-4" onSubmit={e => { e.preventDefault(); void submit(); }}>
      <fieldset disabled={locked} className="space-y-4">
        <label className="block space-y-1 text-label">업무 제목 <span className="text-danger">필수</span><input ref={titleRef} className={INPUT} required maxLength={160} value={values.title} onChange={e => field("title", e.target.value)} /></label>
        <label className="block space-y-1 text-label">업무 설명<textarea className={INPUT} maxLength={2000} rows={3} value={values.description} onChange={e => field("description", e.target.value)} /></label>
        <div className="grid gap-3 sm:grid-cols-2">
          <label className="space-y-1 text-label">가상 담당자<select className={INPUT} value={values.assigneeId ?? ""} onChange={e => field("assigneeId", e.target.value || null)}><option value="">미배정</option>{Object.entries(TASK_ASSIGNEES).map(([id, name]) => <option key={id} value={id}>{name}</option>)}</select></label>
          <label className="space-y-1 text-label">내부 업무 기한<input className={INPUT} type="date" min="1900-01-01" value={values.dueOn ?? ""} onChange={e => field("dueOn", e.target.value || null)} /></label>
        </div>
        <fieldset className="space-y-2"><legend className="text-label">참조 근거 {detail ? "(생성 시 고정)" : "(1~5개 필수)"}</legend>
          {sources.map(source => <div key={source.id} className="rounded-md border border-line p-3">
            {detail ? <p className="text-label">{source.title}</p> : <label className="flex items-start gap-2 text-label"><input type="checkbox" checked={evidenceIds.includes(source.id)} onChange={e => setEvidenceIds(old => e.target.checked ? [...old, source.id] : old.filter(id => id !== source.id))} />{source.title}</label>}
            <details className="mt-2"><summary className="cursor-pointer text-caption text-ink-muted">{source.isReplay ? "재현 근거 본문" : "근거 본문"}</summary><p className="mt-2 max-h-60 overflow-auto whitespace-pre-wrap text-ui">{source.body}</p></details>
          </div>)}
        </fieldset>
        <label className="flex items-center gap-2 text-label"><input type="checkbox" checked={confirmed} onChange={e => setConfirmed(e.target.checked)} />적용 시점을 근거와 함께 확인했습니다</label>
        {!confirmed ? <p className="text-caption text-warning">적용 시점 확인 필요 — 대표 시행일을 모든 조문의 적용일로 확정하지 않습니다.</p> : <div className="space-y-3 rounded-md border border-line p-3">
          <label className="block space-y-1 text-label">사람이 확인한 적용일<input className={INPUT} type="date" min="1900-01-01" required value={values.applicationOn ?? ""} onChange={e => field("applicationOn", e.target.value || null)} /></label>
          <label className="block space-y-1 text-label">적용일 확인 메모<textarea className={INPUT} required maxLength={1000} value={values.applicationNote ?? ""} onChange={e => field("applicationNote", e.target.value || null)} /></label>
          <label className="block space-y-1 text-label">적용일 근거<select className={INPUT} required value={values.applicationEvidenceId ?? ""} onChange={e => field("applicationEvidenceId", e.target.value || null)}><option value="">근거 선택</option>{sources.filter(s => evidenceIds.includes(s.id)).map(s => <option key={s.id} value={s.id}>{s.title}</option>)}</select></label>
        </div>}
        {detail && <label className="block space-y-1 text-label">변경 사유 (적용일 확인 취소 시 필수)<input className={INPUT} maxLength={1000} value={reason} onChange={e => setReason(e.target.value)} /></label>}
      </fieldset>
      <Button type="submit" variant="primary" loading={busy} disabled={latest !== null || (!detail && !context && !pending)}>{pending ? "같은 요청으로 결과 확인" : detail ? "변경 저장" : "업무 생성"}</Button>
    </form>
  </section>;
}
