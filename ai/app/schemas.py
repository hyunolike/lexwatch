from __future__ import annotations

from datetime import date, datetime
from typing import Literal

from pydantic import BaseModel, Field


class ProviderInfo(BaseModel):
    name: str
    kind: Literal["nvidia", "cloudflare", "groq", "fallback"]


class EvidencePassage(BaseModel):
    text: str = Field(max_length=4000)
    body_sha256: str
    source_sha256: str


class Evidence(BaseModel):
    id: str
    kind: str
    title: str
    body: str
    source_url: str | None = None
    source_id: str | None = None
    source_mst: str | None = None
    effective_date: date | None = None
    fetched_at: datetime | None = None
    body_sha256: str | None = None
    source_sha256: str | None = None
    content_level: Literal["source_text", "discovery", "legacy"] = "legacy"
    truncated: bool = False
    passages: list[EvidencePassage] = Field(default_factory=list, max_length=2)


class LawSummary(BaseModel):
    law_id: str
    name: str
    promulgation_date: date
    effective_date: date | None = None
    summary: str
    mst: str | None = None  # 법령일련번호; preferred over law_id for lawService calls


class MemoSentence(BaseModel):
    sentence: str
    citations: list[str] = Field(min_length=1)


class EmbedRequest(BaseModel):
    texts: list[str]
    input_type: Literal["query", "passage"]


class EmbedResponse(BaseModel):
    vectors: list[list[float]]
    provider: ProviderInfo
