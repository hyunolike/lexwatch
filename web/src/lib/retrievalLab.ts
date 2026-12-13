export const METHOD_IDS = ["bm25-bigram", "bm25-kiwi", "dense-cache", "hybrid-bigram", "hybrid-kiwi"] as const;
export type MethodId = typeof METHOD_IDS[number];
export type Metrics = { recall5: number; recall10: number; ndcg10: number; mrr10: number };
export type Hit = { evidenceId: string; chunkId: string; score: number };
export type LabCase = {
  id: string; lawId: string; lawName: string; type: string; query: string; answers: string[];
  tokens: { bigram: string[]; kiwi: string[] };
  methods: Record<MethodId, { metrics: Metrics; ranking: string[]; top: Hit[] }>;
};
export type LabData = {
  schemaVersion: number;
  provenance: { generatedAt: string; model: string; note: string; libraries: Record<string, string>; tokenPolicy: string };
  methods: { id: MethodId; name: string }[];
  summary: Record<MethodId, Metrics>;
  byType: Record<string, Record<MethodId, Metrics>>;
  cases: LabCase[];
  evidence: Record<string, { evidenceId: string; text: string }>;
};
export type LabFilter = { lawId: string; type: string; query: string; failedOnly: boolean; method: MethodId };
export const TYPE_NAMES: Record<string, string> = { keyword: "조문 표현", paraphrase: "실무자 표현", operational: "개정 영향" };
export const percent = (value: number) => `${(value * 100).toFixed(1)}%`;
export const articleName = (id: string) => id.split(":").at(-1) ?? id;

export function filterCases(cases: LabCase[], filter: LabFilter): LabCase[] {
  const text = filter.query.trim().toLocaleLowerCase("ko");
  return cases.filter(c => (filter.lawId === "all" || c.lawId === filter.lawId)
    && (filter.type === "all" || c.type === filter.type)
    && (!text || c.query.toLocaleLowerCase("ko").includes(text))
    && (!filter.failedOnly || c.methods[filter.method].metrics.recall10 < 1));
}

export function selectCase(cases: LabCase[], id: string): LabCase | undefined {
  return cases.find(c => c.id === id) ?? cases[0];
}

export function selectHit(data: LabData, item: LabCase | undefined, method: MethodId, chunkId: string) {
  if (!item) return undefined;
  const top = item.methods[method].top;
  const hit = top.find(h => h.chunkId === chunkId) ?? top[0];
  const source = hit && data.evidence[hit.chunkId];
  return source ? { hit, source } : undefined;
}
