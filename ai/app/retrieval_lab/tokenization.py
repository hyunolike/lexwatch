"""Pinned experimental Korean token policy, separate from production tokenization."""
from __future__ import annotations

import re
from collections.abc import Callable

RETAINED = frozenset("NNG NNP NNB NR NP VV VA VX VCP VCN MM MAG MAJ SN SL SH".split())
POLICY = "kiwi-cong-form-pos-article-id-v1"


class KiwiTokenizer:
    def __init__(self):
        from kiwipiepy import Kiwi
        self.kiwi = Kiwi(num_workers=1, model_type="cong")

    def __call__(self, text: str) -> list[str]:
        entries = [(t.start, 1, t.form.lower()) for t in self.kiwi.tokenize(text) if t.tag.split("-")[0] in RETAINED]
        entries += [(m.start(), 0, m.group().lower()) for m in re.finditer(r"제\d+조(?:의\d+)?", text)]
        return [form for _, _, form in sorted(entries, key=lambda t: (t[0], t[1])) if form]


def query_tokens(parts: list[dict], tokenize: Callable[[str], list[str]]) -> list[str]:
    seen: set[str] = set()
    out: list[str] = []
    for part in parts:
        count = 0
        for token in tokenize(part["text"]):
            if count >= part["quota"]:
                break
            if token not in seen:
                seen.add(token)
                out.append(token)
                count += 1
    return out
