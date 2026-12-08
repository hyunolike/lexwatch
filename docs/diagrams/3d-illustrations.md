# 시스템과 분석 흐름 3D 그림

기존 Mermaid 구조도와 흐름도를 바탕으로 내장 `image_gen` 도구에서 새 개요 그림을 생성했습니다. 같은 부엉이와 색감을 사용하고, 서비스 역할과 승인 조건은 코드 및 편집 원본에 맞췄습니다. 그림은 주요 흐름을 요약하며 상세 분기는 Mermaid 원본에서 확인할 수 있습니다.

스타일 참고: [LangGraph 전후 비교](../images/langgraph-before-after-3d.png). 기술 로고는 각 기술을 식별하기 위한 표현이며, LangGraph는 [공식 로고](https://github.com/langchain-ai/langgraph/blob/main/.github/images/logo-light.svg)를 참고했습니다.

## 시스템 구조

[생성 이미지](../images/system-architecture-3d.png) · [Mermaid 원본](system-architecture.mmd)

### 생성 프롬프트

```text
Use case: infographic-diagram. Create a NEW Korean technical infographic for LexWatch GitHub README, landscape 16:9, high resolution, polished cute 3D clay/ceramic style. Reference image 1 (existing before/after infographic) is STYLE, palette, character and logo identity reference only, NOT the layout or content to copy. Preserve the beige/brown owl with round glasses, navy lawyer suit and gold scales pin. Ice-blue/lavender/teal near-white background, rounded raised panels, gentle studio lighting, soft shadows. Crisp navy Korean sans-serif text laid flat, large enough at README width 830px; avoid dense tiny copy, decorative clutter and tangled arrows. Small owl integrated tastefully; objects and connections dominate. Technology marks are faithful flat decals; .NET purple square, Python blue/yellow snakes, PostgreSQL blue elephant, Next.js black N. When LangGraph is used, copy the CURRENT logo from reference: dark navy rounded square and four blue circular quarter-cut motifs, lowercase langgraph wordmark. Never use a parrot or chain-link logo. No audience labels such as recruiter, engineer, 채용담당자용, 실무진용. No benchmarks, unsupported metrics, legal accuracy claims, invented brands, watermark or extraneous copy.
Title EXACT: "LexWatch 시스템 구조". Subtitle EXACT: "화면, 업무 흐름, AI 분석의 역할을 나눴습니다".
Layout is a clear architecture diagram, not a vague decorative scene. Top row: a browser/window card on left with owl user, titled "브라우저"; a web card on right with Next.js logo, text "Next.js · Netlify" and "검토 화면". Arrow from BROWSER to WEB labelled "화면".
Middle row: a single softly outlined group headed "Render" containing TWO distinct service cards side by side, left .NET, right Python. .NET card has .NET logo, EXACT "업무 API와 워커", ".NET", "수집 · 재시도 · 저장 · 승인". Python card has Python and current LangGraph logos, EXACT "Python · FastAPI", "분석 · 도구 조회 · 검증", "LangGraph 운영 사용". Arrow from BROWSER DIRECTLY down to .NET, labelled "API 직접 호출". No web-to-API connector: browser, not Netlify server, calls API. Arrow .NET to PYTHON labelled "분류 · 분석 · 검토 보조".
A small GitHub Actions card on far left of middle group with recognizable GitHub Actions symbol, EXACT "GitHub Actions" and "예약 수집"; arrow to .NET.
Bottom row: left small public sources card with law book icon and EXACT "공개 법률 자료", "법제처 · 열린국회정보"; center wide SINGLE physical database cylinder with PostgreSQL elephant and EXACT "Supabase · PostgreSQL", subdivided visibly into TWO compartments labelled "업무 데이터" (small "법령 · 근거 · 초안 · 승인") and "agent_runtime" (small "분석 상태 · 예산"); right models card with EXACT "모델 공급자", "NVIDIA → Cloudflare → Groq".
Connect .NET to public sources with label "수집"; connect Python to same public sources using a distinct thin routed line labelled "원문 조회". Connect .NET downward to the "업무 데이터" compartment. Connect Python downward to "agent_runtime" compartment. Connect Python to models card with label "모델 호출". Route edges in whitespace; keep all direction arrowheads obvious; if space is tight prioritize the two service cards and correct storage connections over decorative details.
Critical invariants: ONE PostgreSQL server, two logical storage roles, NOT two separate database services. .NET owns approvals and business records, Python reads public sources and uses models, LangGraph checkpoints only analysis. No direct AI-to-user approval, no automatic real-world external sending. Netlify serves web; API and AI are separate Render services. The diagram summarizes main connections; no need to show health pings or every endpoint.
```

### 배포 경계 보정 프롬프트

GitHub Actions가 Render 내부에 있는 것처럼 보이지 않도록 컨테이너 경계만 보정했습니다.

```text
Use case: precise-object-edit. Correct ONLY the Render hosting group boundary in this infographic. GitHub Actions does NOT run on Render. Keep the GitHub Actions card at its current position on the far left, but move the LEFT EDGE of the large pale teal Render container to the whitespace between GitHub Actions and the .NET card, so Render encloses ONLY .NET and Python services. The GitHub Actions card must be visibly outside the Render outlined background. Keep its arrow into .NET. Keep all other text, logos, arrows, positions, owl identity, colors and styling unchanged. Do not remove any connection. No other visual or content changes.
```

## 수집에서 승인까지

[생성 이미지](../images/review-workflow-3d.png) · [Mermaid 원본](review-workflow.mmd)

### 생성 프롬프트

```text
Use case: infographic-diagram. Create a NEW Korean technical infographic for LexWatch GitHub README, landscape 16:9, high resolution, polished cute 3D clay/ceramic style. Reference image 1 (existing before/after infographic) is STYLE, palette, character and logo identity reference only, NOT the layout or content to copy. Preserve the beige/brown owl with round glasses, navy lawyer suit and gold scales pin. Ice-blue/lavender/teal near-white background, rounded raised panels, gentle studio lighting, soft shadows. Crisp navy Korean sans-serif text laid flat, large enough at README width 830px; avoid dense tiny copy, decorative clutter and tangled arrows. Small owl integrated tastefully; objects and connections dominate. Technology marks are faithful flat decals; .NET purple square, Python blue/yellow snakes, PostgreSQL blue elephant, Next.js black N. When LangGraph is used, copy the CURRENT logo from reference: dark navy rounded square and four blue circular quarter-cut motifs, lowercase langgraph wordmark. Never use a parrot or chain-link logo. No audience labels such as recruiter, engineer, 채용담당자용, 실무진용. No benchmarks, unsupported metrics, legal accuracy claims, invented brands, watermark or extraneous copy.
Title EXACT: "수집부터 사람 승인까지". Subtitle EXACT: "AI가 초안을 준비하고, 사람이 근거를 확인합니다".
A highly readable left-to-right story diagram with FOUR large softly raised 3D panels connected by large blue arrows. Use matching 3D law books, magnifiers, documents, shields, approval stamp and inbox objects, one or two owl poses matching reference.
Panel 1 EXACT heading "1. 수집과 분류". Law book + magnifier. Two short stacked lines EXACT "공포된 법령 개정 수집" and "관련 그룹 분류 · 근거 검색".
Panel 2 EXACT heading "2. 초안과 자동 검사". Document + pencil and three small numbered shields. Three short lines EXACT "원문 조회 · 인용 검증", "근거를 인용한 초안", "인용 → 숫자·날짜 → 과잉해석". This last line means the three critic checks, NOT a guarantee of legal correctness.
Panel 3 EXACT heading "3. 사람 검토". Owl reading law with magnifying glass. EXACT lines "변호사 검토 · 수정 · 승인" and "추가 검토 시 파트너 최종 승인". In this panel or immediately beneath it, a subtle short caption EXACT "승인 직전 1·2단 재검사".
Panel 4 EXACT heading "4. 데모 알림함". Friendly inbox with approved paper and small confirmation check. EXACT line "최종 승인 후에만 생성".
Below panel 2, a clearly distinct muted-coral branch downward from the analysis part to a smaller card with EXACT "근거 부족" and "초안 작성 보류". This branch stops there and never goes directly to the inbox.
Below panel 3, a small muted neutral branch labelled EXACT "반려" leading to a small card EXACT "사유와 기록 보존". No arrow from rejected card to inbox.
Main arrows from panel1 to2, panel2 to3, panel3 to4. The last arrow is labelled EXACT "최종 승인". Conditional partner review is stated in panel3; do not imply every item requires partner approval. Do not imply a document bypasses human review when automatic checks pass.
Bottom slim shared band with .NET and Python logos and EXACT ".NET: 업무 상태와 승인   |   Python: 분석과 모델 검사". Separate small bottom caption EXACT "공개 데이터 기반 데모 · 외부 실제 발송 없음".
Constraints: This is a simplified primary workflow, not every technical branch. Do not invent a legal accuracy score. AI cannot approve. All items reach inbox only after required final human approval. Existing review snapshots and law versions are distinct from requerying live law. Do not add audience descriptors.
```

## 분석 에이전트 실행 구조

[생성 이미지](../images/analysis-runtime-3d.png) · [Mermaid 원본](analysis-runtime.mmd)

### 생성 프롬프트

```text
Use case: infographic-diagram. Create a NEW Korean technical infographic for LexWatch GitHub README, landscape 16:9, high resolution, polished cute 3D clay/ceramic style. Reference image 1 (existing before/after infographic) is STYLE, palette, character and logo identity reference only, NOT the layout or content to copy. Preserve the beige/brown owl with round glasses, navy lawyer suit and gold scales pin. Ice-blue/lavender/teal near-white background, rounded raised panels, gentle studio lighting, soft shadows. Crisp navy Korean sans-serif text laid flat, large enough at README width 830px; avoid dense tiny copy, decorative clutter and tangled arrows. Small owl integrated tastefully; objects and connections dominate. Technology marks are faithful flat decals; .NET purple square, Python blue/yellow snakes, PostgreSQL blue elephant, Next.js black N. When LangGraph is used, copy the CURRENT logo from reference: dark navy rounded square and four blue circular quarter-cut motifs, lowercase langgraph wordmark. Never use a parrot or chain-link logo. No audience labels such as recruiter, engineer, 채용담당자용, 실무진용. No benchmarks, unsupported metrics, legal accuracy claims, invented brands, watermark or extraneous copy.
Title EXACT: "분석 에이전트 실행 구조". Subtitle EXACT: "조회와 검증은 AI 분석 안에서, 최종 저장은 업무 API에서".
A clean technical diagram with cute 3D document and magnifier props. Top input strip bears .NET logo and EXACT ".NET · 분석 ID와 입력 고정". A small side chip EXACT "legacy: 기본 설정 / 롤백" is visually separate and has no checkpoint attachment.
A large central rounded frame headed with Python logo, current LangGraph logo, EXACT "Python · LangGraph 운영 분석".
Inside central frame four large node cards: left side "decide" with Korean "다음 행동 판단"; second "tool" with Korean "읽기 전용 원문 조회"; right side "verify" with Korean "인용 · 실제 구절 대조"; lower right "repair" with Korean "보완 최대 1회".
Connections MUST be clear: decide → tool labelled "추가 조회"; tool → decide labelled "조회 결과"; decide → verify labelled "초안 후보"; verify → repair labelled "수정 가능한 오류"; repair → verify labelled "다시 검증". Use arrows in whitespace, never through text. Curved return arrows visually separated from forward arrows.
A PostgreSQL checkpoint cylinder sits under or within lower left of central frame with official elephant logo, wordmark "PostgreSQL" and EXACT "완료 노드 체크포인트". A dotted storage connector from the four-node flow to database indicates saving completed state, NOT another model decision step. A dotted resume connector from database to the graph boundary labelled EXACT "저장된 완료 지점부터 재개"; do not hardwire all resumes to decide: execution resumes at the next pending node.
Below the central frame two small result chips "검증 통과: 초안 반환" and "근거 부족: 보류 사유 반환", then both lead to one bottom .NET strip EXACT ".NET · 실행 소유권 확인 후 결과 저장". The top .NET input strip points into central graph. For the separate legacy chip, simply indicate an optional rollback path to the same .NET result strip, without implying use of checkpoints.
Bottom small note EXACT "같은 분석 ID · 고정 입력으로 재개". Keep this short and readable, no tiny extra policy text.
Technical invariants: PostgreSQL persists COMPLETED nodes. The save-before-crash boundary matters; never claim external calls exactly once. Input freezing, execution ownership, locks and cumulative budgets are custom integration, not automatic LangGraph features. verify is internal source/citation verification; downstream three-tier critic is separate and need not be depicted here. No chatbot persistence, no multi-agent team, no replacement of .NET approval flow.
```

### 재개 연결 보정 프롬프트

재개 위치가 특정 노드로 고정된 것처럼 보이지 않도록 재개 설명에서 보완 노드로 향하는 연결을 제거했습니다.

```text
Use case: precise-object-edit. Make ONE targeted correction to the BLUE DOTTED resume connection at the bottom of the central LangGraph panel. It currently runs from the PostgreSQL database to the caption "저장된 완료 지점부터 재개", then continues right and turns upward with an arrow pointing directly to repair. This incorrectly implies all resumes go to repair. REMOVE only the entire blue dotted segment AFTER that caption, including the upward arrow below repair. KEEP the left blue dotted arrow from PostgreSQL to the caption, ending at the caption. The caption then illustrates resume in general, and MUST NOT connect to a specific node. Keep the GREEN DOTTED checkpoint save connections from all four nodes to PostgreSQL exactly unchanged. Keep every other solid arrow, label, logo, owl, geometry, color, heading, and other text unchanged. No other changes.
```
