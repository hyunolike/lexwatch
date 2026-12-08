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


@pytest.mark.parametrize("legal_text", ["", "이 고시는 1월부터 시행한다."])
async def test_supplement_acquisition_excludes_metadata(legal_text):
    from app.agent.evidence import source_digest
    from app.lawapi import LawApiError

    def handler(request):
        if request.url.path.endswith("lawSearch.do"):
            return httpx.Response(200, json={"AdmRulSearch": {"admrul": {"행정규칙일련번호": "8", "행정규칙명": "고시"}}})
        unit = {"부칙공포번호": "메타123", "부칙공포일자": "20260101", "부칙내용": legal_text}
        return httpx.Response(200, json={"AdmRulService": {"부칙": {"부칙단위": [unit]}}})
    api = LawApi(httpx.AsyncClient(transport=httpx.MockTransport(handler)), oc="test")
    tools = Tools(api, LexicalRetrieverProvider(), "", "")
    if legal_text:
        assert (await api.administrative_rule("8"))["body"] == legal_text
        item, = await tools.run("search_subordinate", {"query": "고시"})
        assert item.body == legal_text and item.source_sha256 == source_digest(legal_text)
    else:
        with pytest.raises(LawApiError):
            await api.administrative_rule("8")
        assert await tools.run("search_subordinate", {"query": "고시"}) == []


async def test_long_search_detail_selects_a_matching_passage_with_original_hash():
    from app.agent.evidence import source_digest

    body = "앞부분 자료입니다. " * 600 + "\n\n근로시간의 예외는 서면 합의를 확인한다.\n\n" + "다음 단락. " * 800
    def handler(request):
        if request.url.path.endswith("lawSearch.do"):
            return httpx.Response(200, json={"PrecSearch": {"prec": {"판례일련번호": "7", "사건명": "근로시간"}}})
        return httpx.Response(200, json={"PrecService": {"판례내용": body}})
    api = LawApi(httpx.AsyncClient(transport=httpx.MockTransport(handler)), oc="test")
    tool = Tools(api, LexicalRetrieverProvider(), "", "")
    item, = await tool.run("search_precedent", {"query": "근로시간의 예외"})
    assert "근로시간의 예외는 서면 합의를 확인한다." in item.body
    assert item.truncated and len(item.body) <= 4000 and item.body in body
    assert item.source_sha256 == source_digest(body.strip()) and item.body_sha256 == source_digest(item.body)


async def test_unlabelled_supplement_container_values_are_not_text_leaves():
    from app.lawapi import LawApiError

    data = {"AdmRulService": {"부칙": {"content": "20260101"}}}
    api = LawApi(httpx.AsyncClient(transport=httpx.MockTransport(lambda _: httpx.Response(200, json=data))), oc="test")
    with pytest.raises(LawApiError, match="본문 없음"):
        await api.administrative_rule("8")


def test_model_context_keeps_the_entire_exact_limit_body_when_it_fits():
    from app.agent.context import render_sources
    from app.schemas import Evidence

    body = "가" * 3998 + "예외"
    item = Evidence(id="prec:7", title="판례", kind="precedent", body=body, content_level="source_text")
    block, shown = render_sources([item], None, 8000)
    assert body in block and shown == {item.id}
