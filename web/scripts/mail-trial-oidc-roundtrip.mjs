// Test-only browser cookie jar. The provider is a local signed-token fixture; no Google calls.
import assert from "node:assert/strict";
import { proxyMailTrial } from "../src/lib/mailTrialProxy.ts";
const config = { origin: process.env.TRIAL_TEST_ORIGIN, upstream: process.env.TRIAL_TEST_UPSTREAM, gatewayKey: process.env.TRIAL_TEST_GATEWAY };
const jar = new Map();
async function browser(path, method = "GET") {
  const headers = new Headers({ Cookie: [...jar].map(([k,v]) => `${k}=${v}`).join("; ") });
  if (method === "POST") headers.set("Origin", config.origin);
  const url = new URL(`/api/mail-trial/${path}`, config.origin);
  const segments = url.pathname.slice("/api/mail-trial/".length).split("/");
  const response = await proxyMailTrial(new Request(url, { method, headers }), segments, config);
  for (const cookie of response.headers.getSetCookie()) {
    const pair = cookie.split(";", 1)[0]; const index = pair.indexOf("=");
    if (pair.slice(index + 1)) jar.set(pair.slice(0,index), pair.slice(index+1)); else jar.delete(pair.slice(0,index));
  }
  return response;
}
const start = await browser("connect", "POST"); assert.equal(start.status, 302);
const nonce = [...jar.keys()].find(k => k.startsWith(".AspNetCore.OpenIdConnect.Nonce.lw-mail."));
assert.ok(nonce && nonce.length > 256, "Exercise the actual framework's long protected nonce cookie");
const authorization = new URL(start.headers.get("Location"));
const callback = await browser(`oauth/callback?code=fixture-code&state=${encodeURIComponent(authorization.searchParams.get("state"))}`);
assert.equal(callback.headers.get("Location"), "/intake?mode=real", "BFF callback must complete full OIDC validation");
const session = await browser("session"); assert.equal(session.status, 200);
const data = await session.json(); assert.equal(data.email, "self@example.com");assert.ok(data.csrf);
assert.ok(!JSON.stringify(data).includes("private-google-access-token"));
console.log(JSON.stringify({ sessionStatus: session.status, nonceNameLength: nonce.length, privateCookie: jar.has("__Host-lw-mail"), tokenExposed: false }));
