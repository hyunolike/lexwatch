"""국가법령정보센터 DRF client. All response-shape knowledge lives here.

Shapes follow docs/notes/2026-11-16-spike.md (2026-11-19 실응답 녹화로 확인, fixtures/lawapi/recorded).
OC comes from env LAW_OC and is never logged or echoed.
"""

from __future__ import annotations

import os
from collections.abc import Awaitable, Callable
from datetime import datetime
from html.parser import HTMLParser
import re
from typing import Any

import httpx

BASE = "https://www.law.go.kr/DRF/"
_ART_NO = re.compile(r"제\s*(\d+)\s*조(?:\s*의\s*(\d+))?")


class LawApiError(RuntimeError):
    pass


def article_key(text: str) -> str | None:
    """'제50조(…)' -> '50', '제50조의2' -> '50의2'."""
    m = _ART_NO.search(text)
    if not m:
        return None
    return m.group(1) + (f"의{m.group(2)}" if m.group(2) else "")


def _as_list(v: Any) -> list[Any]:
    if v is None:
        return []
    return v if isinstance(v, list) else [v]


def _text(v: Any) -> str:
    if isinstance(v, list):
        return " ".join(filter(None, (_text(x) for x in v)))
    if isinstance(v, dict):
        return _text(v.get("content"))
    return v.strip() if isinstance(v, str) else ""


def _flatten(unit: dict[str, Any]) -> str:
    """조문내용 followed by 항 -> 호 -> 목 text, in order."""
    lines: list[str] = []

    def walk(node: dict[str, Any], content_key: str, child: tuple[str, str] | None) -> None:
        t = _text(node.get(content_key))
        if t:
            lines.append(t)
        if child:
            sub_key, sub_content = child
            nxt = {"항": ("호", "호내용"), "호": ("목", "목내용"), "목": None}[sub_key]
            for c in _as_list(node.get(sub_key)):
                if isinstance(c, dict):
                    walk(c, sub_content, nxt)

    t = _text(unit.get("조문내용"))
    if t:
        lines.append(t)
    for h in _as_list(unit.get("항")):
        if isinstance(h, dict):
            walk(h, "항내용", ("호", "호내용"))
    return "\n".join(lines)


_ART_HEAD = re.compile(r"^\s*제\s*\d+\s*조(?:\s*의\s*\d+)?")
_CHANGE_MARK = re.compile(r"</?P>")


def _group_old_new(section: Any) -> dict[str, str]:
    """신구조문 목록 -> {조문키: 본문}.

    실응답은 항목이 {"content", "no"} 객체이고, 한 조문이 항마다 여러 항목으로 나뉘어 온다.
    "제N조"로 시작하는 항목이 새 조문을 열고, 나머지 항목은 앞 조문에 붙는다.
    바뀐 부분을 감싼 <P>…</P> 표시는 걷어낸다. 문자열 항목(합성 fixture)도 받는다.
    """
    out: dict[str, list[str]] = {}
    current: str | None = None
    for e in _as_list((section or {}).get("조문") if isinstance(section, dict) else None):
        raw = e if isinstance(e, str) else (e.get("content") or e.get("조문내용") or "") if isinstance(e, dict) else ""
        text = _CHANGE_MARK.sub("", str(raw)).strip()
        if not text:
            continue
        head = _ART_HEAD.match(text)
        if head:
            current = article_key(head.group(0))
            out.setdefault(current, [])
        if current is not None:
            out[current].append(text)
    return {k: "\n".join(v) for k, v in out.items()}


def _check(data: Any) -> dict[str, Any]:
    if not isinstance(data, dict):
        raise LawApiError("법령 API 응답 형식 오류")
    if "result" in data:  # errors arrive as HTTP 200 with a top-level "result"
        raise LawApiError("법령 API 오류 응답")
    return data


