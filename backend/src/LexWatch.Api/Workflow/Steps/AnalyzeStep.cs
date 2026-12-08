using System.Text.Json;
using System.Text.Json.Nodes;
using LexWatch.Api.Ai;
using LexWatch.Api.Data;
using LexWatch.Api.Retrieval;
using LexWatch.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using EvidenceRow = LexWatch.Api.Data.Entities.Evidence;

namespace LexWatch.Api.Workflow.Steps;

/// <summary>
/// 그룹별 영향 분석 에이전트를 부르고 도구 호출·새 근거·초안 v(n+1)을 저장한다.
/// 분석에는 근거 전체 대신 변경 조문(최대 12)과 조문 검색 상위 8건을 보낸다(hybrid-rag RAG-04).
/// </summary>
public class AnalyzeStep(AiGateway ai, TimeProvider time, SearchMode mode = SearchMode.Hybrid) : IStepHandler
{
    public const int MaxOldNew = 12;
    public const int SearchCount = 8;
    public static readonly TimeSpan QueryEmbedTimeout = TimeSpan.FromSeconds(10);

    public string Step => "analyze";

    public async Task<StepResult> ExecuteAsync(StepContext ctx, CancellationToken ct)
    {
        var db = ctx.Db;
        if (ctx.Step.GroupReviewId is not { } groupId)
            return new StepResult.Failed("NO_GROUP_REVIEW", "analyze 단계에 그룹 검토 ID가 없다");
        var owner = db.StepRuns.AsNoTracking().Where(s => s.Id == ctx.Step.Id &&
            s.Status == StepStatus.Running && s.Attempt == ctx.Step.Attempt);
        var owned = await owner.Select(s => new { s.InputJson }).SingleOrDefaultAsync(ct);
        if (owned == null) return LostOwnership();

        Snapshot snapshot;
        if (owned.InputJson != null)
            snapshot = JsonSerializer.Deserialize<Snapshot>(owned.InputJson, AiMapping.Json)!;
        else
        {
            var review = await db.GroupReviews.AsNoTracking().SingleAsync(g => g.Id == groupId, ct);
            var group = await db.PracticeGroups.AsNoTracking().SingleAsync(g => g.Code == review.GroupCode, ct);
            var change = await db.LawChanges.AsNoTracking().SingleAsync(l => l.Id == ctx.Run.LawChangeId, ct);
            var evidence = await db.Evidence.AsNoTracking().Where(e => e.RunId == ctx.Run.Id).ToListAsync(ct);
            var (send, retrieval) = await SelectEvidenceAsync(db, ctx, group, change, evidence, ct);
            var request = new AnalyzeRequest
            {
                Run_id = ctx.Run.Id.ToString(), Analysis_id = ctx.Step.Id.ToString(), Graph_version = "v1",
                Group_code = group.Code, Interest_text = group.InterestText,
                Law = AiMapping.Summary(change, change.LawName), Evidence = send,
            };
            request.Input_fingerprint = AnalysisFingerprint.Compute(request);
            snapshot = new Snapshot(request, JsonSerializer.SerializeToElement(retrieval));
            var json = JsonSerializer.Serialize(snapshot, AiMapping.Json);

            // One conditional UPDATE owns the row lock until commit. The HTTP calls are outside this transaction.
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var count = await owner.Where(s => s.InputJson == null).ExecuteUpdateAsync(
                update => update.SetProperty(s => s.InputJson, json), ct);
            if (count == 0)
            {
                var existing = await owner.Select(s => s.InputJson).SingleOrDefaultAsync(ct);
                if (existing == null) return LostOwnership();
                snapshot = JsonSerializer.Deserialize<Snapshot>(existing, AiMapping.Json)!;
            }
            await tx.CommitAsync(ct);
        }

        var res = await ai.AnalyzeAsync(snapshot.Request, ctx.Step.Attempt, ct);
        if (res.Failure is StepResult.NeedsReview hold)
            return hold with { Output = new { reason = hold.Reason } };
        if (res.Failure != null) return res.Failure;
        return new StepResult.Deferred(token => StoreAsync(ctx, groupId, snapshot, res.Value!, token));
    }

