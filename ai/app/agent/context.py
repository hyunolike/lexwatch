"""Bound source material sent to models and track the IDs actually shown with text."""

from collections.abc import Sequence
import re

from app.agent.evidence import canonical_id, passage_window
from app.agent.prompts import TRUNC_MARK
from app.agent.validation import citation_problem
from app.schemas import Evidence, LawSummary

OMITTED = "본문 생략"
# Preserve space for an omission notice even if an earlier tool uses the rest of the budget.
TOOL_NOTICE_ROOM = 16


def _hinted_window(text: str, limit: int, question: str, hints: Sequence[str]) -> str:
    if not hints or len(text) <= limit:
        return passage_window(text, limit, question)

    words = set(re.findall(r"\w+", question))
    cues = [question, *sorted(words), *hints]

    def rank(window: str) -> tuple[int, int]:
        return (sum(len(word) for word in words if word in window),
                sum(1 for hint in hints if hint and hint in window))

    candidates = [(cue, passage_window(text, limit, cue)) for cue in cues]
    best_cue, best = max(candidates, key=lambda pair: rank(pair[1]))
    # If a second cited line fits, keep both distinct source windows with an explicit gap.
    gap = "\n…(중간 생략)\n"
    half = (limit - len(gap)) // 2
    missing = [hint for hint in hints if hint and hint in text and hint not in best]
    if not missing or half <= 0:
        return best
    primary = passage_window(text, half, best_cue)
    if rank(primary) < rank(best):
        return best
    alternatives = [passage_window(text, half, hint) for hint in missing if len(hint) <= half]
    alternatives = [window for window in alternatives if any(h in window for h in missing)]
    if not alternatives:
        return best
    second = max(alternatives, key=rank)
    return gap.join(sorted((primary, second), key=text.index))


def _body(item: Evidence, limit: int, query: str, hints: Sequence[str]) -> str:
    parts = list(dict.fromkeys(text for text in [item.body, *(p.text for p in item.passages)] if text.strip()))
    if not parts:
        return ""
    combined = "\n\n".join(parts)
    if not item.truncated and len(combined) <= limit:
        return combined
    # Reserve a window for each separate passage. Short passages leave more room for long ones.
    room = limit - 2 * (len(parts) - 1) - len(TRUNC_MARK)
    windows = list(parts)
    order = sorted(range(len(parts)), key=lambda n: len(parts[n]))
    for offset, i in enumerate(order):
        remaining = len(parts) - offset
        windows[i] = _hinted_window(parts[i], max(0, room // remaining), query, hints)
        room -= len(windows[i])
    return "\n\n".join(windows) + (TRUNC_MARK if item.truncated or windows != parts else "")


def render_sources(items: Sequence[Evidence], law: LawSummary | None, limit: int, *,
                   item_limit: int = 4000, query: str = "", hints: dict[str, list[str]] | None = None) -> tuple[str, set[str]]:
    """IDs in the omitted list remain discoverable but cannot authorize a citation."""
    if not items:
        return "(없음)"[:limit], set()
    blocks = []
    visible = set()
    used = 0
    remainder = ""
    for i, item in enumerate(items):
        problem = citation_problem(item, law)
        body = _body(item, item_limit, query, (hints or {}).get(canonical_id(item.id), []))
        block = f"[{item.id}]{' (인용 불가)' if problem else ''} {item.title}\n{body}"
        extra = len(block) + (2 if blocks else 0)
        if used + extra + (len(OMITTED) + 3 if i + 1 < len(items) else 0) > limit:
            rest = items[i:]
            label = f"{OMITTED} ({len(rest)}건)"
            if used + len(label) + 2 > limit:
                label = OMITTED
            names = ", ".join(e.id for e in rest)
            remainder = (label + ": " + names) if used + len(label) + len(names) + 4 <= limit else label
            break
        blocks.append(block)
        used += extra
        if body and not problem:
            visible.add(canonical_id(item.id))
    if remainder:
        blocks.append(remainder)
    return "\n\n".join(blocks)[:limit], visible
