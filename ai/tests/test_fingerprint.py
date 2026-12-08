import hashlib
import json
from pathlib import Path

from app.agent.loop import AnalyzeRequest


def test_cross_language_golden_business_fingerprints():
    from app.agent.fingerprint import canonical_bytes, input_fingerprint

    vectors = json.loads(
        (Path(__file__).resolve().parents[2] / "fixtures/retrieval/provenance_golden.json").read_text()
    )["fingerprint"]
    assert len(vectors) >= 3
    for v in vectors:
        req = AnalyzeRequest.model_validate(v["request"])
        assert canonical_bytes(req) == v["canonical"].encode("ascii")
        assert input_fingerprint(req) == v["sha256"] == hashlib.sha256(v["canonical"].encode()).hexdigest()
