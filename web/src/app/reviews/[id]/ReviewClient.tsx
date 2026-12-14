"use client";
import Link from "next/link";
import { useState } from "react";
import { ArrowLeft } from "lucide-react";
import {
  apiFetch,
  decisionActions,
  submitDecision,
  type ApiError,
  type DecisionFinding,
  type DecisionKind,
  type EditedSentence,
  type ReviewDetail,
} from "@/lib/api";
import { REPLAY_NOTE } from "@/lib/labels";
import { reviewAttention } from "@/lib/reviewPresentation";
import { DraftEditor } from "@/components/DraftEditor";
import { AiTrail } from "@/components/AiTrail";
import { AiLabel } from "@/components/ds/AiLabel";
import { aiExplain, findStage, isAiProvider } from "@/lib/aiTrail";
import { ReviewChat } from "@/components/ReviewChat";
import { suggestQuestions } from "@/lib/reviewChat";
import { SourceLabel, StatusLozenge } from "@/components/ds/badges";
import { Callout } from "@/components/ds/Callout";
import { SplitPane } from "@/components/ds/SplitPane";
import { EvidencePanel } from "./EvidencePanel";
import { SPLIT_QUERY, useMediaQuery } from "@/lib/useMediaQuery";
import { useShortcuts } from "@/components/Shortcuts";
import { cycle } from "@/lib/shortcuts";
import { CARD, SummaryList } from "@/components/ds/layout";
import { Button } from "@/components/ui/Button";
import { ConfirmDialog } from "@/components/ui/ConfirmDialog";
import { useRole } from "@/components/RoleSwitch";
import { WakeGate } from "@/components/WakeGate";
import { guideStore } from "@/lib/guideStore";
import { ReviewSkeleton } from "@/components/ds/Skeleton";

type Notice = { tone: "warning" | "danger"; text: string; conflict?: boolean } | null;

