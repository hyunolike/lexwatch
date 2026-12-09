import { apiFetch, type ApiError, type Role } from "./api";

export type IntakeState = "NeedsInformation" | "NeedsReview" | "ConflictHold" | "Assigned" | "Declined" | "Completed";
export interface IntakeSummary { id: string; scenarioId: string | null; subject: string; status: IntakeState; owner: string | null; version: number; updatedAt: string }
export interface IntakeNotice { id: string; requestId: string; kind: string; createdAt: string; readAt: string | null }
export interface IntakeList { requests: IntakeSummary[]; notices: IntakeNotice[]; sampleMode: boolean }
export interface IntakeParty { id: string; name: string; emails: string[]; aliases: string[] }
export interface IntakeInput { sender: string; subject: string; body: string; kind: string; clientId: string | null; opponentId: string | null; matterId: string | null; identityConfirmed: boolean }
export interface IntakeFinding {code: string;summary: string;blocksClear: boolean;partyId?:string|null;matterId?:string|null;recordTitle?:string|null;matchBasis?:string|null}
export interface IntakeDetail {
  id: string; version: number; status: IntakeState; request: IntakeSummary; input: IntakeInput;
  findings: IntakeFinding[];
  events: { kind: string; reasonCode: string | null; actorRole: string; at: string }[];
  partyOptions: IntakeParty[];
  correction: { clientOptions: string[]; opponentOptions: string[]; matterOptions: string[];identityEvidence:{partyId:string;note:string}|null } | null;
  actions: string[]; clearReason: string | null;
}
const STATUS: Record<IntakeState,string> = {NeedsInformation:"정보 보완",NeedsReview:"접수 검토",ConflictHold:"심사 보류",Assigned:"담당자 배정",Declined:"수임 제한",Completed:"처리 완료"};
export const intakeStatus = (status: string) => STATUS[status as IntakeState] ?? "상태 확인 필요";
export const eventLabel = (kind: string) => ({received:"샘플 접수",assigned:"담당자 배정",clear:"진행 검토 완료",decline:"수임 제한 결정",request_information:"정보 보완 요청",parties_rechecked:"당사자 보완 및 재검사",rechecked:"관계 재검사",completed:"접수 처리 완료"}[kind] ?? "처리 기록");
export function intakeError(status: number, error: Partial<ApiError>) {
  if (error.code === "CHECK_STALE") return "관계 정보가 바뀌었습니다. 접수를 다시 열고 재검사해 주세요.";
  if (error.code === "REQUEST_CHANGED" || error.code === "ALREADY_DECIDED") return "다른 처리가 먼저 저장됐습니다. 최신 접수를 다시 열어 주세요.";
  if (status === 403) return "이 역할에서는 처리할 수 없습니다. 보기 역할을 확인해 주세요.";
  if (status === 404) return "이 역할에서 볼 수 있는 접수를 찾지 못했습니다.";
  if (status >= 500) return "처리를 저장하지 못했습니다. 잠시 후 다시 확인해 주세요.";
  return error.message ?? "처리할 수 없습니다. 접수를 다시 열어 주세요.";
}
export function decisionReason(action: string, clearReason: string | null) {
  if (action === "clear") return clearReason === "no_hits_reviewed" || clearReason === "prior_history_reviewed" ? clearReason : null;
  return action === "decline" ? "representation_restricted" : action === "request_information" ? "requires_information" : null;
}
/** Keep requests bound to the role that owns the rendered workspace, even across tabs. */
export const intakeFetch=<T>(role:Role,path:string,init:RequestInit={})=>apiFetch<T>(`/api/intake${path}`,init,role);
export function findingEvidence(f:Pick<IntakeFinding,"partyId"|"recordTitle"|"matchBasis">,parties:IntakeParty[]) {
  return [parties.find(p=>p.id===f.partyId)?.name,f.recordTitle,f.matchBasis].filter((v):v is string=>Boolean(v));
}
export async function intakePost(role:Role,path: string, body?: unknown) {
  const result = await intakeFetch<ApiError>(role,path,{method:"POST",...(body === undefined ? {} : {body:JSON.stringify(body)})});
  if (result.waking) return {ok:false,message:"서버에 연결하지 못했습니다. 상태를 새로 확인한 뒤 다시 시도해 주세요."};
  return result.status >= 200 && result.status < 300 ? {ok:true,message:"저장했습니다."} : {ok:false,message:intakeError(result.status,result.data ?? {})};
}
