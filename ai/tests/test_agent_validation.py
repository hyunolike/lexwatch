import time

import pytest

from app.agent.evidence import source_digest
from app.agent.validation import validate_citations, verify_memo
from app.providers.llm.base import OutputInvalid
from app.schemas import Evidence, EvidencePassage, LawSummary, MemoSentence
from tests.test_agent import LAW, Scripted


ARTICLE = Evidence(
    id="law:001872:제50조", kind="law", title="근로기준법 제50조",
    body="근로시간은 휴게시간을\n제외하고 40시간을 초과할 수 없다.",
    source_mst="100001", content_level="source_text",
)
OTHER = Evidence(
    id="law:001872:제56조", kind="law", title="근로기준법 제56조",
    body="연장근로에 대해서는 통상임금에 가산하여 지급한다.",
    source_mst="100001", content_level="source_text",
)
LAW_SUMMARY = LawSummary.model_validate(LAW)
QUOTE = "휴게시간을 제외하고 40시간을 초과할 수 없다."


def memo(*citations, sentence="주당 근로시간 한도 산정에서 휴게시간을 빼야 한다."):
    return MemoSentence(sentence=sentence, citations=list(citations or (ARTICLE.id,)))


def verdict(index=0, evidence_id=ARTICLE.id, quote=QUOTE, result="supported"):
    return {"sentence_index": index, "verdict": result, "evidence_id": evidence_id,
            "quote": quote, "reason": "근로시간 산정에서 휴게시간을 제외하는 내용이다."}


def test_legacy_id_alias_resolves_without_rewriting_the_citation():
    article = ARTICLE.model_copy(update={"id": "law:001872:50", "source_mst": None, "content_level": "legacy"})
    claim = memo()
    assert validate_citations([claim], [article], law=LAW_SUMMARY) == []
    assert claim.citations == [ARTICLE.id] and article.id == "law:001872:50"


@pytest.mark.parametrize("content_level,body", [("discovery", "검색 목록 본문"), ("legacy", " \n")])
@pytest.mark.parametrize("original_first", [False, True])
async def test_acquired_original_is_citable_regardless_of_placeholder_order(content_level, body, original_first):
    placeholder = Evidence(id="law:001872:50", kind="law", title="검색 자료", body=body, content_level=content_level)
    evidence = [ARTICLE, placeholder] if original_first else [placeholder, ARTICLE]
    claim = memo()
    assert validate_citations([claim], evidence, law=LAW_SUMMARY) == []

    llm = Scripted({"checks": [verdict()]})
    checks = await verify_memo([claim], evidence, llm, time.monotonic() + 10, law=LAW_SUMMARY)
    assert [(check.verdict, check.evidence_id, check.quote) for check in checks] == [
        ("supported", evidence[0].id, QUOTE),
    ]


@pytest.mark.parametrize("extra", [
    Evidence(id="prec:9", kind="precedent", title="판례", body="사건 번호", content_level="discovery"),
    Evidence(id="prec:8", kind="precedent", title="판례", body="사건 번호"),
    Evidence(id="group:labor", kind="group_interest", title="노동", body="검토 지시"),
    Evidence(id="law:001872:제99조", kind="law", title="조문", body=" \n"),
])
def test_mixed_citations_fail_if_any_id_lacks_original_text(extra):
    problems = validate_citations([memo(ARTICLE.id, extra.id)], [ARTICLE, extra], law=LAW_SUMMARY)
    assert len(problems) == 1 and extra.id in problems[0]


def test_blank_sentence_is_rejected_even_with_a_valid_citation():
    assert validate_citations([memo(sentence="  \n")], [ARTICLE])


async def test_verifier_accepts_normalized_quote_and_returns_checks_in_memo_order():
    second = verdict(1, OTHER.id, "통상임금에 가산하여 지급한다.")
    llm = Scripted({"checks": [second, verdict()]})
    checks = await verify_memo([memo(), memo(OTHER.id)], [ARTICLE, OTHER], llm, time.monotonic() + 10)
    assert [(c.sentence_index, c.verdict, c.quote) for c in checks] == [
        (0, "supported", QUOTE), (1, "supported", "통상임금에 가산하여 지급한다."),
    ]


