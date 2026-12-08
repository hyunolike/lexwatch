from __future__ import annotations

import asyncio
import json
import os
import re
import time
from typing import Any, Literal

from pydantic import BaseModel, ValidationError

from app.agent.context import TOOL_NOTICE_ROOM, render_sources
from app.agent.evidence import TOOL_CONTEXT_LIMIT, canonical_id, evidence_text
from app.agent.models import AnalysisInfo
from app.agent.prompts import ANALYZE_SYSTEM, TRUNC_MARK
from app.agent.tools import EMPTY_EVIDENCE_ERROR, TOOL_NAMES, TOOL_SCHEMAS, Tools
from app.agent.validation import citation_problem, evidence_index, validate_citations
from app.lawapi import LawApi, LawApiError
from app.providers.llm.base import LLMError, LLMProvider, OutputInvalid
from app.providers.llm.factory import get_llm
from app.providers.llm.mock import MockLLMProvider
from app.rag.factory import get_retriever
from app.schemas import Evidence, LawSummary, MemoSentence, ProviderInfo

MAX_TOOL_CALLS = 8
DEADLINE_S = 120.0
MAX_NUDGES = 2
HTTP_TIMEOUT_S = 15.0
_now = time.monotonic  # patchable clock
KEYLESS_PROVIDER = ProviderInfo(name="extract-fallback", kind="fallback")
KEYLESS_PREFIX = "[키 없음 · 원문 발췌] "
KEYLESS_QUESTION = "키 없음: 모델 분석을 수행하지 않았습니다."


class AnalyzeRequest(BaseModel):
    run_id: str
    group_code: str
    interest_text: str
    law: LawSummary
    evidence: list[Evidence]
    analysis_id: str | None = None
    input_fingerprint: str | None = None
    graph_version: str | None = None


class ToolCallRecord(BaseModel):
    seq: int
    tool: str
    args: dict[str, Any]
    result_summary: str
    evidence_ids: list[str]


class AnalyzeResponse(BaseModel):
    status: Literal["ok", "insufficient_evidence"]
    memo: list[MemoSentence]
    open_questions: list[str]
    tool_calls: list[ToolCallRecord]
    new_evidence: list[Evidence]
    provider: ProviderInfo
    analysis: AnalysisInfo | None = None


class _Final(BaseModel):
    memo: list[MemoSentence]
    open_questions: list[str] = []


_FORMAT: dict[str, Any] = {
    "type": "json_schema",
    "json_schema": {"name": "analyze", "schema": _Final.model_json_schema()},
}


def get_law_api() -> LawApi:
    return LawApi()


def _first_sentence(body: str) -> str:
    m = re.search(r"(.+?[.!?。])(\s|$)", body.strip(), re.S)
    return (m.group(1) if m else body.strip())[:120]


def _keyless(evidence: list[Evidence], law: LawSummary) -> AnalyzeResponse:
    sources = [item for item in evidence if citation_problem(item, law) is None]
    memo = [
        MemoSentence(sentence=KEYLESS_PREFIX + _first_sentence(evidence_text(e)), citations=[e.id]) for e in sources[:3]
    ]
    return AnalyzeResponse(
        status="ok" if memo else "insufficient_evidence", memo=memo, open_questions=[KEYLESS_QUESTION],
        tool_calls=[], new_evidence=[], provider=KEYLESS_PROVIDER,
    )


GROUP_NAMES = {"labor": "노동", "privacy": "개인정보", "finance": "금융"}


def group_name(code: str) -> str:
    """Korean name for the drafts; unknown codes pass through so nothing is hidden."""
    return GROUP_NAMES.get(code, code)


def _user_prompt(req: AnalyzeRequest, ev: str) -> str:
    return (
        f"법령: {req.law.name} (공포 {req.law.promulgation_date}, 법령ID {req.law.law_id})\n"
        f"요약: {req.law.summary}\n"
        f"실무그룹: {group_name(req.group_code)} 실무그룹 — 관심 분야: {req.interest_text}\n\n"
        f"현재 확보한 근거:\n{ev}"
    )


