"use client";

import { useState } from "react";
import { ArrowRight, Check, FlaskConical, Search } from "lucide-react";
import { PageHeader } from "@/components/ds/layout";
import { Callout } from "@/components/ds/Callout";
import { articleName, filterCases, percent, selectCase, selectHit, TYPE_NAMES, type LabData, type MethodId } from "@/lib/retrievalLab";

const field = "w-full rounded-md border border-line-strong bg-surface px-3 py-2 text-ui text-ink";
const panel = "rounded-lg border border-line bg-surface p-4 sm:p-5";
const metricNames = {recall10:"정답 근거 회수율 · Recall@10",ndcg10:"순위 품질 · nDCG@10",mrr10:"첫 정답 순위 · MRR@10"} as const;

export function SearchLab({data}: {data: LabData}) {
  const [lawId, setLaw] = useState("all");
  const [type, setType] = useState("all");
  const [query, setQuery] = useState("");
  const [failedOnly, setFailed] = useState(false);
  const [method, setMethod] = useState<MethodId>("bm25-bigram");
  const [caseId, setCase] = useState(data.cases[0]?.id ?? "");
  const [chunkId, setChunk] = useState("");
  const cases = filterCases(data.cases, {lawId,type,query,failedOnly,method});
  const current = selectCase(cases, caseId);
  const selected = selectHit(data, current, method, chunkId);
  const laws = [...new Map(data.cases.map(c=>[c.lawId,c.lawName])).entries()];
  const summary = type === "all" ? data.summary : data.byType[type];
  return <div className="space-y-6">
    <PageHeader title="검색 비교" />
    <section className="relative overflow-hidden rounded-xl border border-brand/20 bg-brand-subtle p-6 sm:p-8">
      <div className="mb-4 flex items-center gap-2 text-label text-brand-fg"><FlaskConical aria-hidden className="size-4" /> 검색 실험실 <span className="rounded-full bg-surface px-2 py-0.5 text-caption">추가 API 호출 없음</span></div>
      <h2 className="font-serif text-title-md text-ink sm:text-title-lg">같은 질문, 다른 검색 결과</h2>
      <p className="mt-3 max-w-2xl text-ui leading-relaxed text-ink-muted">한국어를 나누는 방식과 검색 방법을 바꾸면 어떤 근거를 찾는지 달라집니다. 녹화 법령 3개와 평가 질문 36개로 직접 비교해 보세요.</p>
      <div className="mt-5 flex flex-wrap items-center gap-2 text-caption text-ink-muted"><span>질문 선택</span><ArrowRight aria-hidden className="size-3"/><span>검색 방식 비교</span><ArrowRight aria-hidden className="size-3"/><span>조문 근거 확인</span></div>
    </section>

    <Callout tone="info" title="실제 라이브러리로 계산한 오프라인 실험입니다">
      Kiwi와 ir-measures로 미리 계산한 결과입니다. 자유 입력의 실시간 검색이나 현재 법률의 정확도 평가가 아닙니다. 임베딩은 저장된 BGE-M3 벡터를 사용하며 운영 검색 설정은 유지됩니다.
    </Callout>

    <section className={panel} aria-labelledby="summary-title">
      <div className="mb-4 flex flex-wrap items-baseline justify-between gap-2"><h2 id="summary-title" className="text-title-sm text-ink">방식별 평가 결과</h2><p className="text-caption text-ink-muted">{type === "all" ? "전체 36질의" : TYPE_NAMES[type]} 기준 · 법령 필터와 별개인 고정 평가 집계</p></div>
      <div className="overflow-x-auto">
        <table className="w-full min-w-[640px] text-left text-label">
          <caption className="sr-only">검색 방식별 검색 지표. 답변 정확도가 아닌 정답 근거의 검색 결과입니다.</caption>
          <thead><tr className="border-b border-line text-ink-muted"><th scope="col" className="pb-3 pr-4">검색 방식</th>{Object.entries(metricNames).map(([key,name])=><th scope="col" key={key} className="pb-3 pr-4 font-medium">{name}</th>)}</tr></thead>
          <tbody>{data.methods.map(m=><tr key={m.id} className="border-b border-line last:border-0"><th scope="row" className="py-3 pr-4 font-medium text-ink">{m.name}</th>{Object.keys(metricNames).map(key=><td key={key} className="py-3 pr-4 font-mono tabular-nums text-ink-muted">{key === "recall10" ? percent(summary[m.id].recall10) : summary[m.id][key as "ndcg10"|"mrr10"].toFixed(3)}</td>)}</tr>)}</tbody>
        </table>
      </div>
      <p className="mt-3 text-caption text-ink-muted">회수율은 정답 근거를 찾은 비율입니다. nDCG와 MRR은 1에 가까울수록 정답이 앞에 있습니다. 검색어 분석을 추가해도 점수가 높아지는 것은 아닙니다.</p>
    </section>

    <section className={panel} aria-labelledby="question-title">
      <h2 id="question-title" className="mb-4 text-title-sm text-ink">비교할 질문</h2>
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        <label className="space-y-1.5 text-label text-ink-muted">법령<select className={field} value={lawId} onChange={e=>setLaw(e.target.value)}><option value="all">전체 법령</option>{laws.map(([id,name])=><option key={id} value={id}>{name}</option>)}</select></label>
        <label className="space-y-1.5 text-label text-ink-muted">질문 유형<select className={field} value={type} onChange={e=>setType(e.target.value)}><option value="all">전체 유형</option>{Object.entries(TYPE_NAMES).map(([id,name])=><option key={id} value={id}>{name}</option>)}</select></label>
        <label className="space-y-1.5 text-label text-ink-muted">질문 목록에서 찾기<input type="search" className={field} value={query} onChange={e=>setQuery(e.target.value)} placeholder="예: 근로, 개인정보" /></label>
      </div>
      <label className="mt-4 flex items-center gap-2 text-label text-ink-muted"><input type="checkbox" checked={failedOnly} onChange={e=>setFailed(e.target.checked)} className="size-4 accent-brand"/>선택한 검색 방식에서 정답 근거가 일부 누락된 질문만</label>
      <p className="mt-3 text-caption text-ink-muted" role="status">{cases.length}개 질문{current ? ` · ${current.lawName}` : " · 조건에 맞는 질문이 없습니다."}</p>
      {current && <label className="mt-4 block space-y-2 text-label text-ink-muted">평가 질문<select className={field} value={current.id} onChange={e=>{setCase(e.target.value);setChunk("");}}>{cases.map(c=><option key={c.id} value={c.id}>{c.id} · {c.query.replaceAll("\n"," ")}</option>)}</select></label>}
    </section>

    {current ? <>
      <section className={panel} aria-labelledby="ranking-title">
        <div className="mb-4 flex flex-wrap items-start justify-between gap-3"><div><h2 id="ranking-title" className="text-title-sm text-ink">어떤 근거를 찾았나요?</h2><p className="mt-2 whitespace-pre-line text-ui text-ink-muted">{current.query}</p></div><span className="rounded-full bg-surface-sunken px-3 py-1 text-caption text-ink-muted">{TYPE_NAMES[current.type]}</span></div>
        <p className="mb-4 text-label text-ink-muted">작성자 정답: {current.answers.map(articleName).join(", ")}</p>
        <div className="mb-5 flex flex-wrap gap-2" role="group" aria-label="근거를 볼 검색 방식">{data.methods.map(m=><button type="button" key={m.id} aria-pressed={method===m.id} onClick={()=>{setMethod(m.id);setChunk("");}} className={`rounded-md border px-3 py-2 text-label ${method===m.id?"border-brand bg-brand text-on-brand":"border-line-strong bg-surface text-ink-muted hover:bg-surface-sunken"}`}>{m.name}</button>)}</div>
        <div className="grid gap-5 lg:grid-cols-[minmax(0,1fr)_minmax(0,1.2fr)]">
          <div>
            <p className="mb-3 text-label text-ink-muted">상위 10개 · 정답 근거 회수율 {percent(current.methods[method].metrics.recall10)}</p>
            <ol className="space-y-2">{current.methods[method].top.map((hit,index)=>{
              const correct = current.answers.includes(hit.evidenceId);
              return <li key={hit.chunkId}><button type="button" onClick={()=>setChunk(hit.chunkId)} aria-pressed={selected?.hit.chunkId===hit.chunkId} className={`flex w-full items-center gap-3 rounded-md border p-3 text-left ${selected?.hit.chunkId===hit.chunkId?"border-brand bg-brand-subtle":"border-line hover:bg-surface-sunken"}`}><span className="w-5 shrink-0 font-mono text-caption text-ink-muted">{index+1}</span><span className="min-w-0 flex-1 text-label text-ink">{articleName(hit.evidenceId)}</span>{correct && <span className="flex shrink-0 items-center gap-1 text-caption text-success"><Check aria-hidden className="size-3"/>정답 근거</span>}</button></li>;
            })}</ol>
            {current.methods[method].top.length===0 && <p className="text-ui text-ink-muted">매칭된 근거가 없습니다.</p>}
          </div>
          <div className="min-w-0 rounded-lg border border-line bg-surface-sunken p-4">
            {selected ? <><h3 className="text-title-sm text-ink">{articleName(selected.hit.evidenceId)} · 녹화 조문</h3><p className="mt-1 break-all font-mono text-micro text-ink-subtle">{selected.hit.chunkId}</p><div tabIndex={0} role="region" aria-label="선택한 조문 근거 본문" className="mt-4 max-h-[32rem] overflow-y-auto whitespace-pre-wrap break-words text-ui leading-relaxed text-ink-muted">{selected.source.text}</div><p className="mt-4 text-caption text-ink-subtle">검색에 사용한 청크입니다. 현행 법령 전체를 뜻하지 않습니다.</p></> : <p className="text-ui text-ink-muted">표시할 근거가 없습니다.</p>}
          </div>
        </div>
      </section>
      <section className={panel} aria-labelledby="tokens-title"><h2 id="tokens-title" className="mb-4 text-title-sm text-ink">질문을 어떻게 나눴나요?</h2><div className="grid gap-4 md:grid-cols-2">{([ ["기존 어절·바이그램",current.tokens.bigram], ["Kiwi 형태소·조문 식별자",current.tokens.kiwi] ] as const).map(([title,tokens])=><div key={title} className="min-w-0"><h3 className="mb-3 text-label font-medium text-ink-muted">{title} · {tokens.length}개</h3><div className="flex flex-wrap gap-1.5">{tokens.map((token,i)=><span key={`${token}-${i}`} className="max-w-full break-all rounded bg-surface-sunken px-2 py-1 font-mono text-caption text-ink-muted">{token}</span>)}</div></div>)}</div></section>
    </> : <div className={`${panel} flex items-center gap-3 text-ui text-ink-muted`}><Search aria-hidden className="size-5"/>조건을 바꾸면 다른 평가 질문을 볼 수 있습니다.</div>}

    <details className={panel}><summary className="cursor-pointer text-label font-medium text-ink">자료와 재현 정보</summary><div className="mt-4 space-y-2 break-words text-caption text-ink-muted"><p>{data.provenance.note}</p><p>결과 생성: {new Date(data.provenance.generatedAt).toISOString().slice(0,10)} UTC · 저장 벡터: {data.provenance.model}</p><p>{Object.entries(data.provenance.libraries).map(([name,version])=>`${name} ${version}`).join(" / ")}</p><p>토큰 정책: {data.provenance.tokenPolicy}</p><p>한 법령 안에서 검색하며, 동일한 청크·정답·저장 벡터를 사용합니다. 세 기본 검색 경로는 기존 SQL 결과와 대조합니다. Kiwi는 이 실험에서만 사용하고 운영 기본값을 바꾸지 않습니다.</p></div></details>
  </div>;
}
