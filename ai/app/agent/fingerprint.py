"""Stable JSON projection shared with the workflow's frozen input."""

import hashlib
import json
from datetime import UTC

from app.agent.loop import AnalyzeRequest


def canonical_bytes(req: AnalyzeRequest) -> bytes:
    data = req.model_dump(mode="json", exclude={"analysis_id", "input_fingerprint", "graph_version"})
    for item, projection in zip(req.evidence, data["evidence"], strict=True):
        if item.fetched_at is not None:
            stamp = item.fetched_at
            if stamp.tzinfo is None:
                stamp = stamp.replace(tzinfo=UTC)
            projection["fetched_at"] = (
                stamp.astimezone(UTC).isoformat(timespec="milliseconds").replace("+00:00", "Z")
            )
    return json.dumps(data, ensure_ascii=True, sort_keys=True, separators=(",", ":")).encode("ascii")


def input_fingerprint(req: AnalyzeRequest) -> str:
    return hashlib.sha256(canonical_bytes(req)).hexdigest()