    private sealed record Snapshot(AnalyzeRequest Request, JsonElement Retrieval);

    private static StepResult LostOwnership() => new StepResult.Failed("STALE_ATTEMPT", "분석 시도 소유권이 변경됐다");

    private async Task<StepResult> StoreAsync(StepContext ctx, Guid groupId, Snapshot snapshot,
        AnalyzeResponse r, CancellationToken ct)
    {
        var db = ctx.Db;
        var rows = await db.Evidence.Where(e => e.RunId == ctx.Run.Id)
            .OrderBy(e => e.FetchedAt).ThenBy(e => e.EvidenceId).ToListAsync(ct);
        Dictionary<string, Api.Ai.Evidence>? selected = null;
        string? holdReason = null;
        try
        {
            selected = Reconcile(db, ctx.Run.Id, rows, snapshot.Request, r);
        }
        catch (EvidenceHold e) { holdReason = e.Message; }

        // 도구 호출: 재시도는 같은 StepRun을 쓰므로 (StepRunId, Seq) 유니크 충돌을 피하려고
        // 이전 시도의 행을 Seq 기준으로 덮어쓰고 남는 행만 지운다.
        var prior = (await db.AgentToolCalls.Where(c => c.StepRunId == ctx.Step.Id).ToListAsync(ct))
            .ToDictionary(c => c.Seq);
        var seqs = new HashSet<int>();
        foreach (var t in r.Tool_calls)
        {
            seqs.Add(t.Seq);
            if (!prior.TryGetValue(t.Seq, out var row))
            {
                row = new AgentToolCall { Id = Guid.NewGuid(), StepRunId = ctx.Step.Id, Seq = t.Seq };
                db.AgentToolCalls.Add(row);
            }
            row.Tool = t.Tool;
            row.ArgsJson = JsonSerializer.Serialize(t.Args, AiMapping.Json);
            row.ResultSummary = t.Result_summary;
            row.EvidenceIds = t.Evidence_ids.ToArray();
        }
        db.AgentToolCalls.RemoveRange(prior.Where(p => !seqs.Contains(p.Key)).Select(p => p.Value));

        if (holdReason != null || r.Status == AnalyzeResponseStatus.Insufficient_evidence)
        {
            var reason = holdReason ?? SafeReason(r);
            return new StepResult.NeedsReview(reason,
                StageSummary(new { reason, toolCalls = r.Tool_calls.Count, newEvidence = r.New_evidence.Count, status = "insufficient_evidence" }, r.Analysis),
                AiMapping.ProviderKind(r.Provider), r.Provider.Name);
        }

        var version = (await db.MemoDrafts.Where(d => d.GroupReviewId == groupId).MaxAsync(d => (int?)d.Version, ct) ?? 0) + 1;
        db.MemoDrafts.Add(new MemoDraft
        {
            Id = Guid.NewGuid(),
            GroupReviewId = groupId,
            Version = version,
            SentencesJson = JsonSerializer.Serialize(
                r.Memo.Select(m => new MemoSentenceDto(m.Sentence, m.Citations
                    .Select(c => selected!.GetValueOrDefault(EvidenceContent.Key(c))?.Id ?? c).ToArray())), AiMapping.Json),
            OpenQuestionsJson = JsonSerializer.Serialize(r.Open_questions, AiMapping.Json),
            CreatedBy = "agent",
        });

        return new StepResult.Succeeded(StageSummary(new { toolCalls = r.Tool_calls.Count, newEvidence = r.New_evidence.Count,
                draftVersion = version, retrieval = snapshot.Retrieval }, r.Analysis),
            [new NextStep("critic_citation", groupId, null)],
            AiMapping.ProviderKind(r.Provider), r.Provider.Name);
    }

