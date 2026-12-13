import json
import importlib.util
import math
import shutil
import subprocess
import sys
from pathlib import Path

import pytest

from app.retrieval_lab.scoring import bm25, dense, fuse, article_ranking
from app.retrieval_lab.tokenization import query_tokens, KiwiTokenizer
from app.retrieval_lab.evaluate import measure, load_inputs, evaluate

ROOT = Path(__file__).resolve().parents[2]
requires_lab = pytest.mark.skipif(importlib.util.find_spec("kiwipiepy") is None or importlib.util.find_spec("ir_measures") is None,
    reason="install the optional retrieval-lab group; CI installs and tests it")


def test_git_autocrlf_checkout_keeps_pinned_input_hashes(tmp_path):
    """Use a real checkout conversion rather than merely inspect attributes."""
    manifest = json.loads((ROOT / "fixtures/retrieval-lab/sources.json").read_text())
    files = [*manifest["files"], "fixtures/retrieval-lab/corpus.json", "fixtures/retrieval-lab/sources.json"]
    tree = tmp_path / "tree"
    tree.mkdir()
    for name in files + ([".gitattributes"] if (ROOT / ".gitattributes").exists() else []):
        dest = tree / name
        dest.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(ROOT / name, dest)
    def git(*args):
        subprocess.run(["git", *args], cwd=tree, check=True, capture_output=True)
    git("init", "-q")
    git("-c", "core.autocrlf=false", "add", ".")
    checkout = tmp_path / "checkout"
    git("-c", "core.autocrlf=true", "checkout-index", "--all", f"--prefix={checkout}/")
    load_inputs(checkout)


@requires_lab
def test_cli_invalid_second_destination_preserves_both_previous_results(tmp_path):
    report = tmp_path / "report.json"
    report.write_bytes(b"previous report")
    directory = tmp_path / "web.json"
    directory.mkdir()
    marker = directory / "keep.txt"
    marker.write_bytes(b"previous web")
    result = subprocess.run([sys.executable, "-m", "app.retrieval_lab", "--root", str(ROOT),
        "--output", str(report), "--web-output", str(directory)], capture_output=True)
    assert result.returncode != 0
    assert report.read_bytes() == b"previous report"
    assert marker.read_bytes() == b"previous web"


def test_output_replacement_failure_restores_both_previous_results(tmp_path, monkeypatch):
    from app.retrieval_lab import __main__ as cli
    from app.retrieval_lab import evaluate as calculator
    report, web = tmp_path / "report.json", tmp_path / "web.json"
    report.write_bytes(b"previous report")
    web.write_bytes(b"previous web")
    monkeypatch.setattr(sys, "argv", ["lab", "--output", str(report), "--web-output", str(web)])
    # Isolate publishing from the already covered expensive search calculation.
    monkeypatch.setattr(calculator, "load_inputs", lambda *args: ({}, {}))
    monkeypatch.setattr(calculator, "evaluate", lambda *args: {"cases": [], "summary": {}, "provenance": {"libraries": {}}})
    replace = cli.os.replace
    failed = False
    def fail_second_once(source, destination):
        nonlocal failed
        if Path(destination) == web and not failed:
            failed = True
            raise PermissionError("simulated second destination I/O failure")
        return replace(source, destination)
    monkeypatch.setattr(cli.os, "replace", fail_second_once)
    with pytest.raises(PermissionError):
        cli.main()
    assert report.read_bytes() == b"previous report"
    assert web.read_bytes() == b"previous web"


def chunks():
    return [
        {"id": "a#1", "evidenceId": "a", "ord": 0, "text": "연장 근로", "tokens": ["근로", "근로"], "vector": [1.0, 0.0]},
        {"id": "a#2", "evidenceId": "a", "ord": 1, "text": "근로", "tokens": ["근로"], "vector": [0.5, 0.5]},
        {"id": "b#1", "evidenceId": "b", "ord": 2, "text": "보험", "tokens": ["보험"], "vector": [0.0, 1.0]},
    ]