function Detail({ review, reload }: { review: ReviewDetail; reload: () => void }) {
  const role = useRole();
  const draft = review.draft;
  // AI 라벨(ai-footprints AF-06~08): 초안은 분석 단계, 판정은 크리틱 3단의 공급자를 쓴다.
  const analyze = findStage(review.aiTrail?.stages, "analyze");
  const judge = findStage(review.aiTrail?.stages, "critic_judge");
  const trailEdited = !!findStage(review.aiTrail?.stages, "decision")?.detail.edited;
  const initial = () => draft?.sentences.map((s) => ({ sentence: s.sentence, citations: s.citations })) ?? [];
  const [editing, setEditing] = useState(false);
  const [edited, setEdited] = useState<EditedSentence[]>(initial);
  const [rejecting, setRejecting] = useState(false);
  const [comment, setComment] = useState("");
  const [notice, setNotice] = useState<Notice>(null);
  const [busy, setBusy] = useState(false);
  // 승인 직전 재검사가 돌려준 적발. 변호사가 확인하면 이 수를 보내 승인한다.
  const [pending, setPending] = useState<DecisionFinding[] | null>(null);

  const actions = decisionActions(role, review.status, draft != null);
  const attention = reviewAttention(draft);
  const shownFindings = draft?.sentences.reduce((n, s) => n + s.findings.length, 0) ?? 0;
  const kinds =
    review.isReplay && !review.providerKinds.includes("replay") ? [...review.providerKinds, "replay" as const] : review.providerKinds;

  const [returning, setReturning] = useState(false);
  // 분할 화면(DS2-07): 고른 문장과 근거. 1280px 미만에서는 고르지 않고 칩이 팝오버로 열린다.
  const split = useMediaQuery(SPLIT_QUERY);
  const [sentence, setSentence] = useState<number | null>(null);
  const [evidenceId, setEvidenceId] = useState<string | null>(null);
  const allCited = [...new Set(draft?.sentences.flatMap((s) => s.citations) ?? [])];
  const selectSentence = (i: number, id?: string) => {
    setSentence(i);
    setEvidenceId(id ?? null);
  };

  // 단축키(DS2-09): 보이는 버튼을 그대로 누른다. 버튼이 없거나 비활성이면(역할, 상태, 처리 중) 아무 일도 하지 않는다.
  // 재검사 적발이 남아 확인이 필요하면 a는 동작하지 않는다(확인 버튼을 직접 눌러야 한다).
  const press = (name: string) => () =>
    document.querySelector<HTMLButtonElement>(`[data-shortcut="${name}"]:not(:disabled)`)?.click();
  const flagged = draft?.sentences.flatMap((s, i) => (s.findings.length > 0 ? [i] : [])) ?? [];
  const moveFlag = (dir: 1 | -1) => () => {
    const pool = flagged.length > 0 ? flagged : (draft?.sentences.map((_, i) => i) ?? []);
    const next = cycle(pool, sentence, dir);
    if (next === null) return;
    setSentence(next);
    setEvidenceId(null);
    const el = document.getElementById(`draft-sentence-${next + 1}`);
    el?.focus({ preventScroll: true });
    el?.scrollIntoView({ block: "center", behavior: "smooth" });
  };
  useShortcuts({
    approve: pending ? undefined : press("approve"),
    edit: press("edit"),
    reject: press("reject"),
    nextFlag: moveFlag(1),
    prevFlag: moveFlag(-1),
  });

  async function decide(kind: DecisionKind, acknowledgedFindingCount?: number) {
    setBusy(true);
    setNotice(null);
    const out = await submitDecision(review.id, kind, review.version, {
      editedSentences: editing ? edited : undefined,
      comment,
      acknowledgedFindingCount,
    });
    setBusy(false);
    if (out.kind === "findings") return setPending(out.findings);
    if (out.kind === "waking") return setNotice({ tone: "warning", text: "서버를 깨우는 중이에요. 잠시 뒤에 다시 눌러 주세요." });
    if (out.kind === "conflict") return setNotice({ tone: "danger", text: "다른 사람이 먼저 결정했어요.", conflict: true });
    if (out.kind === "error") return setNotice({ tone: "danger", text: out.message });
    if (kind === "approve") guideStore.markStep("approve"); // 처음 방문 안내 2단계(FG-04)
    reload();
  }

  return (
    // 1280px 이상에서는 작업 폭(70rem)을 벗어나 두 칸을 넉넉히 둔다(design.md 3.4).
    <div className="space-y-5 xl:relative xl:left-1/2 xl:w-[min(96rem,calc(100vw-3rem))] xl:-translate-x-1/2">
      <Link href="/" className="inline-flex items-center gap-1 rounded-md text-label text-ink-muted hover:text-ink">
        <ArrowLeft aria-hidden className="size-4" /> 승인 대기함
      </Link>

      <header className="space-y-3">
        <div className="flex flex-wrap items-center gap-2">
          <h1 className="font-serif text-title-lg break-words text-ink">{review.lawName}</h1>
          <StatusLozenge domain="review" value={review.status} />
          {kinds.map((k) => (
            <SourceLabel key={k} kind={k} />
          ))}
        </div>
        {review.isReplay && <Callout tone="info">{REPLAY_NOTE}</Callout>}
        {["Approved", "Notified"].includes(review.status) && <div className="flex flex-wrap gap-4 text-label">
          <Link href={`/response-tasks?reviewId=${review.id}`} className="underline underline-offset-4">이 검토의 대응 업무</Link>
          {role !== "admin" && <Link href={`/response-tasks?reviewId=${review.id}&create=1`} className="underline underline-offset-4">대응 업무 만들기</Link>}
        </div>}
      </header>

      {attention.hasDraft && (
        <Callout
          tone={attention.flaggedSentences > 0 ? "warning" : "info"}
          title={attention.flaggedSentences > 0 ? `확인할 문장 ${attention.flaggedSentences}개가 있어요` : "자동 검사에서 발견된 문제가 없어요"}
        >
          <div className="mt-1 flex flex-wrap items-center justify-between gap-3">
            <p className="text-label text-ink-muted">
              {editing
                ? "수정 전 초안의 검사 결과예요. 수정한 문장과 근거를 다시 확인해 주세요."
                : "자동 검사 통과는 내용이 맞다는 뜻이 아니에요. 승인하기 전에 초안의 문장과 인용 근거를 직접 대조해 주세요."}
            </p>
            {attention.firstFlaggedIndex !== null && (
              <a href={`#draft-sentence-${attention.firstFlaggedIndex + 1}`} className="rounded-sm text-label font-semibold text-ink underline underline-offset-4">
                첫 확인 문장 보기
              </a>
            )}
          </div>
        </Callout>
      )}

      {review.aiTrail && review.aiTrail.stages.length > 0 && <AiTrail stages={review.aiTrail.stages} />}

      {review.status === "AwaitingPartner" && <PartnerPanel review={review} />}

      {notice && (
        <Callout tone={notice.tone} live>
          <span className="flex flex-wrap items-center gap-3">
            {notice.text}
            {notice.conflict && (
              <Button size="sm" onClick={() => { setNotice(null); reload(); }}>
                새로고침
              </Button>
            )}
          </span>
        </Callout>
      )}

      <SplitPane
        label="초안과 근거 폭"
        left={
        <section aria-labelledby="draft" className="mx-auto max-w-reading space-y-3 xl:mx-0 xl:max-w-none">
          <div className="flex flex-wrap items-center gap-2">
            <h2 id="draft" className="text-title-md text-ink">영향 검토 초안</h2>
            {draft && isAiProvider(analyze?.providerKind) && (
              <AiLabel
                text={trailEdited ? "AI 초안, 변호사 수정" : "AI 초안"}
                explain={aiExplain("draft", {
                  providerKind: analyze?.providerKind ?? null,
                  providerName: analyze?.providerName,
                  sent: analyze?.detail.sent,
                  edited: trailEdited,
                })}
              />
            )}
          </div>
          {draft ? (
            <DraftEditor
              judgeExplain={
                isAiProvider(judge?.providerKind)
                  ? aiExplain("judge", { providerKind: judge?.providerKind ?? null, providerName: judge?.providerName, findings: judge?.detail.findings })
                  : undefined
              }
              draft={draft}
              stages={review.aiTrail?.stages}
              evidence={review.evidence}
              selected={sentence}
              onSelect={split ? selectSentence : undefined}
              editing={editing}
              edited={edited}
              onChange={(next) => {
                setEdited(next);
                setPending(null); // 문장을 다시 고치면 이전 재검사 결과는 맞지 않는다
              }}
            />
          ) : (
            <Callout tone="warning">아직 초안이 없어요. 근거가 부족하면 사유를 적어 반려할 수 있어요.</Callout>
          )}
        </section>
        }
        right={
          <EvidencePanel
            sentence={split ? sentence : null}
            cited={sentence !== null && draft ? draft.sentences[sentence]?.citations ?? [] : []}
            allCited={allCited}
            selected={split ? evidenceId : null}
            onSelect={(id) => setEvidenceId(id)}
            evidence={review.evidence}
            oldNew={review.oldNew}
          />
        }
      />

      <details className={`${CARD} p-4`}>
        <summary className="w-fit cursor-pointer rounded-sm text-label font-medium text-ink-muted">법령과 초안 정보</summary>
        <div className="mt-4">
          <SummaryList
            rows={[
              { term: "실무그룹", value: review.groupName },
              { term: "공포일", value: review.isReplay ? "재현 예시" : review.promulgationDate },
              { term: "초안", value: draft ? `v${draft.version} · ${draft.createdBy === "agent" ? "에이전트 작성" : draft.createdBy}` : "없음" },
              { term: "근거", value: `${review.evidence.length}건` },
            ]}
          />
        </div>
      </details>

      {actions.reject && (
        <section aria-label="결정" className={`${CARD} sticky bottom-4 z-20 space-y-3 p-4 shadow-pop`}>
          {actions.approve && pending && (
            <Callout tone="danger" live title={`자동 검사가 확인할 적발 ${pending.length}건을 찾았어요`}>
              <div className="mt-2 space-y-3">
                <p className="text-label text-ink-muted">
                  {editing ? "수정한 문장을 다시 검사한 결과예요." : "승인하기 직전에 다시 검사한 결과예요."} 문장과 근거를 확인한 뒤 고치거나, 그대로 승인할 수 있어요.
                </p>
                <ul className="max-h-40 space-y-1 overflow-y-auto text-label text-ink">
                  {pending.map((f, i) => (
                    <li key={i}>
                      <a href={`#draft-sentence-${f.sentenceIndex + 1}`} className="font-semibold underline underline-offset-4">
                        문장 {f.sentenceIndex + 1}
                      </a>{" "}
                      · 검사 {f.tier}단 · {f.message}
                    </li>
                  ))}
                </ul>
                <ConfirmDialog
                  trigger={<Button variant="danger" disabled={busy}>적발 {pending.length}건을 확인했고 그대로 승인</Button>}
                  title="적발이 남은 채로 승인할까요?"
                  description={`확인한 적발 ${pending.length}건이 승인 기록에 남아요. 적발이 남은 초안이라 파트너가 최종 승인해야 ${review.groupName} 그룹 알림함으로 발송돼요.`}
                  confirmLabel="확인했고 승인"
                  onConfirm={() => decide("approve", pending.length)}
                />
              </div>
            </Callout>
          )}
          <div className="flex flex-wrap items-center gap-2">
            {actions.approve && !editing && (
              <ConfirmDialog
                trigger={<Button data-shortcut="approve" variant="primary" disabled={busy}>승인</Button>}
                title={shownFindings > 0 ? `확인이 필요한 문장 ${attention.flaggedSentences}개가 남아 있어요` : "승인할까요?"}
                description={
                  shownFindings > 0
                    ? `자동 검사 적발 ${shownFindings}건을 확인했다면 승인해 주세요. 확인한 적발 수가 승인 기록에 남고, 파트너가 최종 승인하면 ${review.groupName} 그룹 알림함으로 발송돼요.`
                    : `${review.groupName} 그룹 알림함으로 안내문이 발송돼요. 발송 뒤에는 되돌릴 수 없어요.`
                }
                confirmLabel={shownFindings > 0 ? `적발 ${shownFindings}건 확인하고 승인` : "승인하고 알림 보내기"}
                onConfirm={() => decide("approve", shownFindings > 0 ? shownFindings : undefined)}
              />
            )}
            {actions.edit && editing && (
              <ConfirmDialog
                trigger={<Button data-shortcut="approve" variant="primary" disabled={busy}>수정 후 승인</Button>}
                title="수정한 내용으로 승인할까요?"
                description={`수정 전과 후가 함께 기록되고, ${review.groupName} 그룹 알림함으로 안내문이 발송돼요.`}
                confirmLabel="수정 내용으로 승인"
                onConfirm={() => decide("approve")}
              />
            )}
            {actions.edit && (
              <Button
                data-shortcut="edit"
                disabled={busy}
                onClick={() => {
                  setPending(null);
                  if (editing) setEdited(initial());
                  setEditing((e) => !e);
                }}
              >
                {editing ? "수정 취소" : "수정"}
              </Button>
            )}
            <Button data-shortcut="reject" variant="danger-ghost" disabled={busy} aria-expanded={rejecting} onClick={() => setRejecting((r) => !r)}>
              반려
            </Button>
          </div>
          {rejecting && (
            <div className="space-y-2">
              <label htmlFor="reject-reason" className="text-label text-ink">
                반려 사유 <span className="text-danger">(필수)</span>
              </label>
              <textarea
                id="reject-reason"
                autoFocus
                value={comment}
                onChange={(e) => setComment(e.target.value)}
                rows={2}
                className="w-full rounded-md border border-line-strong bg-surface p-2 text-ui text-ink"
              />
              <Button variant="danger" loading={busy} disabled={!comment.trim()} onClick={() => decide("reject")}>
                반려 확정
              </Button>
            </div>
          )}
        </section>
      )}
      {(actions.confirm || actions.return) && (
        <section aria-label="파트너 결정" className={`${CARD} sticky bottom-4 z-20 space-y-3 p-4 shadow-pop`}>
          <div className="flex flex-wrap items-center gap-2">
            <ConfirmDialog
              trigger={<Button data-shortcut="approve" variant="primary" disabled={busy}>최종 승인</Button>}
              title="최종 승인할까요?"
              description={`변호사가 확인한 적발을 검토했다면 최종 승인해 주세요. ${review.groupName} 그룹 알림함으로 안내문이 발송되고, 발송 뒤에는 되돌릴 수 없어요.`}
              confirmLabel="최종 승인하고 알림 보내기"
              onConfirm={() => decide("confirm")}
            />
            <Button data-shortcut="reject" variant="danger-ghost" disabled={busy} aria-expanded={returning} onClick={() => setReturning((r) => !r)}>
              돌려보내기
            </Button>
          </div>
          {returning && (
            <div className="space-y-2">
              <label htmlFor="return-reason" className="text-label text-ink">
                돌려보내는 사유 <span className="text-danger">(필수)</span>
              </label>
              <textarea
                id="return-reason"
                autoFocus
                value={comment}
                onChange={(e) => setComment(e.target.value)}
                rows={2}
                className="w-full rounded-md border border-line-strong bg-surface p-2 text-ui text-ink"
              />
              <p className="text-caption text-ink-subtle">변호사가 다시 고치거나 반려해요. 다시 승인해도 파트너를 한 번 더 거쳐요.</p>
              <Button variant="danger" loading={busy} disabled={!comment.trim()} onClick={() => decide("return")}>
                돌려보내기 확정
              </Button>
            </div>
          )}
        </section>
      )}
      {role === "admin" && (
        <Callout tone="info">관리자는 결과를 볼 수만 있어요. 승인은 변호사로 보기, 최종 승인은 파트너로 보기에서 할 수 있어요.</Callout>
      )}
      {role === "partner" && (review.status === "WaitingApproval" || review.status === "NeedsReview") && (
        <Callout tone="info">파트너는 변호사가 적발을 확인하고 승인한 초안만 최종 승인해요. 이 초안은 변호사 결정을 기다리고 있어요.</Callout>
      )}

      {role === "lawyer" && (
        <ReviewChat
          reviewId={review.id}
          evidence={review.evidence}
          suggestions={suggestQuestions({
            flaggedSentences: attention.flaggedSentences,
            firstArticle: review.oldNew[0]?.articleNo ?? null,
            hasDraft: draft != null,
          })}
          // 분할 화면에서는 답의 인용이 근거 패널을 바꾼다(review-chat-ux RC-04). 좁은 화면은 칩 팝오버.
          onCitation={
            split
              ? (id) => {
                  setSentence(null);
                  setEvidenceId(id);
                  document.getElementById("evidence-panel")?.scrollIntoView({ block: "start", behavior: "smooth" });
                }
              : undefined
          }
          selectedEvidence={split ? evidenceId : null}
        />
      )}
    </div>
  );
}