    private static object StageSummary(object output, AnalysisInfo? info)
    {
        if (info == null) return output;
        var version = info.Graph_version;
        var validVersion = version is { Length: > 0 and <= 64 } &&
            version.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-');
        var summary = JsonSerializer.SerializeToNode(output)!.AsObject();
        summary["analysis"] = JsonSerializer.SerializeToNode(new
        {
            runtime = info.Runtime is "legacy" or "langgraph" or "deepagents" ? info.Runtime : null,
            graphVersion = validVersion ? version : null,
            resumed = info.Resumed, versionRestarted = info.Version_restarted,
        });
        return summary;
    }

    private static readonly HashSet<string> HoldReasons = [
        "INSUFFICIENT_EVIDENCE", "EVIDENCE_CONFLICT", "UNCERTAIN", "UNSAFE_SOURCE_DATA", "UNKNOWN_TOOL",
        "INVALID_MODEL_OUTPUT", "CONTEXT_BUDGET_EXCEEDED", "ANALYSIS_EXPIRED", "TIME_BUDGET_EXHAUSTED",
        "TOOLS_BUDGET_EXHAUSTED", "HTTP_BUDGET_EXHAUSTED", "MODELS_BUDGET_EXHAUSTED",
        "PROVIDERS_BUDGET_EXHAUSTED", "REPAIRS_BUDGET_EXHAUSTED",
    ];

    private static string SafeReason(AnalyzeResponse response)
    {
        var reason = response.Analysis?.Termination_reason ?? response.Open_questions.FirstOrDefault(HoldReasons.Contains);
        return reason != null && HoldReasons.Contains(reason) ? reason : "INSUFFICIENT_EVIDENCE";
    }

    private Dictionary<string, Api.Ai.Evidence> Reconcile(LexWatchDb db, Guid runId, List<EvidenceRow> rows,
        AnalyzeRequest request, AnalyzeResponse response)
    {
        var existing = rows.ToLookup(row => EvidenceContent.Key(row.EvidenceId));
        var selected = new Dictionary<string, Api.Ai.Evidence>();
        var observations = rows.Select(EvidenceContent.Read).Concat(request.Evidence).Concat(response.New_evidence);
        foreach (var group in observations.GroupBy(e => EvidenceContent.Key(e.Id)))
        {
            var acquired = group.ToList();
            foreach (var e in acquired) EvidenceContent.Validate(e, request.Law);
            EvidenceContent.CheckIdentities(acquired);
            selected[group.Key] = acquired.Aggregate(EvidenceContent.Merge);
        }

        // Every recorded supporting quote must survive in a single selected passage.
        if (response.Status == AnalyzeResponseStatus.Ok && response.Analysis != null)
            foreach (var check in response.Analysis.Checks.Where(c => c.Quote != null))
            {
                var key = EvidenceContent.Key(check.Evidence_id ?? "");
                if (!selected.TryGetValue(key, out var source) || !EvidenceContent.Parts(source)
                    .Any(p => Flatten(p).Contains(Flatten(check.Quote!), StringComparison.Ordinal)))
                    throw new EvidenceHold("CONTEXT_BUDGET_EXCEEDED");
            }

        // Stage changes only after every acquisition and quote passes the transaction-wide comparison.
        foreach (var key in request.Evidence.Concat(response.New_evidence).Select(e => EvidenceContent.Key(e.Id)).Distinct())
        {
            var source = selected[key];
            var row = existing[key].FirstOrDefault();
            if (row == null)
            {
                row = new EvidenceRow { RunId = runId, EvidenceId = source.Id, Kind = source.Kind, Title = source.Title,
                    Body = source.Body, FetchedAt = source.Fetched_at?.ToUniversalTime() ?? time.GetUtcNow(), SourceUrl = source.Source_url };
                db.Evidence.Add(row);
            }
            if (source.Content_level != EvidenceContent_level.Legacy || source.Passages.Count > 0)
            {
                var encoded = EvidenceContent.Encode(source);
                if (row.ProvenanceJson == null ||
                    !JsonNode.DeepEquals(JsonNode.Parse(row.ProvenanceJson), JsonNode.Parse(encoded)))
                    row.ProvenanceJson = encoded;
            }
        }
        return selected;
    }