def is_korean(text: str) -> bool:
    """한글이 라틴 문자보다 많으면 한국어로 본다. 법령명, 조문 번호, 외국 법 이름이 섞여도 통과한다."""
    hangul = sum(1 for ch in text if "\uac00" <= ch <= "\ud7a3")
    latin = sum(1 for ch in text if ch.isascii() and ch.isalpha())
    return hangul > 0 and hangul >= latin


KOREAN_FIX = "메모 문장과 open_questions를 한국어로 다시 써서 같은 JSON 형식으로 답하세요. 인용 ID는 그대로 둡니다."


def _parse(content: str | None) -> _Final:
    text = (content or "").strip()
    m = re.search(r"\{.*\}", text, re.S)
    try:
        return _Final.model_validate(json.loads(m.group(0) if m else text))
    except (ValueError, ValidationError) as e:
        raise OutputInvalid(f"최종 답을 해석할 수 없음: {e}") from e


def _insufficient(
    provider: ProviderInfo, calls: list[ToolCallRecord], new: dict[str, Evidence], questions: list[str] | None = None
) -> AnalyzeResponse:
    return AnalyzeResponse(
        status="insufficient_evidence", memo=[], open_questions=questions or [],
        tool_calls=calls, new_evidence=list(new.values()), provider=provider,
    )


