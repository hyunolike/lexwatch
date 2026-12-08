"""Bound source material sent to models and track the IDs actually shown with text."""

from collections.abc import Sequence

from app.agent.evidence import canonical_id, passage_window
from app.agent.prompts import TRUNC_MARK
from app.agent.validation import citation_problem
from app.schemas import Evidence, LawSummary

OMITTED = "본문 생략"
# Preserve space for an omission notice even if an earlier tool uses the rest of the budget.
TOOL_NOTICE_ROOM = 16


def _body(item: Evidence, limit: int, query: str) -> str:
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
        windows[i] = passage_window(parts[i], max(0, room // remaining), query)
        room -= len(windows[i])
    return "\n\n".join(windows) + (TRUNC_MARK if item.truncated or windows != parts else "")


def render_sources(items: Sequence[Evidence], law: LawSummary | None, limit: int, *,
                   item_limit: int = 4000, query: str = "", hints: dict[str, str] | None = None) -> tuple[str, set[str]]:
    """IDs in the omitted list remain discoverable but cannot authorize a citation."""
    if not items:
        return "(없음)"[:limit], set()
    blocks = []
    visible = set()
    used = 0
    remainder = ""
    for i, item in enumerate(items):
        problem = citation_problem(item, law)
        hint = (hints or {}).get(canonical_id(item.id), "")
        body = _body(item, item_limit, query + "\n" + hint)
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
