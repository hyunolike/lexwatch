import time

import pytest

from app.agent.evidence import original_evidence
from app.agent.loop import analyze
from app.providers.llm.mock import MockLLMProvider
from test_agent import Scripted, final, req, tc


async def test_graph_requires_identity_before_model_or_db(monkeypatch):
    monkeypatch.setenv("AGENT_RUNTIME", "langgraph")
    from app.errors import AnalysisError

    with pytest.raises(AnalysisError, match="ANALYSIS_ID_REQUIRED"):
        await analyze(req(), Scripted())


async def test_graph_keyless_does_not_require_storage(monkeypatch):
    monkeypatch.setenv("AGENT_RUNTIME", "langgraph")
    monkeypatch.delenv("AGENT_CHECKPOINT_DSN", raising=False)
    result = await analyze(req(), MockLLMProvider())
    assert result.provider.name == "extract-fallback"


class Budget:
    def __init__(self):
        self.counts = {}
        self.resumed = False

    async def reserve(self, k):
        from app.agent.budget import BudgetExhausted, LIMITS

        n = self.counts.get(k, 0)
        if n >= LIMITS[k]:
            raise BudgetExhausted(k.upper() + "_BUDGET_EXHAUSTED")
        self.counts[k] = n + 1
        return n


async def invoke(request, llm, budget=None):
    from app.agent.graph import build_graph, initial_state, response
    from langgraph.checkpoint.memory import InMemorySaver

    b = budget or Budget()
    graph = build_graph(request, llm, b, time.monotonic() + 10, InMemorySaver())
    state = await graph.ainvoke(initial_state(), {"configurable": {"thread_id": "u"}}, durability="sync")
    return response(request, state, llm.info, False, "v1", []), b


def article(body="한 주의 근로시간은 사십 시간이다."):
    return original_evidence(
        id="law:001872:50",
        kind="law",
        title="근로시간",
        body=body,
        source_id="001872",
        source_mst="100001",
        source_url="https://www.law.go.kr/",
    )


def checks(verdict, quote=None):
    return {
        "checks": [
            {
                "sentence_index": 0,
                "verdict": verdict,
                "reason": "근거 대조",
                "evidence_id": "law:001872:50" if quote else None,
                "quote": quote,
            }
        ]
    }


async def test_uncertain_holds_and_unsupported_repairs_once():
    e = article()
    for verdict, tail, status, count in [
        ("uncertain", [], "insufficient_evidence", 2),
        ("unsupported", [final([e.id]), checks("supported", e.body)], "ok", 4),
        ("unsupported", [final([e.id]), checks("unsupported")], "insufficient_evidence", 4),
    ]:
        result, b = await invoke(req([e]), Scripted(final([e.id]), checks(verdict), *tail))
        assert result.status == status and bool(result.memo) == (status == "ok")
        assert b.counts["models"] == count
        assert b.counts.get("repairs", 0) == int(verdict == "unsupported")
        assert result.analysis.checks[0].verdict == ("supported" if status == "ok" else verdict)


async def test_conflicting_raw_version_after_legacy_alias_is_terminal(monkeypatch):
    from app.agent.tools import Tools

    e = article()
    legacy = e.model_copy(
        update={
            "id": "law:001872:50",
            "body": "",
            "content_level": "discovery",
            "source_mst": None,
            "source_sha256": None,
        }
    )
    incoming = iter([[e], [e.model_copy(update={"source_sha256": "bad"})]])

    async def fetched(*_):
        return next(incoming)

    monkeypatch.setattr(Tools, "run", fetched)
    call = tc("get_article", law_id="001872", article_no="50")
    result, _ = await invoke(req([legacy]), Scripted(call, call))
    assert result.analysis.termination_reason == "EVIDENCE_CONFLICT"
    assert result.new_evidence[0].id == legacy.id and result.new_evidence[0].source_mst == e.source_mst


