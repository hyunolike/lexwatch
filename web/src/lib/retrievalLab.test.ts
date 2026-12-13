import { describe, it, expect } from "vitest";
import { filterCases, selectCase, selectHit, type LabCase, type LabData } from "./retrievalLab";

const sample = (id: string, lawId: string, type: string, recall: number) => ({ id, lawId, type, query: id,
  answers: ["law:1:제1조"], tokens: {bigram: [], kiwi: []}, lawName: lawId,
  methods: {"bm25-bigram": {metrics: {recall10: recall}, top: [{chunkId: "a", evidenceId: "law:1:제1조"} ]},
    "bm25-kiwi": {metrics: {recall10: 1}, top: [{chunkId: "b", evidenceId: "law:1:제2조"} ]}} }) as unknown as LabCase;

describe("retrieval lab state", () => {
  const cases = [sample("질문1", "1", "keyword", 0), sample("질문2", "2", "paraphrase", 1)];
  it("combines filters and detects partial failures for the selected method", () => {
    expect(filterCases(cases, {lawId: "1", type: "keyword", query: "질문", failedOnly: true, method: "bm25-bigram"}).map(c=>c.id)).toEqual(["질문1"]);
    expect(filterCases(cases, {lawId: "all", type: "all", query: "", failedOnly: true, method: "bm25-kiwi"})).toEqual([]);
  });
  it("never retains a question hidden by a filter and handles empty results", () => {
    expect(selectCase([cases[1]], cases[0].id)?.id).toBe("질문2");
    expect(selectCase([], "질문1")).toBeUndefined();
  });
  it("never shows a stale source from another retrieval method", () => {
    const data = {evidence: {a: {text:"첫 본문"}, b:{text:"다른 본문"}}} as unknown as LabData;
    expect(selectHit(data, cases[0], "bm25-kiwi", "a")?.source.text).toBe("다른 본문");
    expect(selectHit(data, undefined, "bm25-kiwi", "a")).toBeUndefined();
  });
});
