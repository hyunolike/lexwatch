from __future__ import annotations

import re
from typing import Any

from app.agent.prompts import TRUNC_MARK
from app.lawapi import LawApi, LawApiError
from app.rag.base import RetrieverProvider
from app.schemas import Evidence
from app.agent.evidence import original_evidence

BODY_LIMIT = 4000
TOP_K = 5
EMPTY_EVIDENCE_ERROR = "먼저 get_article 또는 compare_old_new로 조문을 확보하세요"


def clip(text: str, limit: int = BODY_LIMIT) -> str:
    return text if len(text) <= limit else text[:limit] + TRUNC_MARK


def _fn(name: str, desc: str, props: dict[str, Any], required: list[str]) -> dict[str, Any]:
    return {
        "type": "function",
        "function": {
            "name": name,
            "description": desc,
            "parameters": {"type": "object", "properties": props, "required": required},
        },
    }


_STR = {"type": "string"}
TOOL_SCHEMAS: list[dict[str, Any]] = [
    _fn("get_article", "법령ID와 조문번호로 조문 원문을 가져온다.", {"law_id": _STR, "article_no": _STR}, ["law_id", "article_no"]),
    _fn("compare_old_new", "법령의 신구조문 대비표를 가져온다.", {"law_id": _STR}, ["law_id"]),
    _fn("search_subordinate", "행정규칙(하위규범)을 검색한다.", {"query": _STR}, ["query"]),
    _fn("search_precedent", "관련 판례를 검색한다.", {"query": _STR}, ["query"]),
    _fn("get_group_interest", "이 실무그룹의 관심 분야 설명을 가져온다.", {}, []),
]
TOOL_NAMES = {t["function"]["name"] for t in TOOL_SCHEMAS}


class Tools:
    def __init__(self, api: LawApi, retriever: RetrieverProvider, group_code: str, interest_text: str, mst: str | None = None, law_id: str = ""):
        self.api, self.retriever, self.mst, self.law_id = api, retriever, mst, law_id
        self.group_code, self.interest_text = group_code, interest_text
        self.failed_details: list[str] = []

    def outcome(self, found: list[Evidence]) -> tuple[list[str], str]:
        ids = [item.id for item in found]
        summary = f"{len(ids)}건 확보" if ids or self.failed_details else "결과 없음"
        if self.failed_details:
            summary += ", 상세 조회 실패: " + ", ".join(self.failed_details)
        return [*ids, *self.failed_details], summary

    def _mst_for(self, law_id: str) -> str | None:
        return self.mst if self.mst and law_id == self.law_id else None

    async def run(self, name: str, args: dict[str, Any]) -> list[Evidence]:
        """Any exception becomes a tool-error result in the loop."""
        self.failed_details.clear()
        if not isinstance(args, dict):
            raise ValueError("도구 인자는 객체여야 합니다")
        if name == "get_article":
            law_id, no = str(args.get("law_id", "")), str(args.get("article_no", "")).strip()
            no = no.replace("제", "").replace("조", "").strip()
            if not law_id or not no:
                raise ValueError("law_id와 article_no가 필요합니다")
            arts = await self.api.law_articles(law_id, self._mst_for(law_id))
            if no not in arts:
                raise LawApiError(f"조문 {no} 없음")
            a = arts[no]
            return [original_evidence(id=f"law:{law_id}:{no}", kind="law", title=a["title"] or f"제{no}조",
                                     body=a["body"], source_id=law_id, source_mst=self._mst_for(law_id),
                                     source_url=f"https://www.law.go.kr/법령/(일련번호){self._mst_for(law_id)}" if self._mst_for(law_id) else f"https://www.law.go.kr/법령/(법령ID){law_id}")]
        if name == "compare_old_new":
            law_id = str(args.get("law_id", ""))
            if not law_id:
                raise ValueError("law_id가 필요합니다")
            pairs = await self.api.old_new(law_id, self._mst_for(law_id))
            return [
                original_evidence(
                    id=f"oldnew:{law_id}:{k}",
                    kind="oldnew",
                    title=f"제{k}조 신구조문 대비",
                    body=f"[구조문]\n{p['old'] or '(없음)'}\n\n[신조문]\n{p['new'] or '(없음)'}",
                    source_id=law_id, source_mst=self._mst_for(law_id),
                    source_url=f"https://www.law.go.kr/법령/(일련번호){self._mst_for(law_id)}" if self._mst_for(law_id) else f"https://www.law.go.kr/법령/(법령ID){law_id}",
                )
                for k, p in pairs.items()
            ]
        if name == "search_subordinate":
            q = str(args.get("query", ""))
            rows = await self.api.search_admrul(q)
            return await self._top(q, rows, "subordinate")
        if name == "search_precedent":
            q = str(args.get("query", ""))
            rows = await self.api.search_prec(q)
            return await self._top(q, rows, "precedent")
        if name == "get_group_interest":
            return [
                Evidence(
                    id=f"group:{self.group_code}",
                    kind="group_interest",
                    title=f"실무그룹 {self.group_code} 관심 분야",
                    body=clip(self.interest_text),
                )
            ]
        raise ValueError(f"알 수 없는 도구: {name}")

    async def _top(self, query: str, rows: list[dict[str, str]], kind: str) -> list[Evidence]:
        if not rows:
            return []
        order = await self.retriever.rerank(query, [r["body"] for r in rows])
        out = []
        for i in order[:2]:
            r = rows[i]
            prefix = "prec" if kind == "precedent" else "sub"
            if not re.fullmatch(r"[0-9]{1,32}", r["id"]):
                self.failed_details.append(f"{prefix}:invalid-id")
                continue
            evidence_id = f"{prefix}:{r['id']}"
            try:
                detail = await (self.api.precedent(r["id"]) if kind == "precedent" else self.api.administrative_rule(r["id"]))
            except LawApiError:
                self.failed_details.append(evidence_id)
                continue
            out.append(original_evidence(id=evidence_id, kind=kind, query=query,
                                         title=detail["title"], body=detail["body"], source_id=r["id"],
                                         source_url=detail["source_url"], effective_date=detail.get("effective_date")))
        return out