async def test_additional_passage_returned_under_original_id(monkeypatch):
    from app.agent.tools import Tools

    e = article().model_copy(update={"id": "law:001872:50"})
    incoming = e.model_copy(update={"id": "law:001872:제50조", "body": "추가 구절"})

    async def fetched(*_):
        return [incoming]

    monkeypatch.setattr(Tools, "run", fetched)
    result, _ = await invoke(
        req([e]),
        Scripted(
            tc("get_article", law_id="001872", article_no="50"), final([e.id]), checks("supported", "추가 구절")
        ),
    )
    assert result.status == "ok" and result.memo[0].citations == [e.id]
    assert result.new_evidence[0].passages[0].text == "추가 구절" and result.new_evidence[0].id == e.id


async def test_verifier_timeout_is_resumable_without_publishing_uncertain_hold():
    from app.errors import AnalysisError
    from app.providers.llm.base import LLMError

    e = article()
    with pytest.raises(AnalysisError, match="ANALYSIS_SLICE_EXHAUSTED"):
        await invoke(req([e]), Scripted(final([e.id]), LLMError("early provider timeout", code="LLM_TIMEOUT")))


async def test_credentialed_source_url_cannot_be_written_into_graph_or_result(monkeypatch):
    from app.agent.tools import Tools

    secret = article().model_copy(update={"source_url": "https://law.example/details?oC=secret-in-query&ID=7"})

    async def fetched(*_):
        return [secret]

    monkeypatch.setattr(Tools, "run", fetched)
    result, _ = await invoke(
        req(),
        Scripted(tc("get_article", law_id="001872", article_no="50"), {"memo": [], "open_questions": ["보류"]}),
    )
    assert result.analysis.termination_reason == "UNSAFE_SOURCE_DATA"
    assert "secret-in-query" not in result.model_dump_json()


async def test_http_graph_conflict_and_missing_store_return_safe_status(monkeypatch):
    import httpx
    from app.agent import loop, runtime
    from app.agent.fingerprint import input_fingerprint
    from app.main import app

    monkeypatch.setenv("AGENT_RUNTIME", "langgraph")
    monkeypatch.setattr(loop, "get_llm", lambda: Scripted())
    monkeypatch.setattr(runtime, "store", None)
    r = req()
    payload = r.model_dump(mode="json") | {
        "analysis_id": "step-1",
        "graph_version": "v1",
        "input_fingerprint": "invalid",
    }
    async with httpx.AsyncClient(transport=httpx.ASGITransport(app), base_url="http://test") as http:
        conflict = await http.post("/analyze", json=payload)
        assert conflict.status_code == 409 and conflict.json() == {"code": "ANALYSIS_INPUT_MISMATCH"}
        missing = await http.post("/analyze", json=payload | {"input_fingerprint": input_fingerprint(r)})
        assert missing.status_code == 503 and missing.json() == {"code": "ANALYSIS_STORAGE"}


async def test_oversized_tool_output_holds_without_using_partial_evidence(monkeypatch):
    from app.agent.tools import Tools

    huge = article().model_copy(update={"body": "가" * 350000})

    async def fetched(*_):
        return [huge]

    monkeypatch.setattr(Tools, "run", fetched)
    result, _ = await invoke(req(), Scripted(tc("get_article", law_id="001872", article_no="50")))
    assert result.analysis.termination_reason == "CONTEXT_BUDGET_EXCEEDED" and not result.memo
    assert result.new_evidence == []


@pytest.mark.parametrize(
    ("env_name", "secret", "text"),
    [
        ("NVIDIA_API_KEY", "synthetic-quotemark-key", "확인할 값 synthetic-quotemark-key"),
        ("LAW_OC", "SYNTH_OC", "확인할 값 SYNTH_OC"),
        ("AI_TOKEN", "synthetic-token", '인증정보 {"authorization":"sample-value"}'),
    ],
)
async def test_graph_node_prevents_private_model_text_entering_state(monkeypatch, env_name, secret, text):
    monkeypatch.setenv(env_name, secret)
    result, _ = await invoke(req(), Scripted({"memo": [], "open_questions": [text]}))
    assert result.analysis.termination_reason == "UNSAFE_SOURCE_DATA"
    assert text not in result.model_dump_json()


@pytest.mark.parametrize("unexpected", [{"NVIDIA_API_KEY": "unconfigured-test-value"}, b"opaque state"])
def test_storage_gate_rejects_structured_provider_credentials_and_non_json(unexpected):
    from app.agent.privacy import require_public
    from app.errors import AnalysisError

    with pytest.raises(AnalysisError, match="UNSAFE_SOURCE_DATA"):
        require_public(unexpected)


