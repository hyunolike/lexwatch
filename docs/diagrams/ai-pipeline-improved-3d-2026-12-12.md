# AI 파이프라인 개선안 3D 그림

- 제작일: 2026-12-12
- 제작 방식: 내장 `image_gen` 이미지 생성 도구
- 산출물: [PNG](../images/ai-pipeline-improved-3d-2026-12-12.png)
- 기준: [국내외 기술 조사](../research/ai-pipeline-2026-12-12.md)
- 용도: 수집부터 전처리·청킹·임베딩·색인·검색·조사·검증·평가까지의 개선 제안 설명

현재 운영 구조의 실측 화면이 아니다. 기존 기반은 청록색, 도입 후보는 주황색 점선과 후보 배지로 구분했다. Docling/Upstage, Ragas/DeepEval, Langfuse/Phoenix의 슬래시는 비교 대안이며 모두 동시 도입한다는 뜻이 아니다. 시점 필터·원문 위치·색인 버전 강화도 후속 검토 항목이다.

기술 로고는 생성 모델이 묘사한 식별용 표현이며 공식 브랜드 원본 파일이 아니다. 실제 구현 상태는 조사 문서와 운영 검증 기록을 기준으로 확인한다.

## 최종 생성 프롬프트

```text
+Use case: infographic-diagram.
Create one polished high-resolution landscape 3D isometric architectural infographic, 16:9 composition, for LexWatch, a Korean legal-change analysis application. The user wants to see the entire IMPROVED PROPOSED end-to-end AI pipeline with technology logos, friendly soft 3D forms, and clear Korean labels. This is a concept architecture proposal, NOT a claim that the new components are deployed.

Visual direction: professional yet approachable, rounded miniature 3D modules, slightly playful tiny owl researcher mascot near the agent station, warm off-white background, charcoal typography, deep teal and blue for established foundations, warm amber accents for improvement proposals, restrained lavender in AI stage. Soft realistic studio light, ambient shadows, high-detail ceramic and frosted glass materials. An editorial technology architecture illustration, visually beautiful but readable, not a dashboard screenshot. Crisp big front-facing Korean text placards independent of perspective. Lots of generous white space.

Exact title at top: "LexWatch"
Exact subtitle: "전처리부터 평가까지, 개선된 AI 파이프라인"
Prominent small orange pill under subtitle: "개선 제안 · 실제 도입 전"
Legend upper right: teal solid "기존 기반" and amber dotted "도입 후보".
The whole drawing must visually distinguish proposed improvements from existing foundations. Use orange dashed outlines and small orange "후보" chips on new tool choices.

Composition: eight clearly numbered substantial 3D stations in TWO horizontal rows of FOUR:
top row read 01 -> 02 -> 03 -> 04, bottom row read 05 -> 06 -> 07 -> 08. Show a clear labeled wrapping connection from 04 to 05 along outer edge, no ambiguous lines or crossing through cards. Consistent restrained solid teal directional arrows for data movement. Include a wide foundation strip below both rows for evaluation and observability, with thin amber feedback arrows returning toward preprocessing and retrieval.

Stations and precise minimal typography:
01 "원문 수집"
Miniature official document archive, XML and PDF sheets.
Name plaque "법제처 API"
Smaller sublabel "원문 · 개정본 · 시행일"
Small orange PDF stack and dotted branch indicate expanded PDF/HWP input is proposed.

02 "전처리"
3D document scanner with neatly reconstructed table and cleaning lens.
Orange dotted proposal badge.
Technology plaque "Docling / Upstage" with recognizable Docling duck/wordmark and Upstage U logo/wordmark on small white technology tiles.
Smaller sublabel "본문 · 표 · 읽기 순서"
Meaning: alternative parser choices, not two required simultaneous services.

03 "구조 청킹"
3D legal document splitting into numbered connected paragraph blocks, maintaining a chain back to parent document.
Purple .NET official-style square logo tile, orange little Kiwi wordmark tile labelled "후보".
Technology plaque ".NET · Kiwi 후보"
Smaller sublabel "조문 · 항 · 원문 위치"

04 "임베딩"
3D neural vector beads being organized into tidy grids.
Recognizable orange Cloudflare cloud logo on a white technology tile, clear text "Cloudflare · BGE-M3".
Smaller sublabel "모델별 벡터 · 버전 구분"
Do NOT suggest all BGE sparse or multi-vector features are already used.

05 "색인"
Beautiful miniature database cylinders, layered version cards and a well-recognizable blue PostgreSQL elephant logo, plus pgvector text.
Technology plaque "PostgreSQL + pgvector"
Smaller sublabel "버전별 색인 · 근거 계보"

06 "검색 · 재순위"
3D magnifying glass merging two ranked stacks into a short ranked list.
Main technology plaque "BM25 + Dense · RRF"
Small orange chip "BGE Reranker 후보".
Smaller sublabel "기준일 필터 · 관련 근거"
Visually show reranking as an orange proposed extension to established retrieval.

07 "AI 조사"
One friendly tiny owl working alongside a parent AI agent and a SINGLE small source-research assistant, visible planning checklist and a checkpoint/save icon.
Recognizable LangChain chain logo, LangGraph connected-node logo, and prominent "Deep Agents" wordmark on independent crisp branded tiles, small Python logo.
Technology plaque "Deep Agents + LangGraph"
Smaller sublabel "계획 · 원문 조사 · 저장과 재개"
Do not include arbitrary broad autonomous agents or shell execution.

08 "검증 · 승인"
3D source citation cards, calendar and shield/check, then a clear human reviewer silhouette approving a draft. Citation connections between claim and source visible.
Technology plaque ".NET · 사람 검토"
Smaller sublabel "인용 · 시점 확인 · 검토 초안"
Do NOT imply autonomous legal decision or automatic final legal truth.

Wide evaluation and observation foundation strip:
Title "평가 · 관측 · 개선"
Three readable adjacent groups on white tiles with an amber candidate badge:
"ir-measures" with small rank chart, sublabel "검색 평가"
"Ragas / DeepEval" with tasteful small wordmark badges and scorecard, sublabel "답변 · 실행 평가"
"Langfuse / Phoenix" with recognizable simple technology marks where possible and a trace graph, sublabel "비용 · 지연 · 실패 추적"
All these external evaluation/observability tools are candidates, not already installed.
A thin feedback line explicitly labeled "실패 사례 → 평가셋 → 개선" loops back upward to stations 02 and 06.
Tiny footer "기존 시스템을 유지하며 단계별로 검증하는 개선안".

Use authentic recognizable technology logo silhouettes and colors where known, paired with exact readable wordmarks; if a tool has no confidently known symbol, use its exact wordmark on a clean white tile, do not invent a confusing emblem. Prioritize readable Korean and accurate architecture over logo count. Keep text concise exactly as specified, no extra paragraphs, no benchmark percentages, no deployment claims, no screenshot UI, no watermark, no clutter or illegible tiny labels. Station objects must not obscure connectors or labels. Entire image comfortably framed without cropping.
```
