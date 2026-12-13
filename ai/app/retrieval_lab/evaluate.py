from __future__ import annotations

import hashlib
import importlib.metadata
import json
from datetime import datetime, timezone
from pathlib import Path

from app.rag.lexical import tokenize
from .scoring import bm25, dense, fuse, article_ranking, checked_vector
from .tokenization import KiwiTokenizer, query_tokens, POLICY

MODEL = "@cf/baai/bge-m3"
DIM = 1024
METHODS = [
    {"id": "bm25-bigram", "name": "BM25 · 기존 토큰"},
    {"id": "bm25-kiwi", "name": "BM25 · Kiwi"},
    {"id": "dense-cache", "name": "Dense · 저장 벡터"},
    {"id": "hybrid-bigram", "name": "Hybrid · 기존 토큰"},
    {"id": "hybrid-kiwi", "name": "Hybrid · Kiwi"},
]
SOURCE_PATHS = {f"fixtures/lawapi/recorded/current/law_{i}.json" for i in ("001872", "010199", "011357")} | {"fixtures/retrieval/queries.jsonl", "fixtures/retrieval/embeddings.json"}


def digest(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def load_inputs(root: Path, corpus_path: Path | None = None, cache_path: Path | None = None):
    manifest = json.loads((root / "fixtures/retrieval-lab/sources.json").read_text())
    if manifest["schemaVersion"] != 1 or set(manifest["files"]) != SOURCE_PATHS:
        raise ValueError("unexpected source manifest")
    for path, expected in manifest["files"].items():
        if digest((root / path).read_bytes()) != expected:
            raise ValueError(f"source digest mismatch: {path}")
    raw = (corpus_path or root / "fixtures/retrieval-lab/corpus.json").read_bytes()
    if digest(raw) != manifest["corpusSha256"]:
        raise ValueError("corpus digest mismatch")
    raw_cache = (cache_path or root / "fixtures/retrieval/embeddings.json").read_bytes()
    if digest(raw_cache) != manifest["files"]["fixtures/retrieval/embeddings.json"]:
        raise ValueError("cache digest mismatch")
    corpus, cache = json.loads(raw), json.loads(raw_cache)
    if corpus["schemaVersion"] != 1 or corpus["sources"] != manifest["files"] or corpus["model"] != MODEL or corpus["dim"] != DIM or cache["model"] != MODEL or cache["dim"] != DIM:
        raise ValueError("corpus/cache model or provenance mismatch")
    for v in cache["vectors"].values():
        checked_vector(v, DIM)
    corpus["_corpusSha256"] = digest(raw)
    return corpus, cache


def vector(cache, kind, text):
    key = digest(f"{MODEL}\0{kind}\0{text}".encode())
    try:
        v = cache["vectors"][key]
    except KeyError as e:
        raise ValueError("missing cached vector; network refill is forbidden") from e
    checked_vector(v, DIM)
    return v


def measure(answers, ranked):
    import ir_measures as ir
    metrics = {"recall5": ir.R @ 5, "recall10": ir.R @ 10, "ndcg10": ir.nDCG @ 10, "mrr10": ir.RR @ 10}
    values = ir.calc_aggregate(list(metrics.values()), [ir.Qrel("q", a, 1) for a in answers],
        [ir.ScoredDoc("q", a, float(len(ranked) - n)) for n, a in enumerate(ranked)])
    return {key: values[value] for key, value in metrics.items()}


def evaluate(corpus, cache):
    kiwi = KiwiTokenizer()
    laws = {l["id"]: l for l in corpus["laws"]}
    if len(laws) != 3 or len(corpus["queries"]) != 36 or len({q["id"] for q in corpus["queries"]}) != 36:
        raise ValueError("invalid query/corpus cardinality")
    prepared = {}
    for lid, law in laws.items():
        chunks = law["chunks"]
        if len({c["id"] for c in chunks}) != len(chunks):
            raise ValueError("duplicate chunk")
        for c in chunks:
            if c["tokens"] != tokenize(c["text"]):
                raise ValueError(".NET/Python document tokenizer mismatch")
        base = [{**c, "vector": vector(cache, "passage", c["text"])} for c in chunks]
        prepared[lid] = (base, [{**c, "tokens": kiwi(c["text"])} for c in base])
    cases = []
    for q in corpus["queries"]:
        cs, ks = prepared[q["lawId"]]
        ids = {c["evidenceId"] for c in cs}
        if not q["answers"] or len(set(q["answers"])) != len(q["answers"]) or not set(q["answers"]) <= ids:
            raise ValueError("invalid answer evidence")
        qt = query_tokens(q["parts"], tokenize)
        if qt != q["tokens"] or q["text"] != "\n".join(p["text"] for p in q["parts"]):
            raise ValueError(".NET/Python query tokenizer mismatch")
        kt = query_tokens(q["parts"], kiwi)
        b, k = bm25(cs, qt), bm25(ks, kt)
        d = dense(cs, vector(cache, "query", q["text"]))
        paths = [b, k, d, fuse(b, d, cs), fuse(k, d, cs)]
        methods = {}
        lookup = {c["id"]: c for c in cs}
        for m, ranking in zip(METHODS, paths):
            ranked = article_ranking(ranking, cs)
            seen = set()
            top = []
            for cid, score in ranking:
                c = lookup[cid]
                if c["evidenceId"] not in seen:
                    seen.add(c["evidenceId"])
                    if len(top) < 10:
                        top.append({"evidenceId": c["evidenceId"], "chunkId": cid, "score": float(score)})
            methods[m["id"]] = {"metrics": measure(q["answers"], ranked), "ranking": ranked, "top": top}
        cases.append({"id": q["id"], "lawId": q["lawId"], "lawName": laws[q["lawId"]]["name"], "type": q["type"], "query": q["text"],
            "answers": q["answers"], "tokens": {"bigram": qt, "kiwi": kt}, "methods": methods})

    def aggregate(items):
        return {m["id"]: {metric: sum(c["methods"][m["id"]]["metrics"][metric] for c in items) / len(items)
            for metric in ("recall5", "recall10", "ndcg10", "mrr10")} for m in METHODS}

    evidence = {c["id"]: {"evidenceId": c["evidenceId"], "text": c["text"]} for l in corpus["laws"] for c in l["chunks"]}
    return {"schemaVersion": 1, "provenance": {"generatedAt": datetime.now(timezone.utc).isoformat(), "model": MODEL,
        "note": "녹화 법령 3개와 작성자 평가 질문 36개. 저장 벡터 사용. 현재 법률 정확도·실시간 검색 평가가 아닙니다.",
        "sourceHashes": corpus["sources"], "corpusSha256": corpus["_corpusSha256"], "tokenPolicy": POLICY,
        "libraries": {n: importlib.metadata.version(n) for n in ("kiwipiepy", "kiwipiepy-model", "ir-measures")},
        "parameters": {"k1": 1.4, "b": 0.75, "pathLimit": 50, "rrfK": 60, "rankLimit": 20}},
        "methods": METHODS, "summary": aggregate(cases), "byType": {t: aggregate([c for c in cases if c["type"] == t]) for t in sorted({c["type"] for c in cases})},
        "cases": cases, "evidence": evidence}