async def test_verifier_finds_quote_in_an_additional_original_passage():
    passage = EvidencePassage(text=OTHER.body, body_sha256=source_digest(OTHER.body), source_sha256="original")
    article = ARTICLE.model_copy(update={"passages": [passage]})
    llm = Scripted({"checks": [verdict(quote=OTHER.body)]})
    checks = await verify_memo([memo()], [article], llm, time.monotonic() + 10)
    assert checks[0].verdict == "supported" and checks[0].quote == OTHER.body


@pytest.mark.parametrize("claim", [
    verdict(quote="40시간을 초과할 수 있다."),
    verdict(evidence_id=OTHER.id, quote=OTHER.body),
    verdict(quote="40시간", result="approved"),
    verdict(index=True),
    verdict(quote=" "),
    verdict(quote=None, evidence_id=None),
    verdict(quote="원문에 없는 구절", result="uncertain"),
])
async def test_untrusted_verifier_rows_return_uncertainty_without_an_unchecked_quote(claim):
    llm = Scripted({"checks": [claim]})
    checks = await verify_memo([memo()], [ARTICLE, OTHER], llm, time.monotonic() + 10)
    assert [(c.sentence_index, c.verdict, c.quote) for c in checks] == [(0, "uncertain", None)]
    assert checks[0].reason


@pytest.mark.parametrize("claims", [
    [],
    [verdict()],
    [verdict(), verdict()],
    [verdict(), verdict(2)],
    [verdict(), verdict(1), verdict(1)],
])
async def test_verifier_requires_exactly_one_check_for_each_memo_sentence(claims):
    llm = Scripted({"checks": claims})
    checks = await verify_memo([memo(), memo()], [ARTICLE], llm, time.monotonic() + 10)
    assert [(c.sentence_index, c.verdict, c.quote) for c in checks] == [
        (0, "uncertain", None), (1, "uncertain", None),
    ]


async def test_verifier_does_not_join_two_passages_to_construct_a_quote():
    passage = EvidencePassage(text=OTHER.body, body_sha256=source_digest(OTHER.body), source_sha256="original")
    article = ARTICLE.model_copy(update={"passages": [passage]})
    llm = Scripted({"checks": [verdict(quote="수 없다. 연장근로에 대해서는")]})
    checks = await verify_memo([memo()], [article], llm, time.monotonic() + 10)
    assert checks[0].verdict == "uncertain" and checks[0].quote is None


async def test_same_id_discovery_text_does_not_become_a_quotable_passage():
    discovery = ARTICLE.model_copy(update={"body": "목록에만 들어 있는 검색 설명이다.", "content_level": "discovery"})
    llm = Scripted({"checks": [verdict(quote=discovery.body)]})
    checks = await verify_memo([memo()], [ARTICLE, discovery], llm, time.monotonic() + 10)
    assert checks[0].verdict == "uncertain" and checks[0].quote is None


@pytest.mark.parametrize("pinned_first", [True, False])
async def test_legacy_text_cannot_inherit_the_version_of_an_aliased_article(pinned_first):
    legacy = Evidence(id="law:001872:50", kind="law", title="이전 수집 본문", body="구판에만 있는 조문이다.")
    evidence = [ARTICLE, legacy] if pinned_first else [legacy, ARTICLE]
    llm = Scripted({"checks": [verdict(quote=legacy.body)]})
    checks = await verify_memo([memo()], evidence, llm, time.monotonic() + 10, law=LAW_SUMMARY)
    assert checks[0].verdict == "uncertain" and checks[0].quote is None

    llm = Scripted({"checks": [verdict()]})
    checks = await verify_memo([memo()], evidence, llm, time.monotonic() + 10, law=LAW_SUMMARY)
    assert (checks[0].verdict, checks[0].evidence_id, checks[0].quote) == ("uncertain", None, None)