@pytest.mark.parametrize("runtime", ["graph", "legacy"])
@pytest.mark.parametrize("denied, hits", [([], []), (["8"], ["7", "8"]), (["7", "8"], ["7", "8"])])
async def test_detail_outcomes_survive_analysis_trace(monkeypatch, runtime, denied, hits):
    import httpx
    from app.agent import loop
    from app.lawapi import LawApi

    def handler(request):
        if request.url.path.endswith("lawSearch.do"):
            return httpx.Response(200, json={"PrecSearch": {"prec": [{"판례일련번호": i, "사건명": "근로시간"} for i in hits]}})
        if request.url.params["ID"] in denied:
            return httpx.Response(403, text="synthetic-private-upstream")
        return httpx.Response(200, json={"PrecService": {"판례내용": "예외를 확인한다."}})
    monkeypatch.setattr(loop, "get_law_api", lambda: LawApi(httpx.AsyncClient(transport=httpx.MockTransport(handler)), oc="test"))
    llm = Scripted(tc("search_precedent", query="근로시간"), {"memo": [], "open_questions": ["보류"]})
    response = (await invoke(req([article()]), llm))[0] if runtime == "graph" else await analyze(req([article()]), llm)
    call, = response.tool_calls
    assert set(call.evidence_ids) == {f"prec:{i}" for i in hits}
    assert {e.id for e in response.new_evidence} == {f"prec:{i}" for i in set(hits) - set(denied)}
    for i in denied:
        assert f"prec:{i}" in call.result_summary and "상세 조회 실패" in call.result_summary
    assert "synthetic-private-upstream" not in response.model_dump_json()


@pytest.mark.parametrize("runtime", ["legacy", "graph", "chat"])
async def test_model_receives_bounded_recorded_comparison_and_cannot_cite_an_unseen_id(monkeypatch, runtime):
    import httpx
    import json
    from app.agent import loop
    import app.review_chat as chat
    from app.lawapi import LawApi
    from tests.test_agent import FIX, LAW
    from tests.test_review_chat import Recording

    recording = FIX / "recorded/current/oldnew_000412.json"
    def api():
        return LawApi(httpx.AsyncClient(transport=httpx.MockTransport(
            lambda _: httpx.Response(200, text=recording.read_text()))), oc="test")
    monkeypatch.setattr(loop, "get_law_api", api)
    monkeypatch.setattr(chat, "get_law_api", api)
    articles = await api().old_new("000412", "pinned")
    assert len(articles) == 47
    last = list(articles)[-1]
    cite = f"oldnew:000412:제{last}조"
    law = {**LAW, "law_id": "000412", "mst": "pinned"}
    call = tc("compare_old_new", law_id="000412")
    if runtime == "chat":
        answer = {"answer":"이 조항의 개정 내용이에요.", "citations":[cite]}
        llm = Recording(call, answer, answer)
        result = await chat.review_chat(chat.ReviewChatRequest(run_id="r", question="이 개정안의 조문은?", evidence=[], law=law), llm)
        tool_block = next(m["content"] for m in llm.sent if m["role"] == "tool")
        assert len(tool_block) <= 8000 and "생략" in tool_block
        assert result.refused
    else:
        final_answer = final([cite])
        llm = Scripted(call, final_answer, final_answer, {"checks":[]})
        request = req().model_copy(update={"law":loop.LawSummary.model_validate(law)})
        if runtime == "legacy":
            result = await analyze(request, llm)
            tool_block = next(m["content"] for m in llm.last_messages if m["role"] == "tool")
        else:
            class Capture(Scripted):
                async def chat(self, messages, **kwargs):
                    if self.calls == 1:
                        self.decision = messages[-1]["content"]
                    return await super().chat(messages, **kwargs)
            llm = Capture(*llm.items)
            result = (await invoke(request,llm))[0]
            tool_block = llm.decision.split("현재 확보한 근거:\n")[-1]
        assert len(tool_block) <= 8000 and "생략" in tool_block
        assert result.status == "insufficient_evidence" and len(result.new_evidence) == 47
