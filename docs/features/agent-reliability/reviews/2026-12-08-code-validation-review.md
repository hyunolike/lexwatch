### Spec Compliance

- ❌ Issues found. The shared citation gate can reject an acquired original because a discovery record arrived first. The verifier can also approve an unversioned passage under another record’s MST or raise an exception instead of returning uncertain. validation.py:39.
- ⚠️ Cannot verify from this diff: graph-wide budgets, checkpoint limits/contents, AnalysisInfo.SupportCheck and backend population of chat law belong to later tasks. Generated client exposes the optional field.

### Strengths

Legacy entry/keyless path retained; repeated invalid citations hold with evidence. Chat correction shares the deadline and MST is verified at HTTP boundary. Verifier requires stable zero-based coverage and a quote in one cited passage. Branch article normalization has regression coverage.

### Issues

#### Critical

None.

#### Important

1. **An uncitable acquisition can permanently shadow an original.** The index keeps the first record when either duplicate fails citation eligibility. A discovery record followed by a valid original therefore remains uncitable, while reversing the input order succeeds. Prefer the valid original in either order, preserve identity conflicts, and test discovery-first and empty-first acquisition through the gate. validation.py:32.
2. **A quote can inherit the wrong version.** When the primary record has an MST, merging an unversioned legacy record appends its text while retaining the primary MST. The verifier then accepts any merged passage as proof from that version. A focused probe returned supported for a quote found only in the unversioned record. Keep version eligibility at the passage level or exclude passages whose provenance cannot verify the version. Add a regression for this exact ordering. validation.py:39; evidence.py:56; validation.py:211.
3. **Legacy analysis can publish a citation whose new supporting text never reaches storage.** The loop now presents newly acquired text under an existing canonical ID and returns the merged record in new_evidence. The unchanged .NET persistence caller skips existing raw IDs and writes only Body for new rows. A memo can consequently cite text the reviewer and critic cannot retrieve. Preserve the legacy evidence contract or persist the cited passage under the emitted ID before accepting the memo. loop.py:207,272; AnalyzeStep.cs:48.
4. **Invalid model citations can crash verification.** The fallback concatenates unconstrained citation strings into SupportCheck.reason, which has a 1,000-character maximum. A single 1,001-character unknown ID reproduced a Pydantic ValidationError. Use bounded diagnostics and regress both one long citation and many short invalid ones. validation.py:89,158; models.py:15.

#### Minor

- Duplicate text can discard a later truncation marker because the flag is propagated only when merging changes passages. Focused probe reproduced it. Preserve truncation when coalescing duplicate acquisitions whose completeness is unresolved. validation.py:42.
- Branch-ID normalizer accepts malformed 제10조조. Match canonical spelling and supported legacy aliases. evidence.py:23.

### Assessment

Task quality: Needs fixes. Focused read-only probe reproduced order-dependent eligibility, version misattribution and verifier exception. Unchanged .NET caller confirms persistence mismatch. Reviewer did not rerun reported suites.
