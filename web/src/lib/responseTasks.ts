import type { ApiError, ApiResult, Role } from "./api";

export type TaskState = "Todo" | "InProgress" | "Completed" | "Cancelled";
export const TASK_STATES: Record<TaskState, string> = { Todo: "할 일", InProgress: "진행 중", Completed: "완료", Cancelled: "취소" };
export const TASK_ASSIGNEES: Record<string, string> = { "demo-labor": "가상 노동 담당자", "demo-privacy": "가상 개인정보 담당자", "demo-finance": "가상 금융 담당자" };
export interface TaskFields { title: string; description: string; assigneeId: string | null; dueOn: string | null; applicationOn: string | null; applicationNote: string | null; applicationEvidenceId: string | null }
export interface ResponseTask extends TaskFields {
  id: string; reviewId: string; lawName: string; groupCode: string; effectiveDate: string | null; isReplay: boolean;
  state: TaskState; version: number; draftVersion: number; completionNote: string | null; completionUrl: string | null;
  completedAt: string | null; createdAt: string; updatedAt: string; dueClass: "closed" | "undated" | "overdue" | "due_soon" | "later"; canWrite: boolean;
}
export interface TaskEvidence { id: string; kind: string; title: string; body: string; sourceUrl: string | null; bodySha256: string; isReplay: boolean }
export interface TaskContext { reviewId: string; draftVersion: number; contextVersion: string; lawName: string; groupCode: string; effectiveDate: string | null; isReplay: boolean; sentences: string[]; evidence: TaskEvidence[] }
export interface TaskNotice { id: string; taskId: string; dueOn: string; kind: string; readAt: string | null }
export interface TaskList { today: string; total: number; tasks: ResponseTask[]; notices: TaskNotice[] }
export interface TaskDetail { today: string; task: ResponseTask; evidence: TaskEvidence[]; events: { id: string; sequence: number; kind: string; before: Record<string, unknown> | null; after: Record<string, unknown>; reason: string | null; actorRole: Role; at: string }[]; notices: TaskNotice[] }
export interface TaskCreate extends TaskFields { requestId: string; reviewId: string; draftVersion: number; contextVersion: string; evidenceIds: string[] }
export interface PendingTask { role: Role; reviewId: string; body: TaskCreate }
const BASE = process.env.NEXT_PUBLIC_API_BASE_URL ?? "http://localhost:5080";

/** TASK_BUSY is a real response, while an unready server can also return 503. */
export async function taskFetch<T>(role: Role, path: string, init: RequestInit = {}): Promise<ApiResult<T>> {
  const headers = new Headers(init.headers);
  headers.set("X-Demo-Role", role);
  if (init.body) headers.set("Content-Type", "application/json");
  let response: Response;
  try { response = await fetch(`${BASE}/api/response-tasks${path}`, { ...init, headers, cache: "no-store" }); }
  catch { return { waking: true }; }
  let data: unknown = null;
  try { const raw = await response.text(); data = raw ? JSON.parse(raw) : null; }
  catch { data = { code: "NON_JSON_RESPONSE" }; }
  if ([502, 503, 504].includes(response.status) && (data as ApiError | null)?.code !== "TASK_BUSY") return { waking: true };
  return { waking: false, status: response.status, data: data as T };
}
export function taskPost<T>(role: Role, path: string, body?: unknown) {
  return taskFetch<T>(role, path, { method: "POST", body: body === undefined ? undefined : JSON.stringify(body) });
}
export function taskError(status: number, error: Partial<ApiError> | null): string {
  if (status === 404) return "업무 또는 검토가 초기화됐거나 없습니다. 목록을 다시 열어 주세요.";
  if (status === 403) return "변호사 또는 파트너 역할에서 처리해 주세요.";
  if (error?.code === "TASK_BUSY") return "다른 작업이 진행 중입니다. 목록을 갱신한 뒤 다시 시도해 주세요.";
  if (error?.code === "SOURCE_CHANGED") return "검토 자료가 바뀌었습니다. 작성 화면을 다시 열어 근거를 확인해 주세요.";
  if (error?.code === "CREATE_REQUEST_CONFLICT") return "이전 제출과 내용이 다릅니다. 기존 제출 결과를 먼저 확인해 주세요.";
  if (error?.code === "TASK_CHANGED") return "다른 변경이 저장됐습니다. 최신 상태를 확인하고 다시 저장해 주세요.";
  if (status === 400) return error?.message ?? "입력값과 필수 항목을 확인해 주세요.";
  if (status === 409) return "현재 상태에서는 처리할 수 없습니다. 최신 업무와 입력을 확인해 주세요.";
  return "요청을 처리하지 못했습니다. 입력을 보존한 채 다시 시도해 주세요.";
}
export const taskQuery = (params: Record<string, string | number | null | undefined>) => {
  const query = new URLSearchParams();
  Object.entries(params).forEach(([key, value]) => { if (value !== null && value !== undefined && value !== "") query.set(key, String(value)); });
  return `?${query}`;
};
export function makePending(role: Role, body: Omit<TaskCreate, "requestId">, uuid: () => string = () => crypto.randomUUID()): PendingTask {
  return { role, reviewId: body.reviewId, body: JSON.parse(JSON.stringify({ ...body, requestId: uuid() })) as TaskCreate };
}
const pendingKey = (role: Role, reviewId: string) => `lexwatch:response-tasks:pending:${role}:${reviewId}`;
export function savePending(pending: PendingTask): boolean {
  try { sessionStorage.setItem(pendingKey(pending.role, pending.reviewId), JSON.stringify(pending)); return true; } catch { return false; }
}
export function loadPending(role: Role, reviewId: string): PendingTask | null {
  try {
    const value = JSON.parse(sessionStorage.getItem(pendingKey(role, reviewId)) ?? "null") as PendingTask | null;
    return value?.role === role && value.reviewId === reviewId && value.body?.reviewId === reviewId && typeof value.body?.requestId === "string" ? value : null;
  } catch { return null; }
}
export function clearPending(role: Role, reviewId: string, requestId: string) {
  try {
    if (loadPending(role, reviewId)?.body.requestId === requestId) sessionStorage.removeItem(pendingKey(role, reviewId));
  } catch { /* Memory submission still works. */ }
}
export const TASK_FIELD_LABELS: Record<keyof TaskFields, string> = { title: "제목", description: "설명", assigneeId: "담당자", dueOn: "내부 기한", applicationOn: "확인한 적용일", applicationNote: "적용일 확인 메모", applicationEvidenceId: "적용일 근거" };
export function taskFieldDifferences(input: TaskFields, current: TaskFields) {
  return (Object.keys(TASK_FIELD_LABELS) as (keyof TaskFields)[]).filter(key => input[key] !== current[key])
    .map(key => ({ key, label: TASK_FIELD_LABELS[key], input: input[key], current: current[key] }));
}
export function completionLink(value: string | null): string | null {
  if (!value || /\s|[\u0000-\u001f]/.test(value)) return null;
  try { const url = new URL(value); return url.protocol === "https:" && !url.username && !url.password ? value : null; } catch { return null; }
}
