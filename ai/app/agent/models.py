from typing import Literal, Self

from pydantic import BaseModel, ConfigDict, Field, model_validator


SUPPORT_REASON_LIMIT = 1000


class SupportCheck(BaseModel):
    """A zero-based memo row's support judgment and its optional original quote."""

    model_config = ConfigDict(extra="forbid", strict=True)

    sentence_index: int = Field(ge=0)
    verdict: Literal["supported", "unsupported", "uncertain"]
    evidence_id: str | None = None
    quote: str | None = Field(default=None, max_length=4000)
    reason: str = Field(min_length=1, max_length=SUPPORT_REASON_LIMIT)

    @model_validator(mode="after")
    def check_fields(self) -> Self:
        if not self.reason.strip():
            raise ValueError("reason must not be blank")
        if (self.evidence_id is None) != (self.quote is None):
            raise ValueError("evidence_id and quote must be provided together")
        if self.quote is not None and not (self.evidence_id and self.evidence_id.strip() and self.quote.strip()):
            raise ValueError("evidence_id and quote must not be blank")
        if self.verdict == "supported" and self.quote is None:
            raise ValueError("supported requires an evidence quote")
        return self


class UsageEvent(BaseModel):
    node: str
    provider: str
    outcome: str
    resumed: bool
    elapsed_ms: int | None = None
    prompt_tokens: int | None = None
    completion_tokens: int | None = None
    total_tokens: int | None = None


class AnalysisInfo(BaseModel):
    runtime: str = Field(default="langgraph", pattern="^(langgraph|deepagents)$")
    graph_version: str
    version_restarted: bool = False
    resumed: bool
    termination_reason: str
    checks: list[SupportCheck]
    usage: list[UsageEvent]