async def analyze(req: AnalyzeRequest, llm: LLMProvider | None = None) -> AnalyzeResponse:
    llm = llm or get_llm()
    if os.getenv("AGENT_RUNTIME", "legacy") in ("langgraph", "deepagents") and not isinstance(llm, MockLLMProvider):
        from app.agent.runtime import run_analysis
        return await run_analysis(req, llm)
    keyless = isinstance(llm, MockLLMProvider)
    provider = KEYLESS_PROVIDER if keyless else llm.info
    try:
        known = evidence_index(req.evidence, law=req.law)
    except ValueError as error:
        return _insufficient(provider, [], {}, [str(error)])
    if keyless:
        return _keyless(list(known.values()), req.law)
    deadline = _now() + DEADLINE_S
    tools = Tools(get_law_api(), get_retriever(), req.group_code, req.interest_text, req.law.mst, req.law.law_id)
    api = tools.api
    collected = dict(known)
    acquisitions: list[Evidence] = list(req.evidence)
    new: dict[str, Evidence] = {}
    calls: list[ToolCallRecord] = []
    source_block, visible = render_sources(list(known.values()), req.law, TOOL_CONTEXT_LIMIT - TOOL_NOTICE_ROOM * MAX_TOOL_CALLS,
                                           query=req.interest_text)
    context_left = TOOL_CONTEXT_LIMIT - len(source_block)
    messages: list[dict[str, Any]] = [
        {"role": "system", "content": ANALYZE_SYSTEM},
        {"role": "user", "content": _user_prompt(req, source_block)},
    ]
    nudges = 0
    corrected = False
    korean_fixed = False
    used = 0

    while True:
        if _now() >= deadline:
            return _insufficient(provider, calls, new)
        try:
            resp = await llm.chat(messages, tools=TOOL_SCHEMAS, response_format=_FORMAT, deadline=deadline)
        except LLMError as e:
            if e.code == "LLM_TIMEOUT":  # RateLimited is a different code and propagates
                return _insufficient(provider, calls, new)
            raise
        provider = resp.provider

        if resp.tool_calls:
            messages.append(
                {
                    "role": "assistant",
                    "content": resp.content or "",
                    "tool_calls": [
                        {
                            "id": tc.id, "type": "function",
                            "function": {"name": tc.name, "arguments": tc.raw_arguments or json.dumps(tc.arguments, ensure_ascii=False)},
                        }
                        for tc in resp.tool_calls
                    ],
                }
            )
            for tc in resp.tool_calls:
                remaining = deadline - _now()
                if used >= MAX_TOOL_CALLS or remaining <= 0:
                    return _insufficient(provider, calls, new)
                used += 1
                ids: list[str] = []
                room = context_left - TOOL_NOTICE_ROOM * (MAX_TOOL_CALLS - used)
                conflict: str | None = None
                try:
                    if tc.name not in TOOL_NAMES:
                        raise ValueError(f"알 수 없는 도구: {tc.name}")
                    api.timeout = max(0.001, min(HTTP_TIMEOUT_S, remaining))
                    found = await asyncio.wait_for(tools.run(tc.name, tc.arguments), timeout=remaining)
                    ids, summary = tools.outcome(found)
                    try:
                        collected = evidence_index([*acquisitions, *found], law=req.law)
                    except ValueError as error:
                        conflict = str(error)
                        raise
                    acquisitions.extend(found)
                    for item in found:
                        key = canonical_id(item.id)
                        if collected[key] != known.get(key):
                            new[key] = collected[key]
                    receipt = summary + "\n" if found and tools.failed_details else ""
                    result, shown = render_sources(found, req.law, max(0, room - len(receipt)), query=req.interest_text)
                    result = receipt + result
                    visible.update(shown)
                    if not found:
                        result = summary
                except TimeoutError:
                    return _insufficient(provider, calls, new)
                except (LawApiError, ValueError) as e:  # messages are URL/OC-free by construction
                    summary = f"오류: {e}"
                    result = summary
                except Exception as e:  # noqa: BLE001 - tool failures never abort the loop
                    summary = f"오류: {type(e).__name__}"
                    result = summary
                calls.append(ToolCallRecord(seq=used, tool=tc.name, args=tc.arguments if isinstance(tc.arguments, dict) else {}, result_summary=summary, evidence_ids=ids))
                if conflict:
                    return _insufficient(provider, calls, new, [conflict])
                if len(result) > room:
                    result = result[:room - len(TRUNC_MARK)] + TRUNC_MARK
                context_left -= len(result)
                messages.append({"role": "tool", "tool_call_id": tc.id, "content": result})
            continue

        # no tool calls -> the model believes it is done
        messages.append({"role": "assistant", "content": resp.content or ""})
        if not collected:
            nudges += 1
            if nudges > MAX_NUDGES:
                return _insufficient(provider, calls, new)
            messages.append({"role": "user", "content": f"오류: {EMPTY_EVIDENCE_ERROR}"})
            continue
        try:
            final = _parse(resp.content)
        except OutputInvalid:
            nudges += 1
            if nudges > MAX_NUDGES:
                raise
            messages.append(
                {"role": "user", "content": "최종 답을 지정된 JSON 형식으로 출력하거나, 근거가 부족하면 도구로 더 확보하세요."}
            )
            continue
        shown_sources = [e for key, e in collected.items() if key in visible or citation_problem(e, req.law)]
        problems = validate_citations(final.memo, shown_sources, law=req.law)
        if problems:
            if corrected:
                return _insufficient(provider, calls, new, problems)
            corrected = True
            eligible = sorted(item.id for item in shown_sources if citation_problem(item, req.law) is None)
            messages.append(
                {
                    "role": "user",
                    "content": "인용 오류를 고치고, 본문으로 뒷받침할 수 없는 문장은 제외하여 메모 전체를 다시 작성하세요. "
                    "근거가 부족하면 memo를 비우고 open_questions에 사유를 쓰세요. "
                    + json.dumps({"오류": problems, "인용 가능 근거": eligible}, ensure_ascii=False),
                }
            )
            continue
        # 변호사가 읽는 초안이다. Cloudflare gpt-oss가 한국어 프롬프트에도 영어로 쓴 적이 있다(2026-11-20).
        text = " ".join([s.sentence for s in final.memo] + list(final.open_questions))
        if final.memo and not is_korean(text):
            if korean_fixed:
                raise OutputInvalid("초안이 한국어가 아니다")
            korean_fixed = True
            messages.append({"role": "user", "content": KOREAN_FIX})
            continue
        return AnalyzeResponse(
            status="ok" if final.memo else "insufficient_evidence",
            memo=[
                line.model_copy(update={"citations": [collected[canonical_id(c)].id for c in line.citations]})
                for line in final.memo
            ],
            open_questions=final.open_questions,
            tool_calls=calls, new_evidence=list(new.values()), provider=provider,
        )