    private static string Flatten(string value) => string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>
    /// 변경 조문 + 검색 상위를 고른다. 색인이 없거나 둘 다 0건이면 지금처럼 근거 전체를 보낸다.
    /// 출력(retrieval)은 타임라인 300자 요약에 들어가도록 조문 번호만 담는다.
    /// </summary>
    private async Task<(List<LexWatch.Api.Ai.Evidence> Send, object Retrieval)> SelectEvidenceAsync(
        LexWatchDb db, StepContext ctx, PracticeGroup group, LawChange change, List<EvidenceRow> evidence, CancellationToken ct)
    {
        var runId = ctx.Run.Id;
        var chunkModel = await db.ArticleChunks.Where(c => c.RunId == runId)
            .Select(c => new { c.EmbedModel }).FirstOrDefaultAsync(ct);
        if (chunkModel is null)
            return (AiMapping.Evidence(evidence), new { status = "no_index", sent = evidence.Count });

        var allOldNew = evidence.Where(e => e.Kind == "oldnew").OrderBy(e => e.EvidenceId, ArticleOrder.Comparer).ToList();
        var oldNew = allOldNew.Take(MaxOldNew).ToList();
        var query = RetrievalQuery.Build(group.InterestText, change.LawName, oldNew);

        // 질의 임베딩: 청크에 임베딩이 있을 때만, 짧은 제한 시간으로. 실패해도 단계는 계속한다(BM25만).
        float[]? vector = null;
        if (mode != SearchMode.Bm25 && chunkModel.EmbedModel is { } model)
        {
            var q = await ai.CallAsync((c, t) => c.EmbedAsync(new EmbedRequest { Texts = [query.Text], Input_type = EmbedRequestInput_type.Query }, t),
                ctx.Step.Attempt, QueryEmbedTimeout, ct);
            if (q.Ok && q.Value!.Provider.Name == model && q.Value.Provider.Kind != ProviderInfoKind.Fallback && q.Value.Vectors.Count == 1)
                vector = q.Value.Vectors.First().Select(x => (float)x).ToArray();
        }

        var changedArticles = oldNew.Select(e => ArticleNumber(e.EvidenceId)).ToHashSet();
        var hits = await HybridSearch.SearchAsync(db, runId, query.Tokens, vector, chunkModel.EmbedModel, mode,
            SearchCount + oldNew.Count, ct);
        var byId = evidence.ToDictionary(e => e.EvidenceId);
        var searched = hits.Where(h => !changedArticles.Contains(ArticleNumber(h.EvidenceId)) && byId.ContainsKey(h.EvidenceId))
            .Take(SearchCount).Select(h => byId[h.EvidenceId]).ToList();

        if (oldNew.Count == 0 && searched.Count == 0)
            return (AiMapping.Evidence(evidence), new { status = "fallback_all", sent = evidence.Count });

        var send = oldNew.Concat(searched).ToList();
        var denseUsed = vector is { Length: LexWatchDb.ChunkEmbedDim } && hits.Any(h => h.DenseRank is not null);
        return (AiMapping.EvidenceInOrder(send), new
        {
            status = "ok", mode = mode.ToString(), sent = send.Count, oldnew = oldNew.Count, searched = searched.Count,
            oldnewTruncated = allOldNew.Count > oldNew.Count, denseUsed,
            top = searched.Take(5).Select(e => ArticleNumber(e.EvidenceId)).ToArray(),
        });
    }

    private static string ArticleNumber(string evidenceId) => evidenceId[(evidenceId.LastIndexOf(':') + 1)..];
}
