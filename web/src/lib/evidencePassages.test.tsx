import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it } from "vitest";
import { EvidencePanel } from "@/app/reviews/[id]/EvidencePanel";
import type { EvidenceItem } from "./api";

const evidence: EvidenceItem = {
  id: "law:123:제50조",
  kind: "article",
  title: "제50조(신고)",
  sourceUrl: "https://www.law.go.kr/법령/예시",
  excerpt: "신고에 필요한 사항을 정한다. ".repeat(16).slice(0, 240),
};

function renderEvidence(item: EvidenceItem) {
  return renderToStaticMarkup(
    <EvidencePanel
      sentence={0}
      cited={[item.id]}
      allCited={[item.id]}
      selected={item.id}
      onSelect={() => {}}
      evidence={[item]}
      oldNew={[]}
    />,
  );
}

describe("review evidence passages", () => {
  it("shows the quoted source beyond the 240-character excerpt in a labelled disclosure", () => {
    const quote = "변경 사항은 30일 이내에 신고해야 한다.";
    const item = {
      ...evidence,
      passages: [{ text: quote, body_sha256: "a".repeat(64), source_sha256: "b".repeat(64) }],
    };
    expect(evidence.excerpt).toHaveLength(240);
    expect(evidence.excerpt).not.toContain(quote);

    const markup = renderEvidence(item);

    expect(markup).toMatch(
      /<details\b[^>]*><summary\b[^>]*>추가 원문 보기<\/summary>[\s\S]*?변경 사항은 30일 이내에 신고해야 한다\.[\s\S]*?<\/details>/,
    );
  });

  it("opens the stored primary snapshot and shows a repeated passage only once", () => {
    const quote = "신고서는 접수일로부터 30일 이내 제출한다.";
    const body = "본문 ".repeat(185) + quote + " 후속 조항".repeat(20);
    const item = { ...evidence, body, excerpt: body.slice(0, 240), passages: [] };
    const markup = renderEvidence(item);
    expect(markup).toContain(item.excerpt);
    expect(markup).toMatch(/<details[\s\S]*?<summary[\s\S]*?신고서는 접수일로부터 30일 이내 제출한다[\s\S]*?<\/details>/);
    const repeated = renderEvidence({ ...item, passages: [{ text: body, body_sha256: "a", source_sha256: "b" }] });
    expect(repeated.split(quote)).toHaveLength(2);
  });

  it("renders markup in the source as plain text", () => {
    const item = {
      ...evidence,
      passages: [{ text: "<em>신고</em> & 증빙", body_sha256: "a".repeat(64), source_sha256: "b".repeat(64) }],
    };

    const markup = renderEvidence(item);

    expect(markup).toContain("&lt;em&gt;신고&lt;/em&gt; &amp; 증빙");
    expect(markup).not.toContain("<em>신고</em>");
  });

  it("preserves the excerpt and source link for older evidence", () => {
    const markup = renderEvidence(evidence);

    expect(markup).toContain(`${evidence.excerpt}…`);
    expect(markup).toContain(`href="${evidence.sourceUrl}"`);
    expect(markup).toContain("법제처 원문 보기");
    expect(markup).not.toContain("<details");
  });
});