class LawApi:
    def __init__(self, client: httpx.AsyncClient | None = None, oc: str | None = None, timeout: float = 15.0):
        self._client = client
        self._oc = oc if oc is not None else os.environ.get("LAW_OC", "")
        self.timeout = timeout  # callers may lower this per call to honour a global deadline
        self.before_request: Callable[[], Awaitable[None]] | None = None

    async def _get(self, endpoint: str, params: dict[str, str]) -> dict[str, Any]:
        if not self._oc:
            raise LawApiError("LAW_OC 미설정")
        if self.before_request is not None:
            await self.before_request()
        q = {"OC": self._oc, "type": "JSON", **params}
        own = self._client is None
        client = self._client or httpx.AsyncClient(timeout=self.timeout)
        try:
            r = await client.get(BASE + endpoint, params=q, timeout=self.timeout)
        except httpx.HTTPError as e:
            raise LawApiError(f"법령 API 호출 실패: {type(e).__name__}") from None  # no URL (contains OC)
        finally:
            if own:
                await client.aclose()
        if r.status_code != 200:
            raise LawApiError(f"법령 API HTTP {r.status_code}")
        try:
            return _check(r.json())
        except ValueError:
            raise LawApiError("법령 API 응답이 JSON이 아님(XML/HTML 오류 가능)") from None

    @staticmethod
    def _key(law_id: str, mst: str | None) -> dict[str, str]:
        return {"MST": mst} if mst else {"ID": law_id}

    async def law_articles(self, law_id: str, mst: str | None = None) -> dict[str, dict[str, str]]:
        data = await self._get("lawService.do", {"target": "law", **self._key(law_id, mst)})
        units = _as_list((data.get("법령") or {}).get("조문", {}).get("조문단위"))
        out: dict[str, dict[str, str]] = {}
        for u in units:
            if u.get("조문여부") not in (None, "조문"):
                continue
            no = str(u.get("조문번호", "")).strip()
            if not no:
                continue
            key = no + (f"의{u['조문가지번호']}" if u.get("조문가지번호") else "")
            out[key] = {"title": u.get("조문제목", ""), "body": _flatten(u)}
        if not out:
            raise LawApiError("조문을 찾을 수 없음")
        return out

    async def old_new(self, law_id: str, mst: str | None = None) -> dict[str, dict[str, str]]:
        data = await self._get("lawService.do", {"target": "oldAndNew", **self._key(law_id, mst)})
        svc = data.get("OldAndNewService") or {}
        old = _group_old_new(svc.get("구조문목록"))
        new = _group_old_new(svc.get("신조문목록"))
        keys = list(dict.fromkeys([*new, *old]))
        if not keys:
            raise LawApiError("신구조문 없음")
        return {k: {"old": old.get(k, ""), "new": new.get(k, "")} for k in keys}

    async def search_admrul(self, query: str) -> list[dict[str, str]]:
        data = await self._get("lawSearch.do", {"target": "admrul", "query": query, "display": "20"})
        rows = _as_list((data.get("AdmRulSearch") or {}).get("admrul"))
        return [
            {
                "id": str(r.get("행정규칙일련번호", "")),
                "title": r.get("행정규칙명", ""),
                "body": f"{r.get('행정규칙명', '')} ({r.get('행정규칙종류', '')}, 소관 {r.get('소관부처명', '')}, "
                f"시행 {r.get('시행일자', '')})",
            }
            for r in rows
            if r.get("행정규칙일련번호")
        ]

    async def search_prec(self, query: str) -> list[dict[str, str]]:
        data = await self._get("lawSearch.do", {"target": "prec", "query": query, "display": "20"})
        rows = _as_list((data.get("PrecSearch") or {}).get("prec"))
        return [
            {
                "id": str(r.get("판례일련번호", "")),
                "title": r.get("사건명", ""),
                "body": f"{r.get('사건명', '')} ({r.get('법원명', '')}, {r.get('선고일자', '')}, "
                f"{r.get('사건번호', '')})",
            }
            for r in rows
            if r.get("판례일련번호")
        ]

    async def precedent(self, id: str) -> dict[str, str]:
        data = await self._get("lawService.do", {"target": "prec", "ID": id})
        detail = data.get("PrecService") or {}
        body = _detail_text(detail, {"판시사항", "판결요지", "판례내용"})
        if not body.strip():
            raise LawApiError("판례 본문 없음")
        return {"id": id, "title": str(detail.get("사건명", "판례")), "body": body,
                "source_url": f"https://www.law.go.kr/판례/(일련번호){id}"}

    async def administrative_rule(self, id: str) -> dict[str, str]:
        data = await self._get("lawService.do", {"target": "admrul", "ID": id})
        detail = data.get("AdmRulService") or data.get("행정규칙") or {}
        body = _detail_text(detail, {"조문내용", "항내용", "호내용", "목내용", "부칙내용"})
        if not body.strip():
            raise LawApiError("행정규칙 본문 없음")
        effective = str(detail.get("시행일자", ""))
        try:
            effective = datetime.strptime(effective, "%Y%m%d").date().isoformat()
        except ValueError:
            effective = None
        return {"id": id, "title": str(detail.get("행정규칙명", "행정규칙")), "body": body,
                "effective_date": effective, "source_url": f"https://www.law.go.kr/행정규칙/(일련번호){id}"}


class _PlainText(HTMLParser):
    def __init__(self):
        super().__init__(convert_charrefs=True)
        self.parts: list[str] = []
        self.hidden = 0

    def handle_starttag(self, tag, attrs):
        if tag in {"script", "style"}:
            self.hidden += 1
        elif not self.hidden and tag in {"p", "div", "br", "li"}:
            self.parts.append("\n")

    def handle_endtag(self, tag):
        if tag in {"script", "style"}:
            self.hidden = max(0, self.hidden - 1)
        elif not self.hidden and tag in {"p", "div", "li"}:
            self.parts.append("\n")

    def handle_data(self, data):
        if not self.hidden:
            self.parts.append(data)


def _detail_text(value, keys: set[str]) -> str:
    pieces: list[str] = []

    def flatten(node):
        if isinstance(node, str):
            parser = _PlainText()
            parser.feed(node)
            text = "".join(parser.parts).strip()
            if text:
                pieces.append(text)
        elif isinstance(node, list):
            for item in node:
                flatten(item)
        elif isinstance(node, dict):
            # A container (especially 부칙) also carries dates and serial numbers.
            for key, child in node.items():
                if key == "content" or key in keys:
                    flatten(child)
                else:
                    walk(child)

    def walk(node):
        if isinstance(node, dict):
            for key, child in node.items():
                if key in keys:
                    flatten(child)
                else:
                    walk(child)
        elif isinstance(node, list):
            for child in node:
                walk(child)

    walk(value)
    return "\n\n".join(pieces)
