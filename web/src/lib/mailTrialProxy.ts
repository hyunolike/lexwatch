type ProxyConfig = { origin: string; gatewayKey: string; upstream: string };
type Fetcher = typeof fetch;
const id = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const privateHeaders = { "Cache-Control": "no-store", Pragma: "no-cache", "Referrer-Policy": "no-referrer" };
const ownedCookie = (name: string) => name === "__Host-lw-mail" || name === "lw-mail-trial" || name.startsWith(".AspNetCore.Correlation.lw-mail.") || name.startsWith(".AspNetCore.OpenIdConnect.Nonce.lw-mail.");
const failure = (status: number, code: string, message: string) => Response.json({ code, message }, { status, headers: privateHeaders });

function allowed(segments: string[], method: string) {
  if (segments.some(s => !s || s.length > 128 || /[%./\\\s]/.test(s))) return false;
  const path = segments.join("/");
  if (method === "GET") return ["config", "session", "runs", "oauth/callback"].includes(path) || segments.length === 2 && segments[0] === "runs" && id.test(segments[1]);
  if (method !== "POST") return false;
  return ["connect", "send", "logout"].includes(path) || segments.length === 3 && segments[0] === "runs" && id.test(segments[1]) && ["check", "decisions", "parties", "complete", "read"].includes(segments[2]);
}
function locationAllowed(raw: string, origin: string) {
  if (raw.startsWith("//") || /[\r\n\\]/.test(raw)) return false;
  try {
    const url = new URL(raw, origin);
    if (url.username || url.password || url.hash) return false;
    if (url.origin === "https://accounts.google.com" && url.pathname === "/o/oauth2/v2/auth") return true;
    if (url.origin !== origin || url.pathname !== "/intake" || url.searchParams.get("mode") !== "real") return false;
    return [...url.searchParams.keys()].every(k => ["mode", "mail_error"].includes(k)) && (!url.searchParams.has("mail_error") || ["connection_denied", "authentication_failed"].includes(url.searchParams.get("mail_error")!));
  } catch { return false; }
}
async function boundedBody(stream: ReadableStream<Uint8Array> | null, limit: number) {
  if (!stream) return new Uint8Array();
  const reader = stream.getReader(); const chunks: Uint8Array[] = []; let size = 0;
  try {
    while (true) {
      const { value, done } = await reader.read(); if (done) break;
      size += value.byteLength; if (size > limit) { await reader.cancel(); throw new Error("BODY_LIMIT"); }
      chunks.push(value);
    }
  } finally { reader.releaseLock(); }
  const body = new Uint8Array(size); let offset = 0;
  for (const chunk of chunks) { body.set(chunk, offset); offset += chunk.byteLength; }
  return body;
}

/** Same-origin gateway: callers cannot select a destination, recipient, role or provider credential. */
export async function proxyMailTrial(request: Request, segments: string[], config: ProxyConfig, fetcher: Fetcher = fetch): Promise<Response> {
  if (!allowed(segments, request.method)) return failure(404, "NOT_FOUND", "연결 경로를 찾을 수 없습니다.");
  const path = segments.join("/");
  if (request.method === "POST" && request.headers.get("Origin") !== config.origin) return failure(403, "MAIL_TRIAL_ORIGIN_REQUIRED", "현재 사이트에서 요청해 주세요.");
  if (!config.gatewayKey) return path === "config" ? Response.json({ ready: false, sessionMinutes: 20, dailyAttempts: 10, testAccountsOnly: true }, { headers: privateHeaders }) : failure(503, "MAIL_TRIAL_NOT_CONFIGURED", "실제 메일 체험 설정을 준비 중입니다.");
  const incoming = new URL(request.url); const destination = new URL(`/api/mail-trial/${path}`, config.upstream);
  if (path === "oauth/callback") {
    for (const key of ["code", "state", "error"]) {
      const values = incoming.searchParams.getAll(key);
      if (values.length > 1 || values.some(v => v.length > 8192)) return failure(400, "INVALID_CALLBACK", "Google 연결 응답이 올바르지 않습니다.");
      if (values.length) destination.searchParams.set(key, values[0]);
    }
  } else if (incoming.search) return failure(400, "INVALID_REQUEST", "연결 경로의 요청 형식이 올바르지 않습니다.");
  const headers = new Headers({ "X-Mail-Trial-Gateway": config.gatewayKey });
  if (request.method === "POST") headers.set("Origin", config.origin);
  const csrf = request.headers.get("X-Mail-Trial-CSRF"); if (csrf && csrf.length <= 128) headers.set("X-Mail-Trial-CSRF", csrf);
  const cookie = (request.headers.get("Cookie") ?? "").split(";").map(s => s.trim()).filter(s => {
    // ASP.NET protects the nonce inside its cookie NAME (currently 323 chars).
    const separator = s.indexOf("="); return separator > 0 && s.length <= 4096 && ownedCookie(s.slice(0, separator)) && !/[\r\n]/.test(s);
  }).join("; ");
  if (cookie) headers.set("Cookie", cookie);
  let body: Uint8Array<ArrayBuffer> | undefined;
  if (request.method === "POST") {
    try { body = await boundedBody(request.body, 4096); } catch { return failure(413, "MAIL_TRIAL_REQUEST_TOO_LARGE", "요청 크기가 너무 큽니다."); }
    if (body.byteLength) headers.set("Content-Type", "application/json");
  }
  try {
    const upstream = await fetcher(destination.toString(), { method: request.method, headers, body, cache: "no-store", redirect: "manual", signal: AbortSignal.timeout(35_000) });
    const resultHeaders = new Headers(privateHeaders);
    const location = upstream.headers.get("Location");
    if (location) {
      if (!locationAllowed(location, config.origin) || ![302, 303].includes(upstream.status)) return failure(502, "MAIL_TRIAL_REDIRECT_REJECTED", "Google 연결 응답을 확인하지 못했습니다.");
      resultHeaders.set("Location", location);
    }
    for (const value of upstream.headers.getSetCookie()) {
      const name = value.slice(0, value.indexOf("="));
      if (ownedCookie(name) && value.length <= 8192 && !/;\s*Domain=/i.test(value)) resultHeaders.append("Set-Cookie", value);
    }
    if (upstream.headers.get("Content-Type")?.includes("application/json")) resultHeaders.set("Content-Type", "application/json; charset=utf-8");
    if (upstream.status === 204 || location) return new Response(null, { status: upstream.status, headers: resultHeaders });
    if (!resultHeaders.has("Content-Type")) return failure(502, "MAIL_TRIAL_UNAVAILABLE", "연결 서버의 응답을 확인하지 못했습니다.");
    const resultBody = await boundedBody(upstream.body, 256 * 1024);
    return new Response(resultBody, { status: upstream.status, headers: resultHeaders });
  } catch {
    return failure(502, "MAIL_TRIAL_UNAVAILABLE", "연결 결과를 확인하지 못했습니다. 발송 요청은 자동으로 다시 보내지 않습니다.");
  }
}
