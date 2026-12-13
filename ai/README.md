# LexWatch AI service

## Offline retrieval lab

Install the optional tools with `uv sync --group retrieval-lab`. They are not part of the production Docker installation or API startup imports. Kiwi 0.25.1 uses the bundled `cong` model (single worker); ir-measures 0.4.3 computes Recall@5/10, nDCG@10 and MRR@10. No embedding, LLM or law API is called during evaluation.

From the repository root, export with `dotnet run --project backend/tools/LexWatch.RetrievalLab -- --output fixtures/retrieval-lab/corpus.json`. Then, from `ai/`, run `uv run --group retrieval-lab python -m app.retrieval_lab --output ../eval/results/free_retrieval_lab_2026-12-13.json --web-output ../web/src/data/retrieval-lab.json`. The CLI blocks network connections and verifies the pinned source/cache/corpus hashes. Missing vectors fail rather than trigger a paid API fallback. Initial dependency installation can require network access.

Data changes need an explicit review of `fixtures/retrieval-lab/sources.json`. The exporter's `--bootstrap` skips only the approved corpus hash check to produce a new candidate corpus; it never updates the manifest and still checks all source hashes. Review and pin the new corpus before normal evaluation. Do not refresh the hashes automatically to hide a mismatch.

The web page compares 36 author-written queries over recorded laws, not arbitrary live searches or legal accuracy. See [specification](../docs/features/free-retrieval-lab/spec.md).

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

## Deep Agents

`AGENT_RUNTIME=deepagents` runs the actual Deep Agents 0.7.46 harness inside the guarded LangGraph analysis. Planning, one-level source-researcher delegation and thread-scoped virtual notes share the same call/time budget. `/evidence/` is read-only; only the main agent can write `/notes/`. Host filesystem, shell, cross-thread memory, implicit file offloading and automatic summarization are disabled. Every model response may request only one tool; a multi-tool batch is rejected before execution. The standard citation verification and bounded repair still decide whether a draft is returned. Both `legacy` and `langgraph` remain available.

Deep checkpoints use the `deepagents-v1` namespace and a closed public JSON/message serializer. Current namespace state plus pending writes across the same thread are conservatively limited to 1MiB under the existing owner transaction. No new business DB migration is required. Deployment activation is conditional on the [Deep Agents verification and rollout plan](../docs/features/deep-agents/plan.md); adding the dependency alone does not change the production mode.

Production runs `deepagents` with the existing Groq provider selected explicitly after the native output fix. Actual process restart, completed replay, .NET single-draft persistence and langgraph rollback/reactivation passed. See the [production activation evidence](../docs/features/deep-agents/reviews/2026-12-09-production-activation-v2.md). Cloudflare remains quota-limited; restore automatic provider routing only after verification.

The parent also accepts a schema-backed `JSON` final-candidate tool for providers that emit native output calls. It consumes the same tool budget and ends only the inner research harness; common evidence verification and .NET approval still run. Plain JSON content remains supported, without an extra finalization model call. The researcher does not expose this tool.
