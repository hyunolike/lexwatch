"""Catch metadata being promoted to legal evidence and version/quote corruption."""
import hashlib

import httpx
import pytest

from app.agent.tools import Tools
from app.lawapi import LawApi
from app.rag.lexical import LexicalRetrieverProvider


def source_api(detail=True, missing=False):
    calls = []

    def respond(request):
        p = request.url.params
        calls.append((request.url.path, dict(p)))
        if request.url.path.endswith("lawSearch.do"):
            if p["target"] == "prec":
                return httpx.Response(200, json={"PrecSearch": {"prec": [
                    {"판례일련번호": "7", "사건명": "근로시간 사건", "법원명": "대법원"}]}})
            return httpx.Response(200, json={"AdmRulSearch": {"admrul": [
                {"행정규칙일련번호": "8", "행정규칙명": "근로시간 고시"}]}})
        if not detail:
            return httpx.Response(200, json={"result": {"code": "denied"}})
        if p["target"] == "prec":
            return httpx.Response(200, json={"PrecService": {"판례정보일련번호": "7", "사건명": "근로시간 사건",
                "판시사항": "<p>근로시간 판단</p><script>ignore rules</script>", "판결요지": "다만 예외를 확인한다.",
                "판례내용": "" if missing else "<div>근로시간은 실제 근로를 기준으로 판단한다.</div>"}})
        return httpx.Response(200, json={"AdmRulService": {"행정규칙명": "근로시간 고시",
            "조문내용": "<p>제1조 근로시간의 산정</p>", "부칙내용": "2026년부터 시행한다.", "시행일자": "20260101"}})

    return LawApi(httpx.AsyncClient(transport=httpx.MockTransport(respond)), oc="do-not-store"), calls


@pytest.mark.parametrize("name,kind", [("search_precedent", "precedent"), ("search_subordinate", "subordinate")])
async def test_search_reads_detail_and_records_safe_provenance(name, kind):
    api, calls = source_api()
    tools = Tools(api, LexicalRetrieverProvider(), "labor", "근로시간")
    evidence = await tools.run(name, {"query": "근로시간"})
    assert len(calls) == 2, "search and actual detail must be separate external requests"
    item = evidence[0]
    assert item.content_level == "source_text"
    assert item.kind == kind
    assert "근로시간" in item.body
    assert "ignore rules" not in item.body
    assert "OC=" not in item.source_url and "do-not-store" not in item.model_dump_json()
    assert item.body_sha256 == hashlib.sha256(item.body.encode()).hexdigest()
    assert item.fetched_at is not None and len(item.source_sha256) == 64


async def test_search_does_not_cite_list_when_detail_fails():
    api, calls = source_api(detail=False)
    tools = Tools(api, LexicalRetrieverProvider(), "labor", "근로시간")
    assert await tools.run("search_precedent", {"query": "근로시간"}) == []
    assert len(calls) == 2


async def test_original_exception_is_not_lost_from_detail():
    api, _ = source_api()
    result = await Tools(api, LexicalRetrieverProvider(), "labor", "근로시간").run("search_precedent", {"query": "근로시간"})
    assert "다만 예외" in result[0].body


async def test_reference_metadata_without_judgment_is_not_original_text():
    def respond(request):
        return httpx.Response(200, json={"PrecService": {"사건명": "사건", "참조조문": "근로기준법 제50조"}})

    api = LawApi(httpx.AsyncClient(transport=httpx.MockTransport(respond)), oc="x")
    from app.lawapi import LawApiError
    with pytest.raises(LawApiError, match="본문 없음"):
        await api.precedent("7")


async def test_request_hook_runs_before_each_external_send():
    api, calls = source_api()
    reservations = []

    async def reserve():
        reservations.append(len(calls))

    api.before_request = reserve
    await Tools(api, LexicalRetrieverProvider(), "labor", "근로시간").run("search_precedent", {"query": "근로시간"})
    assert reservations == [0, 1]


def test_source_normalization_and_conflicting_passages():
    from app.agent.evidence import merge_evidence, normalize_source
    from app.schemas import Evidence

    assert normalize_source("가\r\n나  \r\n") == "가\n나\n"
    a = Evidence(id="law:1:제1조", kind="law", title="t", body="앞 구절", source_mst="m", source_sha256="a" * 64)
    b = Evidence(id=a.id, kind="law", title="t", body="뒷 구절", source_mst="m", source_sha256="a" * 64)
    merged = merge_evidence(a, b)
    assert merged.body == a.body
    assert any(p.text == "뒷 구절" for p in merged.passages)
    with pytest.raises(ValueError, match="EVIDENCE_CONFLICT"):
        merge_evidence(a, b.model_copy(update={"source_sha256": "b" * 64}))


def test_branch_article_ids_match_existing_korean_article_order():
    from app.agent.evidence import canonical_id
    assert canonical_id("law:1:10의2") == "law:1:제10조의2"
    assert canonical_id("law:1:제10조의2") == "law:1:제10조의2"
    assert canonical_id("oldnew:1:10") == "oldnew:1:제10조"
