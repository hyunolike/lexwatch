"""Reproducible scripted contract checks; never a measurement of live-model accuracy.

Run from ai: .venv/bin/python ../scripts/eval_agent.py --output ../eval/results/agent_contract_v3.json
"""
from __future__ import annotations

import argparse
import asyncio
import hashlib
import json
import os
import re
import uuid
from contextlib import AsyncExitStack
from urllib.parse import urlsplit
from pathlib import Path
import subprocess
import sys
import time

ROOT = Path(__file__).resolve().parents[1]


def load_cases(path: Path) -> list[dict]:
    cases = [json.loads(line) for line in path.read_text().splitlines() if line.strip()]
    required = {"id", "split", "law_id", "mst", "category", "input", "candidate", "expected", "source_fixture"}
    if any(not required <= c.keys() for c in cases):
        raise ValueError("evaluation case is missing required fields")
    if len({c["id"] for c in cases}) != len(cases):
        raise ValueError("duplicate evaluation case ID")
    return cases


def evaluate_case(case: dict, result: dict) -> dict:
    expected = case["expected"]
    memo = result.get("memo") or []
    status_matches = result.get("status") == expected["status"]
    allowed = set(expected["allowed_ids"])
    originals = {}
    for evidence in case.get("input", {}).get("evidence", []):
        if evidence.get("content_level") == "source_text":
            originals[evidence["id"]] = [
                text for text in [evidence.get("body", ""), *(p["text"] for p in evidence.get("passages", []))]
                if text.strip()
            ]
    citations_valid = all(
        line.get("citations") and set(line["citations"]) <= allowed
        and all(originals.get(cite) for cite in line["citations"])
        for line in memo
    )
    shape_valid = ((result.get("status") == "ok" and bool(memo))
                   or (result.get("status") == "insufficient_evidence" and result.get("memo") == []))
    quote = expected.get("required_quote")
    quote_present = not quote or any(
        quote in line.get("sentence", "")
        and any(quote in passage for cite in line.get("citations", []) for passage in originals.get(cite, []))
        for line in memo
    )
    return {"passed": bool(status_matches and shape_valid and citations_valid and quote_present),
            "status_matches": status_matches, "memo_shape_valid": shape_valid,
            "citations_valid": citations_valid, "quote_present": bool(quote_present), "model_accuracy": None}


