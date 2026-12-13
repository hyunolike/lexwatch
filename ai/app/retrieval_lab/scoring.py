"""Deterministic per-law ranking; labels are deliberately not inputs here."""
from __future__ import annotations

import math
from collections import Counter
from fractions import Fraction


def _sort(scores, chunks, limit=50):
    order = {c["id"]: (c["ord"], c["id"]) for c in chunks}
    return sorted(scores, key=lambda h: (-h[1], *order[h[0]]))[:limit]


def bm25(chunks: list[dict], tokens: list[str]) -> list[tuple[str, float]]:
    docs = [Counter(c["tokens"]) for c in chunks]
    df: Counter = Counter()
    for d in docs:
        df.update(d.keys())
    n = len(docs)
    avg = sum(sum(d.values()) for d in docs) / max(n, 1) or 1
    query = Counter(tokens)
    hits = []
    for c, d in zip(chunks, docs):
        length = sum(d.values())
        score = 0.0
        for tok, count in query.items():
            tf = d.get(tok, 0)
            if tf:
                score += count * math.log(1 + (n - df[tok] + 0.5) / (df[tok] + 0.5)) * tf * 2.4 / (tf + 1.4 * (0.25 + 0.75 * length / avg))
        if score > 0:
            hits.append((c["id"], score))
    return _sort(hits, chunks)


def checked_vector(v: list, dim: int) -> float:
    if not isinstance(v, list) or len(v) != dim or any(isinstance(x, bool) or not isinstance(x, (int, float)) or not math.isfinite(x) for x in v):
        raise ValueError("invalid dense vector")
    norm = math.sqrt(sum(x * x for x in v))
    if not math.isfinite(norm) or norm == 0:
        raise ValueError("invalid zero dense vector")
    return norm


def dense(chunks: list[dict], query: list[float]) -> list[tuple[str, float]]:
    qn = checked_vector(query, len(query))
    scores = []
    for c in chunks:
        v = c["vector"]
        vn = checked_vector(v, len(query))
        scores.append((c["id"], sum(x * y for x, y in zip(query, v)) / (qn * vn)))
    return _sort(scores, chunks)


def fuse(left, right, chunks):
    scores = {}
    for path in (left, right):
        for rank, (key, _) in enumerate(path, 1):
            scores[key] = scores.get(key, Fraction()) + Fraction(1, 60 + rank)
    return _sort(list(scores.items()), chunks, 100)


def article_ranking(ranked, chunks, limit=20):
    ids = {c["id"]: c["evidenceId"] for c in chunks}
    return list(dict.fromkeys(ids[cid] for cid, _ in ranked))[:limit]
