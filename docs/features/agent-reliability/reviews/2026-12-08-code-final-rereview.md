**I5. Question-relevant supplemental passage in the actual chat prompt — ADDRESSED.** At `124b9c7`, chat supplies the current question and the separate draft sentences citing each ID (`ai/app/review_chat.py:79`). The renderer ranks source windows by question matches, then draft matches. It can include two separated excerpts and budgets both excerpts and the gap marker against the same limit (`ai/app/agent/context.py:23`, `ai/app/agent/context.py:30`, `ai/app/agent/context.py:59`). The committed regression checks the source block received by the provider in both draft orders (`ai/tests/test_review_chat.py:307`, `ai/tests/test_review_chat.py:328`).

**Independent replay of the original finding.** I repeated the original local scripted-provider probe in both draft orders. The primary source was `"신고 절차 본문. " * 290`. The supplemental source was the general draft line, a newline, `"일반적인 신청 절차를 정한다. " * 90`, a newline and the special rule with its deadline at offset 1,547. The question was “개정안의 육아휴직 신고 특별기한은 며칠인가요?” In both orders the actual provider source block contained “일반 신고는 서면으로 한다.” and “육아휴직 신고에는 특별기한을 둔다. 특별기한은 접수일부터 73일이다.” The displayed item text measured exactly 800 characters in each case. Each answer took one scripted call, cited `prec:1` and returned `refused=False`.

**Amendment checks.** The recorded strengthened regression went from two failures to two passes. The controller recorded 270 passing Python tests including 28 PostgreSQL tests, and the rebuilt AI image passed the offline keyless smoke. I independently matched the current app-tree hash to the refreshed evaluation artifact and counted 40/40 scripted cases and 60 calls. The artifact identifies the modified runtime based on `557a760` with a null code SHA (`eval/results/agent_contract_v2_2026-12-08.json:6`).

**New breakage in 557a760..124b9c7.** None identified.

**Out-of-scope observations.** None added.

**Final scoped verdict — all 12 original findings addressed.** The prior eleven dispositions stand. I5 is closed and the amendment has no new Critical or Important finding. Live-model legal quality and production activation remain unmeasured.
