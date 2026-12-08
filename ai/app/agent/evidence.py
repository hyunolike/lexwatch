"""Original text and source identity are separate from rendered model context."""
from __future__ import annotations

from datetime import datetime, timezone
import hashlib
import re
import unicodedata

from app.schemas import Evidence, EvidencePassage

TOOL_CONTEXT_LIMIT = 8000


def normalize_source(text: str) -> str:
    return "\n".join(line.rstrip() for line in unicodedata.normalize("NFC", text).replace("\r\n", "\n").replace("\r", "\n").split("\n"))


def source_digest(text: str) -> str:
    return hashlib.sha256(normalize_source(text).encode()).hexdigest()


def canonical_id(value: str) -> str:
    parts = value.split(":", 2)
    if len(parts) == 3 and parts[0] in {"law", "oldnew"}:
        match = re.fullmatch(r"(?:제)?(\d+)(?:조(?:의(\d+))?|의(\d+)조?)?", parts[2].strip())
        if match:
            branch_no = match[2] or match[3]
            branch = f"의{branch_no}" if branch_no else ""
            return f"{parts[0]}:{parts[1]}:제{match[1]}조{branch}"
    return value


def evidence_text(evidence: Evidence) -> str:
    parts = [evidence.body]
    parts += [p.text for p in evidence.passages if p.text not in evidence.body]
    return "\n\n".join(parts)


def passage_window(text: str, limit: int, query: str = "") -> str:
    """Keep an exact source slice around the query and its surrounding text."""
    if len(text) <= limit:
        return text
    terms = [*query.splitlines(), *sorted(query.split(), key=len, reverse=True)]
    match = next((text.find(term) for term in terms if term and term in text), 0)
    start = max(0, min(match - limit // 3, len(text) - limit))
    paragraph = text.rfind("\n", start, match)
    if paragraph >= start and match - paragraph < limit // 3:
        start = min(paragraph + 1, len(text) - limit)
    return text[start:start + limit]


def original_evidence(*, id: str, kind: str, title: str, body: str, source_id: str,
                      source_url: str, source_mst: str | None = None, effective_date=None, query: str = "") -> Evidence:
    original = normalize_source(body).strip()
    if not original:
        raise ValueError("EMPTY_SOURCE_TEXT")
    passage = passage_window(original, 4000, query)
    return Evidence(id=canonical_id(id), kind=kind, title=title, body=passage,
                    source_id=source_id, source_url=source_url, source_mst=source_mst,
                    effective_date=effective_date, fetched_at=datetime.now(timezone.utc),
                    body_sha256=source_digest(passage), source_sha256=source_digest(original),
                    content_level="source_text", truncated=len(original) > len(passage))


def merge_evidence(before: Evidence, incoming: Evidence) -> Evidence:
    if canonical_id(before.id) != canonical_id(incoming.id):
        raise ValueError("EVIDENCE_CONFLICT")
    for name in ("source_mst", "source_sha256"):
        a, b = getattr(before, name), getattr(incoming, name)
        if a and b and a != b:
            raise ValueError("EVIDENCE_CONFLICT")
    parts = list(before.passages)
    known = {source_digest(before.body), *(p.body_sha256 for p in parts)}
    for text, sha in [(incoming.body, incoming.source_sha256), *[(p.text, p.source_sha256) for p in incoming.passages]]:
        digest = source_digest(text)
        if digest in known or text in before.body:
            continue
        if len(parts) >= 2 or len(text) > 4000:
            raise ValueError("CONTEXT_BUDGET_EXCEEDED")
        parts.append(EvidencePassage(text=text, body_sha256=digest, source_sha256=sha or digest))
        known.add(digest)
    return before.model_copy(update={"passages": parts})
