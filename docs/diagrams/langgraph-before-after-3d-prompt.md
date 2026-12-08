# LangGraph 도입 전후 3D 비교 이미지

README에서 채용담당자는 복구 방식의 변화를 먼저 보고, 실무진은 아래 비교표와 기술 흐름도로 구현 범위를 확인하도록 만든 개요 그림입니다. 내장 `image_gen` 도구로 생성했으며, 원본 결과를 별도 합성 없이 저장합니다.

- 이미지: [3D 비교 그림](../images/langgraph-before-after-3d.png)
- 기술 흐름도: [SVG](langgraph-before-after.svg) / [Mermaid](langgraph-before-after.mmd)
- 스타일 참고: [기존 구조 그림](../images/architecture.webp)
- 캐릭터 참고: [LexWatch 부엉이](../../web/public/mascot/lex-master.webp)
- LangGraph 로고 참고: [공식 저장소의 light 로고](https://github.com/langchain-ai/langgraph/blob/main/.github/images/logo-light.svg), [공식 브랜드 자산 안내](https://www.langchain.com/brand-assets)

그림은 검증 도중 중단되는 상황을 단순화했습니다. 저장 완료된 노드는 재사용하지만 체크포인트 저장 전 종료된 외부 호출은 반복될 수 있습니다. 입력 고정과 누적 예산은 별도로 구현한 기능입니다. 법률 정확도나 처리 속도의 개선을 주장하는 그림은 아닙니다.

## 생성 프롬프트

```text
Use case: infographic-diagram
Asset type: Korean GitHub README portfolio infographic for LexWatch. Audience: recruiters first, software engineers second.
Primary request: Create a NEW polished, cute 3D before/after comparison of adopting LangGraph. Landscape 16:9 composition, high resolution, premium editorial quality. Communicate one truthful benefit immediately: when Python analysis stops, previously completed nodes can be reused from PostgreSQL checkpoints.
Input images: Image 1 (owl mascot) is a character identity reference only: preserve the cute beige/brown owl, round glasses, navy lawyer suit, white shirt, tiny gold scales pin. Image 2 (architecture illustration) is palette and visual finish reference only, NOT content/layout to copy. Image 3 is the current OFFICIAL LangGraph logo reference: navy rounded square with four light-blue circular quarter-cut motifs and lowercase langgraph wordmark. Reproduce this current mark faithfully; do not substitute a parrot or the LangChain chain logo.
Style: softly rounded clay/ceramic 3D objects, isometric platforms, gentle studio lighting and grounded soft shadows; refined and professional, cute without childish clutter. Background near white with subtle ice-blue and lavender tint. Large crisp Korean sans-serif typography laid flat on the image, not warped onto angled surfaces. Navy high-contrast text. Left accents muted coral and lavender, right accents teal and blue. Generous negative space.
Composition: big title across top, small LexWatch wordmark at top left. Two equally weighted rounded panels, clear central gutter. Left panel BEFORE, right panel AFTER. A slim shared .NET responsibility band across the bottom. The owl appears once on each side, same character, modest size so workflow dominates: left owl concerned, right owl calmly holding a saved document.
Top main title EXACT: "중단돼도, 이어서 분석합니다"
Small subtitle EXACT: "LexWatch · LangGraph 도입 전후"
Left heading EXACT: "도입 전"
Left prominent summary EXACT: "분석을 처음부터 다시 시작"
Left technology badge: recognizable official blue/yellow Python two-snakes logo with text "Python".
Left workflow: three LARGE friendly 3D cards arranged clearly in reading order with arrows: "원문 조회" → "초안 작성" → "검증". A coral interruption/stop marker at verification with short text "프로세스 중단". Show one large coral return arrow from interruption back to FIRST card, labeled "재시도". Completed intermediate work existed in memory only. Short lower caption EXACT: "중간 상태는 요청 메모리에만"
Right heading EXACT: "도입 후"
Right prominent summary EXACT: "저장된 완료 지점부터 재개"
Right technology badges: Python logo + current official LangGraph logo from image 3, readable wordmarks "Python" and "langgraph".
Right workflow: same three cards and order "원문 조회" → "초안 작성" → "검증". First two cards have small green completion checks. Show a restrained interruption marker at verification, then a distinct teal resume arrow to the verification card itself, labeled "재개", not back to the first card. Beneath the first two cards, a friendly 3D database cylinder with the recognizable official blue PostgreSQL elephant logo and wordmark "PostgreSQL". Clear short downward connectors from completed cards to storage and a teal connector back to verification to visually express saved-state reuse. Database caption EXACT: "완료 노드 체크포인트 저장". Lower caption EXACT: "같은 분석 ID · 고정 입력으로 재개"
Shared bottom band: official purple .NET square logo with ".NET", followed by EXACT text "업무 단계 재시도 → 초안 저장 → 사람 승인". This band spans both panels and clearly means .NET manages business workflow in both versions. The .NET approval step is owned by .NET, not LangGraph.
Use only the specified text and technology wordmarks, no invented data. Make main headings readable at README width ~830px. Avoid extra tiny annotations. Logos as faithful flat decals on rounded 3D badge cards, not distorted toys.
Technical constraints: This is a conceptual recovery illustration, not a benchmark. Do NOT claim improved legal accuracy, faster speed, 100% correctness, exactly-once external calls, all tasks stored, .NET replaced, chat memory, or multi-agent operation. No numeric performance claims, no unrelated brands, no watermark. Make directional arrows unambiguous and labels correctly spelled in Korean.
```