async def test_verifier_preserves_an_explicit_unsupported_verdict():
    llm = Scripted({"checks": [verdict(result="unsupported")]})
    checks = await verify_memo([memo()], [ARTICLE], llm, time.monotonic() + 10)
    assert checks[0].verdict == "unsupported" and checks[0].quote == QUOTE


async def test_verifier_does_not_accept_a_blanket_claim_from_truncated_evidence():
    article = ARTICLE.model_copy(update={"truncated": True})
    llm = Scripted({"checks": [verdict()]})
    checks = await verify_memo([memo(sentence="예외 없이 모든 근로자에게 40시간 한도가 적용된다.")],
                               [article], llm, time.monotonic() + 10)
    assert checks[0].verdict == "uncertain" and checks[0].quote == QUOTE


async def test_truncation_is_retained_when_a_tool_adds_a_passage_to_the_same_id():
    excerpt = ARTICLE.model_copy(update={"body": OTHER.body, "truncated": True})
    llm = Scripted({"checks": [verdict(quote=OTHER.body)]})
    checks = await verify_memo([memo()], [ARTICLE, excerpt], llm, time.monotonic() + 10)
    assert checks[0].verdict == "uncertain" and checks[0].quote == OTHER.body


async def test_verifier_does_not_call_model_for_a_discovery_only_citation():
    article = ARTICLE.model_copy(update={"content_level": "discovery"})
    checks = await verify_memo([memo()], [article], Scripted(), time.monotonic() + 10)
    assert checks[0].verdict == "uncertain" and checks[0].quote is None


@pytest.mark.parametrize("citations", [["x" * 1001], [f"unknown:{index}" for index in range(100)]])
async def test_invalid_citations_yield_bounded_uncertainty(citations):
    checks = await verify_memo([memo(*citations)], [ARTICLE], Scripted(), time.monotonic() + 10)
    assert [(check.sentence_index, check.verdict, check.quote) for check in checks] == [(0, "uncertain", None)]
    assert "인용" in checks[0].reason and len(checks[0].reason) <= 1000


async def test_verifier_provider_output_error_does_not_leak_its_payload():
    llm = Scripted(OutputInvalid("untrusted payload"))
    checks = await verify_memo([memo()], [ARTICLE], llm, time.monotonic() + 10)
    assert checks[0].verdict == "uncertain" and "untrusted payload" not in checks[0].reason


@pytest.mark.parametrize("reverse", [False, True])
def test_equal_excerpts_conservatively_merge_truncation(reverse):
    from app.agent.validation import evidence_index
    a = ARTICLE.model_copy(update={"source_sha256": source_digest(ARTICLE.body + "후속 조항")})
    b = a.model_copy(update={"truncated":True})
    items = [b,a] if reverse else [a,b]
    assert evidence_index(items)[a.id].truncated
    whole = a.model_copy(update={"body": ARTICLE.body + "후속 조항"})
    assert not evidence_index([whole,b])[a.id].truncated


def test_malformed_double_article_suffix_is_not_a_citation():
    assert validate_citations([memo("law:001872:제50조조")], [ARTICLE])


async def test_verifier_holds_when_cited_passages_exceed_the_total_source_budget():
    articles = [ARTICLE.model_copy(update={"id":f"prec:{n}", "kind":"precedent", "body":"원문" * 1900}) for n in range(3)]
    lines = [memo(item.id) for item in articles]
    llm = Scripted({"checks":[verdict(i, e.id, "원문") for i,e in enumerate(articles)]})
    checks = await verify_memo(lines, articles, llm, time.monotonic()+10)
    assert llm.calls == 0
    assert all(c.verdict == "uncertain" and "CONTEXT_BUDGET_EXCEEDED" in c.reason for c in checks)


def test_pinned_upgrade_of_a_substantive_legacy_body_requires_a_full_digest():
    from app.agent.validation import evidence_index
    legacy = Evidence(id=ARTICLE.id, kind="law", title="이전 자료", body=ARTICLE.body)
    with pytest.raises(ValueError, match="EVIDENCE_CONFLICT"):
        evidence_index([legacy, ARTICLE], law=LAW_SUMMARY)