const KST = new Intl.DateTimeFormat("ko-KR", {
  timeZone: "Asia/Seoul",
  month: "long",
  day: "numeric",
  hour: "2-digit",
  minute: "2-digit",
});

/** 파트너 최종 승인 대기 안내(GV-11). 변호사가 승인 때 확인한 적발을 그대로 보여 준다. */
function PartnerPanel({ review }: { review: ReviewDetail }) {
  const a = review.lawyerApproval;
  return (
    <Callout tone="warning" title="파트너 최종 승인을 기다려요">
      <div className="mt-1 space-y-2 text-label text-ink-muted">
        <p>
          {a ? `변호사가 ${KST.format(new Date(a.decidedAt))}에 자동 검사 적발 ${a.acknowledgedFindingCount}건을 확인하고 승인했어요. ` : ""}
          적발이 남은 초안은 두 번째 사람이 한 번 더 봐야 알림이 나가요.
        </p>
        {a && a.findings.length > 0 && (
          <ul className="space-y-1 text-ink">
            {a.findings.map((f, i) => (
              <li key={i}>
                <a href={`#draft-sentence-${f.sentenceIndex + 1}`} className="font-semibold underline underline-offset-4">
                  문장 {f.sentenceIndex + 1}
                </a>{" "}
                · 검사 {f.tier}단 · {f.message}
              </li>
            ))}
          </ul>
        )}
      </div>
    </Callout>
  );
}

export function ReviewClient({ id }: { id: string }) {
  const role = useRole();
  return (
    <WakeGate<ReviewDetail | ApiError> key={`${id}-${role}`} label="초안" fallback={<ReviewSkeleton />} load={() => apiFetch<ReviewDetail | ApiError>(`/api/reviews/${id}`)}>
      {(res, reload) =>
        res.status === 200 ? (
          <Detail
            key={(res.data as ReviewDetail).version + (res.data as ReviewDetail).status}
            review={res.data as ReviewDetail}
            reload={reload}
          />
        ) : (
          <Callout tone="danger">검토를 불러오지 못했어요.</Callout>
        )
      }
    </WakeGate>
  );
}
