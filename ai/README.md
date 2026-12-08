# LexWatch AI service

FastAPI runs in a Docker service on Render. The endpoints are `/embed`, `/classify`, `/analyze`, `/critique`, and `/review-chat`.

## Analysis runtime

`AGENT_RUNTIME=legacy` is the default. With `AGENT_RUNTIME=langgraph`, Python `/analyze` checkpoints completed model, tool, and validation nodes in PostgreSQL. The .NET workflow still owns business state, step retries, draft persistence, and human approvals. Review chat handles each request independently and stores no conversation checkpoints. The keyless analysis path returns source excerpts and works without a checkpoint database.

The graph uses `AGENT_CHECKPOINT_DSN` with a direct or session-pooler connection. Initialize the `agent_runtime` schema explicitly with `python -m app.agent.admin init` and schedule `python -m app.agent.admin prune` for rows older than seven days. Both commands read the DSN from the environment. The runtime role needs data access to that schema, and a separate owner runs schema initialization. Process startup and `/health` do not initialize the database. A graph request that cannot access its configured store returns an analysis storage error. [Activation, grants, and rollback](../docs/deploy.md#영향-분석-체크포인트-운영)

The 40-case scripted run uses developer-authored candidate responses and the production legacy analysis path. Live-model legal accuracy and latency remain unmeasured. [Evaluation results](../eval/results/agent_contract_2026-12-08.json)

## Review chat guardrails (`/review-chat`)

| | Active engine |
|---|---|
| Render container and tests | **Deterministic input rails** in `app/guardrails/__init__.py` (`ENGINE = "deterministic-input-rails"`) check prompt injection, legal-advice requests, and scope (no legal keyword or overlap with the draft's evidence). The input rails require no network or keys. |
| NVIDIA NeMo Guardrails | **Not active anywhere.** `app/guardrails/config.yml` + `rails.co` are its declarative twin; `nemoguardrails` sits in the optional `guardrails` dependency group only (`uv sync --group guardrails`) and no service code imports it. |

Why not NeMo in the bundle: `nemoguardrails` pulls `fastembed`/`onnxruntime`/`numpy`/`pillow`/`tokenizers`
(measured on macOS arm64: site-packages 27 MB -> 179 MB, +152 MB; onnxruntime alone 80 MB; Linux wheels are larger),
and its intent matching needs an embedding model download or an LLM call at runtime, which the keyless
and offline-test requirements rule out. When provider selection falls back to the keyless mock, the endpoint returns
`refused=true` with provider `fallback`. Input-rail refusals log only the rail and engine names.

Answers can cite eligible source text from the request or from a tool result within the request's law scope. An invalid citation triggers one whole-answer rewrite if the correction attempt is still available. If the revised answer fails validation or the answer has no citations, the endpoint refuses it.

## Chat quota and client IP (backend `POST /api/reviews/{id}/chat`)

- Limits: 10 requests per IP hash per day, 200 per day overall (sentinel row `__global__`). The day is **UTC** (it resets at 09:00 KST).
- `IpHash = SHA256(ip + day + JOB_TOKEN)`. If `JOB_TOKEN` is empty the endpoint fails closed with 503 `CHAT_DISABLED`.
- Client IP is the connection's remote IP. With `TRUST_FORWARDED_FOR=true` the **last** `X-Forwarded-For` entry is used instead.
  That is only safe when the origin is reachable solely through one proxy that appends the real client address; if the origin is
  directly reachable or several proxies sit in front, leave it off (or all users behind the proxy share one bucket).
- A request that does not end with an answer from the AI service (upstream failure, cancellation, exception) is refunded; guardrail and keyless refusals are answers and stay counted.
- Chat history: only user turns reach the model, inside one labelled "prior UI transcript" user block; client-supplied assistant turns are dropped.