def test_bm25_excludes_nonmatching_chunks_and_uses_document_frequency():
    hits = bm25(chunks(), ["근로"])
    assert [h[0] for h in hits] == ["a#1", "a#2"]
    # N=3, df=2, average length=4/3; independent hand calculation.
    assert hits[0][1] == pytest.approx(math.log(1.6) * 4.8 / 3.925)
    assert bm25(chunks(), []) == []


def test_cosine_and_rrf_use_stable_ties_and_deduplicate_articles():
    cs = chunks()
    assert [h[0] for h in dense(cs, [0.0, 1.0])] == ["b#1", "a#2", "a#1"]
    merged = fuse([("a#1", 10), ("b#1", 1)], [("b#1", 1), ("a#1", 0)], cs)
    assert [h[0] for h in merged] == ["a#1", "b#1"]
    assert article_ranking([("a#1", 1), ("a#2", 0.5), ("b#1", 0.1)], cs) == ["a", "b"]


def test_query_quotas_deduplicate_globally_without_spending_quota_on_repeats():
    parts = [{"text": "a a b c", "quota": 2}, {"text": "a d e", "quota": 1}]
    assert query_tokens(parts, str.split) == ["a", "b", "d"]


@requires_lab
def test_actual_kiwi_preserves_complete_article_identifiers_and_numbers():
    tokenize = KiwiTokenizer()
    ts = tokenize("제56조의2에 따른 150원 지급과 근로자의 임금")
    assert "제56조의2" in ts
    assert "150" in ts
    assert "근로자" in ts and "임금" in ts
    assert "의" not in ts and "과" not in ts


@requires_lab
def test_ir_measures_reports_cutoff_and_multi_answer_recall():
    got = measure(["a", "z"], ["x", "a", "y"])
    assert got["recall5"] == 0.5 and got["recall10"] == 0.5
    assert got["mrr10"] == 0.5
    assert got["ndcg10"] == pytest.approx((1 / math.log2(3)) / (1 + 1 / math.log2(3)))


@requires_lab
def test_pinned_inputs_and_real_kiwi_evaluate_without_network(monkeypatch):
    import socket
    def deny(*args, **kwargs):
        raise AssertionError("evaluation attempted network access")
    monkeypatch.setattr(socket.socket, "connect", deny)
    corpus, cache = load_inputs(ROOT)
    result = evaluate(corpus, cache)
    assert len(result["cases"]) == 36
    assert len(result["methods"]) == 5
    assert result["provenance"]["libraries"]["kiwipiepy"]
    assert result["provenance"]["corpusSha256"] == json.loads((ROOT / "fixtures/retrieval-lab/sources.json").read_text())["corpusSha256"]
    baseline = json.loads((ROOT / "eval/results/retrieval_bge-m3_2026-11-22.json").read_text())
    for mode, current in [("Bm25", "bm25-bigram"), ("Dense", "dense-cache"), ("Hybrid", "hybrid-bigram")]:
        assert result["summary"][current]["recall10"] == pytest.approx(baseline["summary"][mode]["all"]["recall10"])
    for case in result["cases"]:
        assert all(h["evidenceId"].startswith(f'law:{case["lawId"]}:') for m in case["methods"].values() for h in m["top"])


def test_source_hash_rejects_finite_vector_edit(tmp_path):
    for p in ["fixtures/retrieval-lab", "fixtures/retrieval", "fixtures/lawapi/recorded/current"]:
        shutil.copytree(ROOT / p, tmp_path / p)
    p = tmp_path / "fixtures/retrieval/embeddings.json"
    cache = json.loads(p.read_text())
    next(iter(cache["vectors"].values()))[0] += 0.01
    p.write_text(json.dumps(cache))
    with pytest.raises(ValueError, match="digest"):
        load_inputs(tmp_path)


@pytest.mark.parametrize("bad", [float("nan"), float("inf"), 0.0])
def test_invalid_dense_vectors_are_rejected(bad):
    cs = chunks()
    cs[0]["vector"] = [bad, 0.0]
    with pytest.raises(ValueError, match="vector"):
        dense(cs, [1.0, 0.0])
