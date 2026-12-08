"""One durable step per model decision, read-only tool, verification or repair."""

import json
import time
from functools import wraps
from typing_extensions import TypedDict

from langgraph.graph import END, START, StateGraph

from app.agent import loop
from app.agent.budget import BudgetExhausted
from app.agent.context import render_sources
from app.agent.evidence import TOOL_CONTEXT_LIMIT, canonical_id
from app.agent.hooks import observe_attempts
from app.agent.models import AnalysisInfo
from app.agent.privacy import unsafe_data
from app.agent.prompts import ANALYZE_SYSTEM, TRUNC_MARK
from app.agent.tools import TOOL_SCHEMAS, Tools
from app.agent.validation import evidence_index, validate_citations, verify_memo
from app.errors import AnalysisError
from app.lawapi import LawApiError
from app.providers.llm.base import LLMError, OutputInvalid
from app.rag.base import RetrieverError
from app.schemas import Evidence, MemoSentence

STATE_LIMIT = 1024 * 1024
_ALLOWED_ARGS = {t["function"]["name"]: set(t["function"]["parameters"]["properties"]) for t in TOOL_SCHEMAS}


class GraphState(TypedDict, total=False):
    acquired: list[dict]
    calls: list[dict]
    queue: list[dict]
    memo: list[dict]
    questions: list[str]
    problems: list[str]
    checks: list[dict]
    provider: dict
    next_node: str
    reason: str


def initial_state():
    return GraphState(acquired=[], calls=[], queue=[], memo=[], questions=[], problems=[], checks=[], reason="")


def size(value):
    try:
        return len(json.dumps(value, ensure_ascii=False, separators=(",", ":")).encode())
    except TypeError:
        from app.agent.deep_state import public_bytes
        return len(public_bytes(value))


def hold(reason, problems=None):
    return {"next_node": END, "reason": reason, "problems": problems or [reason]}


def sources(req, state):
    return evidence_index([*req.evidence, *(Evidence.model_validate(e) for e in state["acquired"])], law=req.law)


