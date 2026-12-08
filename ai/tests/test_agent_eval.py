"""The evaluation must expose failures instead of grading canned successful replies."""
import importlib.util
from pathlib import Path

import pytest

ROOT = Path(__file__).resolve().parents[2]


def evaluator():
    path = ROOT / "scripts/eval_agent.py"
    assert path.exists(), "agent evaluation runner is not implemented"
    spec = importlib.util.spec_from_file_location("agent_evaluation", path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def test_cases_are_reproducible_and_holdout_groups_do_not_leak():
    cases = evaluator().load_cases(ROOT / "eval/agent_cases.jsonl")
    assert len(cases) >= 40
    assert len({c["id"] for c in cases}) == len(cases)
    groups = {split: {(c["law_id"], c["mst"]) for c in cases if c["split"] == split}
              for split in ("dev", "holdout")}
    assert groups["dev"] and groups["holdout"]
    assert groups["dev"].isdisjoint(groups["holdout"])
    assert {"missing_source", "mixed_citation", "version_conflict", "exception", "insufficient"} <= {c["category"] for c in cases}
    assert all((ROOT / c["source_fixture"]).is_file() for c in cases)


def test_evaluator_counts_unsupported_success_as_failure():
    case = {"expected": {"status": "insufficient_evidence", "allowed_ids": ["law:1:제1조"]}}
    wrong = {"status": "ok", "memo": [{"sentence": "잘못된 주장", "citations": ["fake:9"]}]}
    score = evaluator().evaluate_case(case, wrong)
    assert not score["passed"]
    assert not score["status_matches"]
    assert not score["citations_valid"]


def test_evaluator_does_not_invent_model_quality_or_missing_results():
    case = {"expected": {"status": "ok", "allowed_ids": ["law:1:제1조"], "required_quote": "원문"}}
    result = {"status": "ok", "memo": [{"sentence": "원문", "citations": ["law:1:제1조"]}]}
    score = evaluator().evaluate_case(case, result)
    assert score["passed"]
    assert score["model_accuracy"] is None
    assert not evaluator().evaluate_case(case, {})["passed"]
