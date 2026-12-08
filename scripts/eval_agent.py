"""Reproducible scripted contract checks; never a measurement of live-model accuracy.

Run from ai: .venv/bin/python ../scripts/eval_agent.py --output ../eval/results/agent_baseline_2026-12-08.json
"""
from __future__ import annotations

import argparse
import asyncio
import hashlib
import json
from pathlib import Path
import subprocess
import sys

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
    citations_valid = all(s.get("citations") and set(s["citations"]) <= allowed for s in memo)
    if result.get("status") == "ok" and not memo:
        citations_valid = False
    quote = expected.get("required_quote")
    quote_present = not quote or quote in "\n".join(s.get("sentence", "") for s in memo)
    return {"passed": bool(status_matches and citations_valid and quote_present),
            "status_matches": status_matches, "citations_valid": citations_valid,
            "quote_present": bool(quote_present), "model_accuracy": None}


async def run_cases(cases: list[dict]) -> list[dict]:
    sys.path.insert(0, str(ROOT / "ai"))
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
            return LLMResponse(content=json.dumps(self.candidate, ensure_ascii=False), provider=self.info)

    out = []
    for case in cases:
        provider = Candidate(case["candidate"])
        result = await analyze(AnalyzeRequest.model_validate(case["input"]), provider)
        value = result.model_dump(mode="json")
        out.append({"id": case["id"], "split": case["split"], "category": case["category"],
                    "calls": provider.calls, "result": value, **evaluate_case(case, value)})
    return out


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cases", type=Path, default=ROOT / "eval/agent_cases.jsonl")
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    cases = load_cases(args.cases)
    results = asyncio.run(run_cases(cases))
    report = {"mode": "scripted_contract", "live_model": False, "label_author": "developer",
              "code_sha": subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip(),
              "dataset_sha256": hashlib.sha256(args.cases.read_bytes()).hexdigest(),
              "model_accuracy": None, "cases": len(results), "contract_passed": sum(r["passed"] for r in results),
              "results": results}
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n")
    print(f"scripted contract: {report['contract_passed']}/{report['cases']}; live-model accuracy: not measured")


if __name__ == "__main__":
    main()