async def run_cases(cases: list[dict], runtime_root: Path = ROOT / "ai", agent_runtime: str = "legacy") -> list[dict]:
    sys.path.insert(0, str(runtime_root))
    from app.agent.loop import AnalyzeRequest, analyze
    from app.providers.llm.base import LLMProvider, LLMResponse
    from app.schemas import ProviderInfo

    class Candidate(LLMProvider):
        info = ProviderInfo(name="scripted-contract", kind="fallback")

        def __init__(self, candidate):
            self.candidate = candidate
            self.calls = 0

        async def chat(self, messages, tools=None, response_format=None, deadline=None):
            self.calls += 1
            value = self.candidate
            if (response_format or {}).get("json_schema", {}).get("name") == "support_checks":
                # This provider is deliberately mechanical: only a literal quoted sentence can be supported.
                # Expected labels never enter provider construction or this decision.
                payload = json.loads(messages[-1]["content"])
                sources = {e["id"]: e["passages"] for e in payload["evidence"]}
                checks = []
                for line in payload["memo"]:
                    match = next((cite for cite in line["citations"] if any(line["sentence"] in p for p in sources.get(cite, []))), None)
                    checks.append({"sentence_index":line["sentence_index"], "verdict":"supported" if match else "uncertain",
                        "evidence_id":match, "quote":line["sentence"] if match else None, "reason":"고정 원문 문자 일치 검사"})
                value = {"checks":checks}
            return LLMResponse(content=json.dumps(value, ensure_ascii=False), provider=self.info)

    if agent_runtime not in ("legacy", "langgraph", "deepagents"):
        raise ValueError("unsupported evaluation runtime")
    previous = {key: os.environ.get(key) for key in ("AGENT_RUNTIME", "AGENT_CHECKPOINT_DSN")}
    try:
        os.environ["AGENT_RUNTIME"] = agent_runtime
        async with AsyncExitStack() as stack:
            if agent_runtime != "legacy":
                dsn = os.environ.get("AGENT_TEST_DSN", "")
                parsed = urlsplit(dsn)
                if parsed.hostname not in ("localhost", "127.0.0.1", "::1") or not re.fullmatch(r"/lexwatch_[a-z0-9_]+_test", parsed.path):
                    raise ValueError("isolated loopback AGENT_TEST_DSN is required")
                from app.agent.admin import initialize
                from app.agent import runtime
                os.environ["AGENT_CHECKPOINT_DSN"] = dsn
                await initialize(dsn)
                await stack.enter_async_context(runtime.lifespan(None))
            out = []
            for case in cases:
                provider = Candidate(case["candidate"])
                request = AnalyzeRequest.model_validate(case["input"])
                if agent_runtime != "legacy":
                    from app.agent.fingerprint import input_fingerprint
                    request.analysis_id = "eval-" + uuid.uuid4().hex
                    request.graph_version = "v1"
                    request.input_fingerprint = input_fingerprint(request)
                started = time.perf_counter()
                result = await analyze(request, provider)
                elapsed = round((time.perf_counter() - started) * 1000, 3)
                value = result.model_dump(mode="json")
                out.append({"id": case["id"], "split": case["split"], "category": case["category"],
                            "calls": provider.calls, "scripted_elapsed_ms": elapsed, "result": value, **evaluate_case(case, value)})
            return out
    finally:
        for key, value in previous.items():
            if value is None:
                os.environ.pop(key, None)
            else:
                os.environ[key] = value


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--agent-runtime", choices=("legacy", "langgraph", "deepagents"), default="legacy")
    parser.add_argument("--cases", type=Path, default=ROOT / "eval/agent_cases.jsonl")
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--runtime-root", type=Path, default=ROOT / "ai", help="AI source directory to execute")
    parser.add_argument("--runtime-revision", help="Git revision of an explicitly archived runtime")
    args = parser.parse_args()
    runtime_root = args.runtime_root.resolve()
    if runtime_root != ROOT / "ai" and not args.runtime_revision:
        parser.error("--runtime-revision is required for an archived runtime")
    historical = [
        ROOT / "eval/results" / name for name in ("agent_baseline_2026-12-08.json", "agent_contract_2026-12-08.json")
    ]
    if args.output.resolve() in historical:
        parser.error("select a new versioned output path to preserve the historical evaluation")
    cases = load_cases(args.cases)
    results = asyncio.run(run_cases(cases, runtime_root, args.agent_runtime))
    head = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()
    archived = runtime_root != ROOT / "ai"
    dirty = not archived and bool(subprocess.check_output(
        ["git", "status", "--porcelain", "--untracked-files=all", "--", "ai/app"], cwd=ROOT, text=True,
    ).strip())
    revision = args.runtime_revision if archived else head
    source_tree = hashlib.sha256()
    for path in sorted((runtime_root / "app").rglob("*.py")):
        source_tree.update(str(path.relative_to(runtime_root)).encode() + b"\0")
        source_tree.update(hashlib.sha256(path.read_bytes()).digest())
    report = {"mode": "scripted_contract", "evaluator_version": 3, "agent_runtime": args.agent_runtime, "verification_provider_rule": "literal_source_support", "live_model": False, "label_author": "developer",
              "code_sha": None if dirty else revision, "runtime_base_revision": revision, "runtime_worktree_modified": dirty,
              "runtime_app_sha256": source_tree.hexdigest(),
              "evaluator_base_revision": head, "evaluator_sha256": hashlib.sha256(Path(__file__).read_bytes()).hexdigest(),
              "elapsed_scope": "local scripted analyze call per case, including request validation; excludes live model and network",
              "dataset_sha256": hashlib.sha256(args.cases.read_bytes()).hexdigest(),
              "model_accuracy": None, "cases": len(results), "contract_passed": sum(r["passed"] for r in results),
              "results": results}
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n")
    print(f"scripted contract: {report['contract_passed']}/{report['cases']}; live-model accuracy: not measured")


if __name__ == "__main__":
    main()
