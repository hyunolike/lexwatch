import { describe, it, expect, vi } from "vitest";
import { proxyMailTrial } from "./mailTrialProxy";

const config = { origin: "https://web.example", gatewayKey: "server-only-gateway", upstream: "https://lexwatch-api-qinh.onrender.com" };
const request = (path: string, init?: RequestInit) => new Request(`https://web.example/api/mail-trial/${path}`, init);

describe("private mail trial proxy", () => {
  it("forwards the full framework-sized protected nonce cookie on callback", async () => {
    const nonceName = ".AspNetCore.OpenIdConnect.Nonce.lw-mail." + "A".repeat(286);
    expect(nonceName.length).toBeGreaterThan(256);
    const fetcher = vi.fn().mockResolvedValue(new Response(null, { status: 302, headers: { Location: "/intake?mode=real" } }));
    await proxyMailTrial(request("oauth/callback?code=fixture&state=fixture", { headers: { Cookie: `${nonceName}=N` } }), ["oauth", "callback"], config, fetcher);
    expect(new Headers(fetcher.mock.calls[0][1].headers).get("Cookie")).toBe(`${nonceName}=N`);
  });
  it.each(["../intake", "%2e%2e/intake", "runs/a%2fb", "https://evil.example", "runs", "send"]) ("rejects unknown paths or methods: %s", async path => {
    const fetcher = vi.fn();
    const method = path === "runs" ? "POST" : "GET";
    const response = await proxyMailTrial(request(path, { method }), path.split("/"), config, fetcher);
    expect(response.status).toBe(404); expect(fetcher).not.toHaveBeenCalled();
  });
  it("forwards only owned cookies and server headers to a fixed host", async () => {
    const fetcher = vi.fn().mockResolvedValue(new Response('{"runs":[]}', { headers: { "Content-Type": "application/json", "Cache-Control": "public" } }));
    const response = await proxyMailTrial(request("session", { headers: { Cookie: "__Host-lw-mail=opaque; role=partner; .AspNetCore.Correlation.lw-mail.abc=N", Authorization: "Bearer attacker", "X-Demo-Role": "partner", "X-Mail-Trial-Gateway": "attacker" } }), ["session"], config, fetcher);
    expect(response.status).toBe(200);
    const [url, init] = fetcher.mock.calls[0]; expect(url).toBe(`${config.upstream}/api/mail-trial/session`);
    const headers = new Headers(init.headers);
    expect(headers.get("X-Mail-Trial-Gateway")).toBe(config.gatewayKey); expect(headers.get("authorization")).toBeNull(); expect(headers.get("X-Demo-Role")).toBeNull();
    expect(headers.get("cookie")).toContain("__Host-lw-mail=opaque"); expect(headers.get("cookie")).not.toContain("role=partner");
    expect(response.headers.get("Cache-Control")).toBe("no-store"); expect(response.headers.get("Referrer-Policy")).toBe("no-referrer");
  });
  it("rejects cross-origin posts before sending anything", async () => {
    const fetcher = vi.fn();
    const response = await proxyMailTrial(request("send", { method: "POST", headers: { Origin: "https://evil.example" }, body: "{}" }), ["send"], config, fetcher);
    expect(response.status).toBe(403); expect(fetcher).not.toHaveBeenCalled();
  });
  it.each(["https://evil.example/token", "//evil.example", "https://accounts.google.com.evil.example/auth", "https://web.example/other", "https://accounts.google.com/other"]) ("rejects unsafe upstream redirect %s", async location => {
    const fetcher = vi.fn().mockResolvedValue(new Response(null, { status: 302, headers: { Location: location } }));
    const response = await proxyMailTrial(request("connect", { method: "POST", headers: { Origin: config.origin } }), ["connect"], config, fetcher);
    expect(response.status).toBe(502); expect(response.headers.get("Location")).toBeNull();
  });
  it("preserves multiple owned cookies and allows only the Google authorization redirect", async () => {
    const headers = new Headers({ Location: "https://accounts.google.com/o/oauth2/v2/auth?state=opaque" });
    headers.append("Set-Cookie", ".AspNetCore.Correlation.lw-mail.abc=N; Path=/; Secure; HttpOnly; SameSite=Lax");
    headers.append("Set-Cookie", ".AspNetCore.OpenIdConnect.Nonce.lw-mail.xyz=N; Path=/; Secure; HttpOnly; SameSite=Lax");
    headers.append("Set-Cookie", "other=leak; Path=/");
    const fetcher = vi.fn().mockResolvedValue(new Response(null, { status: 302, headers }));
    const response = await proxyMailTrial(request("connect", { method: "POST", headers: { Origin: config.origin } }), ["connect"], config, fetcher);
    expect(response.status).toBe(302); expect(response.headers.getSetCookie()).toHaveLength(2); expect(response.headers.get("Set-Cookie")).not.toContain("other=leak");
  });
  it("bounds request size and returns a safe error for network failure", async () => {
    const fetcher = vi.fn().mockRejectedValue(new Error("secret-provider-detail"));
    const response = await proxyMailTrial(request("send", { method: "POST", headers: { Origin: config.origin, "Content-Type": "application/json" }, body: "{}" }), ["send"], config, fetcher);
    expect(response.status).toBe(502); expect(await response.text()).not.toContain("secret-provider-detail");
    const large = await proxyMailTrial(request("send", { method: "POST", headers: { Origin: config.origin }, body: "a".repeat(5000) }), ["send"], config, fetcher);
    expect(large.status).toBe(413);
  });
});
