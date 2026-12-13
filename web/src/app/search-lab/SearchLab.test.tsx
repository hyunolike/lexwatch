import React from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { expect, it } from "vitest";
import { SearchLab } from "./SearchLab";
import report from "@/data/retrieval-lab.json";
import type { LabData } from "@/lib/retrievalLab";

it("keeps all search methods available when filters leave no cases", () => {
  const html = renderToStaticMarkup(<SearchLab data={{...report, cases: []} as LabData} />);
  expect(html).toContain('aria-label="근거를 볼 검색 방식"');
  for (const method of report.methods) expect(html).toContain(`>${method.name}</button>`);
  expect(html).toContain("조건에 맞는 질문이 없습니다.");
});
