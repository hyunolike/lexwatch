import json
from pathlib import Path

import httpx

import app.critique.judge as judge_mod
from app.critique.rules import RULES
from app.main import app
from app.providers.llm.base import LLMProvider, LLMResponse
from app.schemas import ProviderInfo

CASES = Path(__file__).resolve().parents[2] / "eval" / "critic_cases.jsonl"
EV = [{"id": "law:1:9", "kind": "law_article", "title": "t", "body": "제9조 본문"}]
REQ = {"run_id": "r", "memo": [{"sentence": "s0", "citations": ["law:1:9"]}, {"sentence": "s1", "citations": ["law:1:9"]}], "evidence": EV}


class Scripted(LLMProvider):
    info = ProviderInfo(name="scripted", kind="fallback")

    def __init__(self, payload):
        self.payload = payload
        self.seen: list[list[dict]] = []

    async def chat(self, messages, tools=None, response_format=None, deadline=None):
        self.seen.append(messages)
        return LLMResponse(content=json.dumps(self.payload, ensure_ascii=False), provider=self.info)


async def post(monkeypatch, llm, body):
    monkeypatch.setattr(judge_mod, "get_llm", lambda: llm)
    async with httpx.AsyncClient(transport=httpx.ASGITransport(app=app), base_url="http://t") as c:
        return await c.post("/critique", json=body)


async def test_rules_are_included_in_prompt_when_enabled(monkeypatch):
    llm = Scripted({"findings": []})
    r = await post(monkeypatch, llm, REQ)
    assert r.status_code == 200
    system = llm.seen[0][0]["content"]
    assert all(k in system for k in RULES)
    llm2 = Scripted({"findings": []})
    await post(monkeypatch, llm2, {**REQ, "use_rules": False})
    assert "OC-01" not in llm2.seen[0][0]["content"]


async def test_findings_out_of_range_sentence_index_are_dropped(monkeypatch):
    f = lambda i, r: {"sentence_index": i, "rule_id": r, "message": "m"}  # noqa: E731
    llm = Scripted({"findings": [f(1, "OC-04"), f(5, "OC-04"), f(-1, "OC-04"), f(0, "OC-99")]})
    b = (await post(monkeypatch, llm, REQ)).json()
    assert [(x["sentence_index"], x["rule_id"]) for x in b["findings"]] == [(1, "OC-04")]


# 실제 녹화본에서 패턴 판정이 놓치는 케이스. 동물보호법 제101조 개정은 과태료 단계가 한 칸씩 올라
# 개정 전 금액(300만원, 50만원)이 개정 후 다른 항에 그대로 남는다. "금액이 신조문에 없으면 적발"
# 규칙으로는 잡을 수 없어 모델 판정(3단)의 몫이다. 규칙을 고치면 이 목록에서 뺀다.
KNOWN_PATTERN_MISSES = {"oc05-a", "oc05-b"}


async def test_keyless_pattern_judge_flags_expected_rules(monkeypatch):
    from app.providers.llm.mock import MockLLMProvider

    cases = [json.loads(line) for line in CASES.read_text().splitlines()]
    for c in cases:
        r = await post(monkeypatch, MockLLMProvider(), {"run_id": c["id"], "memo": c["memo"], "evidence": c["evidence"]})
        b = r.json()
        assert b["provider"] == {"name": "pattern-fallback", "kind": "fallback"}
        found = b["findings"]
        if c["id"] in KNOWN_PATTERN_MISSES:
            assert found == [], c["id"]
            continue
        got = {f["rule_id"] for f in found}
        assert got == set(c["expected_rule_ids"]), c["id"]
        if c["expected_rule_ids"]:
            assert {f["sentence_index"] for f in found} == {c["overclaim_sentence_index"]}, c["id"]


def test_cases_file_uses_recorded_statutes_and_covers_every_rule():
    cases = [json.loads(line) for line in CASES.read_text().splitlines()]
    assert len(cases) == 20
    for rule in RULES:
        assert sum(1 for c in cases if c["expected_rule_ids"] == [rule]) >= 2, rule
    assert sum(1 for c in cases if c["expected_rule_ids"] == []) == 7
    # 과잉해석이 첫 문장이 아닌 여러 문장 초안
    assert sum(1 for c in cases if c.get("overclaim_sentence_index", 0) > 0) >= 3
    for c in cases:
        assert c["source"] == "lawapi-recorded-2026-11-19"
        if c["expected_rule_ids"]:
            assert 0 <= c["overclaim_sentence_index"] < len(c["memo"])
        else:
            assert "overclaim_sentence_index" not in c
        ids = {e["id"] for e in c["evidence"]}
        assert all(cit in ids for m in c["memo"] for cit in m["citations"])


async def test_model_judge_reads_selected_second_passage(monkeypatch):
    from app.agent.evidence import source_digest

    llm = Scripted({"findings": []})
    quote = "부칙 제82조의 경과조치"
    text = ["첫 구절", quote]
    evidence = {**EV[0], "passages": [
        {"text": t, "body_sha256": source_digest(t), "source_sha256": source_digest("\n".join(text))}
        for t in text
    ]}
    response = await post(monkeypatch, llm, {**REQ, "evidence": [evidence]})
    assert response.status_code == 200
    assert quote in llm.seen[0][1]["content"]


async def test_keyless_judge_reads_transition_in_selected_passage(monkeypatch):
    from app.agent.evidence import source_digest
    from app.providers.llm.mock import MockLLMProvider

    text = "부칙의 경과조치"
    ev = {**EV[0], "passages": [{"text": text, "body_sha256": source_digest(text), "source_sha256": source_digest(text)}]}
    memo = [{"sentence": "시행일 전에 체결한 계약에도 적용된다.", "citations": [ev["id"]]}]
    result = await post(monkeypatch, MockLLMProvider(), {**REQ, "memo": memo, "evidence": [ev]})
    assert result.status_code == 200
    assert "OC-01" not in [finding["rule_id"] for finding in result.json()["findings"]]