def analysis_nodes(req, llm, budget, deadline):
    tools = Tools(
        loop.get_law_api(), loop.get_retriever(), req.group_code, req.interest_text, req.law.mst, req.law.law_id
    )

    async def reserve_http():
        await budget.reserve("http")

    tools.api.before_request = reserve_http

    def context(state):
        records = "\n".join(f"{call['tool']} — {call['result_summary']}" for call in state["calls"])
        history = "\n도구 실행 기록:\n" + (records[:1000] + TRUNC_MARK if len(records) > 1000 else records) if records else ""
        block, visible = render_sources(list(sources(req, state).values()), req.law,
                                        TOOL_CONTEXT_LIMIT - len(history), query=req.interest_text)
        return block + history, visible

    def prompt(state):
        block, _ = context(state)
        return [{"role": "system", "content": ANALYZE_SYSTEM}, {"role": "user", "content": loop._user_prompt(req, block)}]

    def candidate(resp):
        try:
            value = loop._parse(resp.content)
        except OutputInvalid:
            return {"memo": [], "problems": ["메모 형식을 확인할 수 없습니다."], "next_node": "repair"}
        return {
            "memo": [line.model_dump() for line in value.memo],
            "questions": value.open_questions,
            "provider": resp.provider.model_dump(),
            "next_node": "verify",
            "problems": [],
        }

    async def decide(state):
        if unsafe_data(req.model_dump(mode="json")):
            return hold("UNSAFE_SOURCE_DATA")
        messages = prompt(state)
        await budget.reserve("models")
        with observe_attempts(budget, "decide"):
            resp = await llm.chat(messages, tools=TOOL_SCHEMAS, deadline=deadline)
        if resp.tool_calls:
            queue = []
            for call in resp.tool_calls:
                if call.name not in _ALLOWED_ARGS:
                    return hold("UNKNOWN_TOOL")
                args = {
                    k: v for k, v in call.arguments.items() if k in _ALLOWED_ARGS[call.name] and isinstance(v, str)
                }
                queue.append({"tool": call.name, "args": args})
            return {"queue": queue, "provider": resp.provider.model_dump(), "next_node": "tool"}
        return candidate(resp)

    async def tool(state):
        command, *rest = state["queue"]
        await budget.reserve("tools")
        try:
            found = await tools.run(command["tool"], command["args"])
            ids, summary = tools.outcome(found)
        except (LawApiError, ValueError, RetrieverError) as error:
            found, ids = [], []
            summary = f"오류: {type(error).__name__}"
        records = [
            *state["calls"],
            dict(
                **command, seq=len(state["calls"]) + 1, result_summary=summary, evidence_ids=ids
            ),
        ]
        acquired = [*state["acquired"], *(e.model_dump(mode="json") for e in found)]
        try:
            sources(req, {"acquired": acquired})
        except ValueError as error:
            return {"calls": records, **hold(str(error))}
        return {"acquired": acquired, "calls": records, "queue": rest, "next_node": "tool" if rest else "decide"}

    async def verify(state):
        memo = [MemoSentence.model_validate(m) for m in state["memo"]]
        if not memo:
            return hold("INSUFFICIENT_EVIDENCE", state["questions"])
        known = sources(req, state)
        _, visible = context(state)
        errors = validate_citations(memo, (known[k] for k in visible), law=req.law)
        if not loop.is_korean(" ".join([m.sentence for m in memo] + state["questions"])):
            errors.append(loop.KOREAN_FIX)
        if errors:
            return {"problems": errors, "checks": [], "next_node": "repair"}
        await budget.reserve("models")
        with observe_attempts(budget, "verify"):
            checks = await verify_memo(memo, known.values(), llm, deadline, law=req.law, propagate_timeout=True)
        if time.monotonic() >= deadline:
            raise AnalysisError("ANALYSIS_SLICE_EXHAUSTED")
        result = {"checks": [c.model_dump() for c in checks]}
        problems = [c.reason for c in checks if c.verdict != "supported"]
        if any(c.verdict == "uncertain" for c in checks):
            return {**result, **hold("UNCERTAIN", problems)}
        if problems:
            return {**result, "problems": problems, "next_node": "repair"}
        return {**result, "next_node": END, "reason": "SUPPORTED", "problems": []}

    async def repair(state):
        await budget.reserve("repairs")
        messages = prompt(state)
        messages.append(
            {
                "role": "user",
                "content": "검사 결과를 반영해 메모 전체를 한국어로 다시 작성하세요.\n"
                + json.dumps({"memo": state["memo"], "문제": state["problems"]}, ensure_ascii=False),
            }
        )
        await budget.reserve("models")
        with observe_attempts(budget, "repair"):
            resp = await llm.chat(messages, response_format=loop._FORMAT, deadline=deadline)
        return candidate(resp)

    fixed_bytes = size(req.model_dump(mode="json"))

    def bounded(node):
        @wraps(node)
        async def run(state):
            try:
                delta = await node(state)
            except BudgetExhausted as error:
                return hold(str(error), state.get("problems"))
            except ValueError as error:
                if str(error) not in ("EVIDENCE_CONFLICT", "CONTEXT_BUDGET_EXCEEDED"):
                    raise
                return hold(str(error))
            except LLMError as error:
                code = "ANALYSIS_SLICE_EXHAUSTED" if error.code == "LLM_TIMEOUT" else "ANALYSIS_UPSTREAM"
                raise AnalysisError(code) from None
            except OutputInvalid:
                return hold("INVALID_MODEL_OUTPUT")
            if unsafe_data(delta):
                return hold("UNSAFE_SOURCE_DATA")
            if fixed_bytes + size({**state, **delta}) > STATE_LIMIT:
                return hold("CONTEXT_BUDGET_EXCEEDED")
            return delta

        return run

    return {name: bounded(node) for name, node in (("decide", decide), ("tool", tool), ("verify", verify), ("repair", repair))}


def build_graph(req, llm, budget, deadline, saver):
    g = StateGraph(GraphState)
    g.add_edge(START, "decide")
    for name, node in analysis_nodes(req, llm, budget, deadline).items():
        g.add_node(name, node)
        g.add_conditional_edges(name, lambda state: state["next_node"])
    return g.compile(checkpointer=saver)


def response(req, state, provider, resumed, version, events, version_restarted=False):
    reason = state.get("reason") or "INSUFFICIENT_EVIDENCE"
    ok = reason == "SUPPORTED"
    try:
        original = evidence_index(req.evidence, law=req.law)
        known = sources(req, state)
    except ValueError:
        original = known = {}
        ok = False
    memo = (
        [
            MemoSentence(sentence=m["sentence"], citations=[known[canonical_id(c)].id for c in m["citations"]])
            for m in state["memo"]
        ]
        if ok
        else []
    )
    return loop.AnalyzeResponse(
        status="ok" if ok else "insufficient_evidence",
        memo=memo,
        provider=state.get("provider", provider),
        open_questions=state["questions"] if ok else state.get("problems") or [reason],
        tool_calls=state["calls"],
        new_evidence=[e for k, e in known.items() if original.get(k) != e],
        analysis=AnalysisInfo(
            runtime="deepagents" if version.startswith("deepagents-") else "langgraph",
            graph_version=version,
            version_restarted=version_restarted,
            resumed=resumed,
            termination_reason=reason,
            checks=state["checks"],
            usage=events,
        ),
    )
