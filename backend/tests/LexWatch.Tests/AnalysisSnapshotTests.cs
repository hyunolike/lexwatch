using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LexWatch.Api.Ai;
using LexWatch.Api.Data.Entities;
using LexWatch.Api.Workflow;
using LexWatch.Api.Workflow.Steps;
using Microsoft.EntityFrameworkCore;

namespace LexWatch.Tests;

[Collection("pg")]
public class AnalysisSnapshotTests(PostgresFixture pg) : IAsyncLifetime
{
    public Task InitializeAsync() => pg.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    internal static string Hash(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    internal static object Source(string id, string body, params string[] passages)
    {
        var hash = Hash(string.Join("\n", new[] { body }.Concat(passages)));
        return new
        {
            id, kind = id.StartsWith("prec:") ? "precedent" : "law", title = "원문", body,
            content_level = "source_text", source_id = "L1", source_mst = "100003",
            source_sha256 = hash, body_sha256 = Hash(body),
            source_url = "https://www.law.go.kr/법령/(일련번호)100003", fetched_at = "2026-12-01T00:00:00Z",
            passages = passages.Select(text => new { text, body_sha256 = Hash(text), source_sha256 = hash }),
        };
    }

    internal static object Response(string id, string sentence, object source) => new
    {
        status = "ok", memo = new[] { new { sentence, citations = new[] { id } } },
        new_evidence = new[] { source }, provider = AiStub.Provider(), tool_calls = Array.Empty<object>(),
        open_questions = Array.Empty<string>(),
        analysis = new { graph_version = "v1", termination_reason = "SUPPORTED", resumed = false,
            checks = new[] { new { sentence_index = 0, verdict = "supported", evidence_id = id, quote = sentence, reason = "일치" } } },
    };

    private static object LegacyResponse(string id, string body) => new
    {
        status = "ok", memo = new[] { new { sentence = body, citations = new[] { id } } },
        new_evidence = new[] { new { id, kind = "law", title = "구계약 원문", body } },
        provider = AiStub.Provider(),
    };

    [Theory]
    [InlineData("기한은 30일이다.", false)]
    [InlineData("기한은 10일이다.", true)]
    public async Task Legacy_alias_requires_matching_normalized_full_body(string incoming, bool matches)
    {
        const string stored = "law:L1:제23조";
        const string alias = "law:L1:23";
        const string body = "기한은 10일이다.  ";
        var (run, _) = await AiSeed.RunWithEvidenceAsync(pg);
        var group = await AiSeed.GroupAsync(pg, run.Id);
        var step = await AiSeed.StepAsync(pg, run.Id, "analyze", group.Id);
        await using var db = pg.CreateDb();
        await db.Evidence.Where(e => e.EvidenceId == stored).ExecuteUpdateAsync(s => s.SetProperty(e => e.Body, body));
        using var ai = new AiStub();
        ai.Json("/analyze", 200, LegacyResponse(alias, incoming));
        var result = await AiSeed.ExecuteAsync(pg, new AnalyzeStep(ai.Gateway(), TimeProvider.System), step.Id);
        if (matches)
        {
            Assert.IsType<StepResult.Succeeded>(result);
            var draft = await db.MemoDrafts.SingleAsync();
            var memo = JsonSerializer.Deserialize<List<MemoSentenceDto>>(draft.SentencesJson, AiMapping.Json)!;
            Assert.Equal(stored, memo.Single().Citations.Single());
        }
        else
        {
            Assert.Equal("EVIDENCE_CONFLICT", Assert.IsType<StepResult.NeedsReview>(result).Reason);
            Assert.Empty(await db.MemoDrafts.ToListAsync());
        }
        Assert.Equal(2, await db.Evidence.CountAsync());
        var row = await db.Evidence.AsNoTracking().SingleAsync(e => e.EvidenceId == stored);
        Assert.Equal(body, row.Body);
        Assert.Null(row.ProvenanceJson);
    }

    [Fact]
    public async Task Equal_full_legacy_hash_accepts_selected_version_under_stored_citation_id()
    {
        var (run, _) = await AiSeed.RunWithEvidenceAsync(pg);
        var group = await AiSeed.GroupAsync(pg, run.Id);
        var step = await AiSeed.StepAsync(pg, run.Id, "analyze", group.Id);
        const string alias = "law:L1:23";
        const string stored = "law:L1:제23조";
        const string body = "고유 본문";
        await using var db = pg.CreateDb();
        await db.Evidence.Where(e => e.EvidenceId == stored).ExecuteUpdateAsync(s => s.SetProperty(e => e.Body, body + "  "));
        using var ai = new AiStub();
        ai.Json("/analyze", 200, Response(alias, body, Source(alias, body)));
        Assert.IsType<StepResult.Succeeded>(await AiSeed.ExecuteAsync(pg, new AnalyzeStep(ai.Gateway(), TimeProvider.System), step.Id));
        var row = await db.Evidence.SingleAsync(e => e.EvidenceId == stored);
        var selected = AiMapping.Evidence([row]).Single();
        Assert.Equal((stored, body, "100003", Hash(body)), (selected.Id, selected.Body, selected.Source_mst, selected.Source_sha256));
        Assert.Equal(body + "  ", row.Body);
        var draft = await db.MemoDrafts.SingleAsync();
        var memo = JsonSerializer.Deserialize<List<MemoSentenceDto>>(draft.SentencesJson, AiMapping.Json);
        Assert.Equal(stored, memo!.Single().Citations.Single());
    }

    [Fact]
    public async Task Response_quote_missing_from_selected_passages_cannot_create_draft()
    {
        var (run, _) = await AiSeed.RunWithEvidenceAsync(pg);
        var group = await AiSeed.GroupAsync(pg, run.Id);
        var step = await AiSeed.StepAsync(pg, run.Id, "analyze", group.Id);
        const string id = "prec:777";
        using var ai = new AiStub();
        ai.Json("/analyze", 200, Response(id, "사라진 검증 구절", Source(id, "판결", "첫 구절", "두 번째 구절")));
        var result = await AiSeed.ExecuteAsync(pg, new AnalyzeStep(ai.Gateway(), TimeProvider.System), step.Id);
        Assert.Equal("CONTEXT_BUDGET_EXCEEDED", Assert.IsType<StepResult.NeedsReview>(result).Reason);
        await using var db = pg.CreateDb();
        Assert.Empty(await db.MemoDrafts.ToListAsync());
        Assert.False(await db.Evidence.AnyAsync(e => e.EvidenceId == id));
    }

    [Theory]
    [InlineData("v2", true, "langgraph")]
    [InlineData("v2?OC=private", false, "langgraph")]
    [InlineData("deepagents-v1", true, "deepagents")]
    public async Task Stage_summary_records_safe_runtime_restart_metadata(string version, bool visible, string runtime)
    {
        var (run, _) = await AiSeed.RunWithEvidenceAsync(pg);
        var group = await AiSeed.GroupAsync(pg, run.Id);
        var step = await AiSeed.StepAsync(pg, run.Id, "analyze", group.Id);
        using var ai = new AiStub();
        ai.Json("/analyze", 200, new { status = "ok", provider = AiStub.Provider(), memo = Array.Empty<object>(),
            analysis = new { runtime, graph_version = version, resumed = true, version_restarted = true } });
        await AiSeed.ExecuteAsync(pg, new AnalyzeStep(ai.Gateway(), TimeProvider.System), step.Id);
        await using var db = pg.CreateDb();
        var saved = await db.StepRuns.AsNoTracking().SingleAsync(s => s.Id == step.Id);
        var info = JsonDocument.Parse(saved.OutputJson!).RootElement.GetProperty("analysis");
        Assert.Equal(runtime, info.GetProperty("runtime").GetString());
        Assert.True(info.GetProperty("resumed").GetBoolean());
        Assert.True(info.GetProperty("versionRestarted").GetBoolean());
        Assert.Equal(visible ? version : null, info.GetProperty("graphVersion").GetString());
        Assert.DoesNotContain("private", saved.OutputJson);
    }

    [Theory]
    [InlineData("https://www.law.go.kr/DRF/lawService.do?target=prec&ID=42&type=HTML", true)]
    [InlineData("https://www.law.go.kr/DRF/lawService.do?target=prec&%4f%43=sensitive", false)]
    [InlineData("https://user:sensitive@www.law.go.kr/판례/42", false)]
    [InlineData("https://www.law.go.kr/DRF/lawService.do?target=prec&ID=42&type=HTML&serviceKey=viewer-sentinel", false)]
    [InlineData("https://www.law.go.kr/DRF/lawService.do?target=prec&ID=42%26serviceKey%3Dviewer-sentinel", false)]
    [InlineData("https://www.law.go.kr/판례/(일련번호)42#viewer-sentinel", false)]
    [InlineData("https://www.law.go.kr/행정규칙/(일련번호)42", true)]
    [InlineData("https://www.law.go.kr/법령/(일련번호)100003", true)]
    public async Task Stores_public_viewer_identity_and_only_typed_provenance(string url, bool allowed)
    {
        const string id = "prec:42";
        var (run, _) = await AiSeed.RunWithEvidenceAsync(pg);
        var group = await AiSeed.GroupAsync(pg, run.Id);
        var step = await AiSeed.StepAsync(pg, run.Id, "analyze", group.Id);
        var source = JsonSerializer.SerializeToNode(Source(id, "인용 본문"))!.AsObject();
        source["source_url"] = url;
        source["debug_header"] = "private-extension";
        using var ai = new AiStub();
        ai.Json("/analyze", 200, Response(id, "인용 본문", source));
        var result = await AiSeed.ExecuteAsync(pg, new AnalyzeStep(ai.Gateway(), TimeProvider.System), step.Id);
        await using var db = pg.CreateDb();
        if (allowed)
        {
            Assert.IsType<StepResult.Succeeded>(result);
            var row = await db.Evidence.SingleAsync(e => e.EvidenceId == id);
            Assert.Equal(url, AiMapping.Evidence([row]).Single().Source_url);
            Assert.DoesNotContain("private-extension", row.ProvenanceJson);
        }
        else
        {
            Assert.Equal("UNSAFE_SOURCE_DATA", Assert.IsType<StepResult.NeedsReview>(result).Reason);
            Assert.False(await db.Evidence.AnyAsync(e => e.EvidenceId == id));
        }
    }

    [Theory]
    [InlineData("MODELS_BUDGET_EXHAUSTED", "MODELS_BUDGET_EXHAUSTED")]
    [InlineData("https://example.invalid/?OC=private", "INSUFFICIENT_EVIDENCE")]
    public async Task Hold_reason_is_safe_and_visible_without_storing_candidate(string incoming, string expected)
    {
        var (run, _) = await AiSeed.RunWithEvidenceAsync(pg);
        var group = await AiSeed.GroupAsync(pg, run.Id);
        var clock = new FakeTime(DateTimeOffset.UtcNow);
        await using var db = pg.CreateDb();
        var step = await new StepQueue(db, clock).EnqueueAsync(run.Id, new NextStep("analyze", group.Id, null));
        using var ai = new AiStub();
        ai.Json("/analyze", 200, new { status = "insufficient_evidence", provider = AiStub.Provider(),
            open_questions = new[] { "candidate-secret" }, analysis = new { termination_reason = incoming, graph_version = "v1" } });
        Assert.True(await Seed.Worker(pg, clock, new AnalyzeStep(ai.Gateway(), clock)).RunOnceAsync());
        var held = await db.GroupReviews.AsNoTracking().SingleAsync();
        var saved = await db.StepRuns.AsNoTracking().SingleAsync(s => s.Id == step.Id);
        Assert.Equal(expected, held.Reason);
        Assert.Contains(expected, saved.OutputJson);
        Assert.DoesNotContain("private", saved.OutputJson);
        Assert.DoesNotContain("candidate-secret", saved.OutputJson);
        Assert.Empty(await db.MemoDrafts.ToListAsync());
    }

    [Fact]
    public async Task Legacy_substantive_body_cannot_be_retagged_with_a_different_original()
    {
        var (run, _) = await AiSeed.RunWithEvidenceAsync(pg);
        var group = await AiSeed.GroupAsync(pg, run.Id);
        var step = await AiSeed.StepAsync(pg, run.Id, "analyze", group.Id);
        const string alias = "law:L1:23";
        using var ai = new AiStub();
        ai.Json("/analyze", 200, Response(alias, "다른 버전", Source(alias, "다른 버전")));
        var result = await AiSeed.ExecuteAsync(pg, new AnalyzeStep(ai.Gateway(), TimeProvider.System), step.Id);
        Assert.Equal("EVIDENCE_CONFLICT", Assert.IsType<StepResult.NeedsReview>(result).Reason);
        await using var db = pg.CreateDb();
        Assert.Empty(await db.MemoDrafts.ToListAsync());
        Assert.Equal(2, await db.Evidence.CountAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Concurrent_group_results_reconcile_aliases_after_both_http_calls(bool legacy)
    {
        var (run, _) = await AiSeed.RunWithEvidenceAsync(pg);
        var clock = new FakeTime(DateTimeOffset.UtcNow);
        await using (var db = pg.CreateDb())
        {
            foreach (var code in new[] { "labor", "privacy" })
            {
                var group = await AiSeed.GroupAsync(pg, run.Id, code);
                await new StepQueue(db, clock).EnqueueAsync(run.Id, new NextStep("analyze", group.Id, null));
            }
        }
        using var ai = new AiStub();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var arrived = 0;
        foreach (var (group, id) in new[] { ("labor", "law:L1:77"), ("privacy", "law:L1:제77조") })
            ai.Json("/analyze", 200, legacy ? LegacyResponse(id, group) : Response(id, group, Source(id, group)),
                partialMatch: new { group_code = group });
        var worker = Seed.Worker(pg, clock, new PauseAnalyze(new AnalyzeStep(ai.Gateway(), clock), async () =>
        {
            if (Interlocked.Increment(ref arrived) == 2) entered.SetResult();
            await release.Task.WaitAsync(TimeSpan.FromSeconds(15));
        }));
        var tasks = Task.WhenAll(worker.RunOnceAsync(), worker.RunOnceAsync());
        try { await entered.Task.WaitAsync(TimeSpan.FromSeconds(15)); }
        finally { release.SetResult(); }
        await tasks;
        await using var verify = pg.CreateDb();
        Assert.Single(await verify.MemoDrafts.ToListAsync());
        var held = await verify.GroupReviews.SingleAsync(g => g.Status == ReviewStatus.NeedsReview);
        Assert.Equal("EVIDENCE_CONFLICT", held.Reason);
        var summary = await verify.StepRuns.SingleAsync(s => s.GroupReviewId == held.Id && s.Step == "analyze");
        Assert.Contains("EVIDENCE_CONFLICT", summary.OutputJson);
    }

    [Fact]
    public async Task Worker_discards_late_analyze_after_new_owner_commits_same_snapshot()
    {
        var (run, _) = await AiSeed.RunWithEvidenceAsync(pg);
        var clock = new FakeTime(DateTimeOffset.UtcNow);
        var group = await AiSeed.GroupAsync(pg, run.Id);
        await using var db = pg.CreateDb();
        var step = await new StepQueue(db, clock).EnqueueAsync(run.Id, new NextStep("analyze", group.Id, null));
        using var ai = new AiStub();
        const string id = "law:L1:제77조";
        ai.Json("/analyze", 200, Response(id, "원문", Source(id, "원문")));
        var analyze = new AnalyzeStep(ai.Gateway(), clock);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var late = Seed.Worker(pg, clock, new PauseAnalyze(analyze, async () =>
        {
            entered.SetResult();
            await release.Task.WaitAsync(TimeSpan.FromSeconds(15));
        })).RunOnceAsync();
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(15));
            clock.Now += WorkflowWorker.Lease.Add(TimeSpan.FromSeconds(1));
            Assert.True(await Seed.Worker(pg, clock, analyze).RunOnceAsync());
        }
        finally { release.SetResult(); }
        Assert.True(await late);
        Assert.Single(await db.MemoDrafts.ToListAsync());
        var persisted = await db.StepRuns.AsNoTracking().SingleAsync(s => s.Id == step.Id);
        Assert.Equal(2, persisted.Attempt);
        Assert.NotNull(persisted.InputJson);
        Assert.Equal(1, await db.StepRuns.CountAsync(s => s.Step == "critic_citation"));
    }

    private sealed class PauseAnalyze(AnalyzeStep analyze, Func<Task> pause) : IStepHandler
    {
        public string Step => "analyze";
        public async Task<StepResult> ExecuteAsync(StepContext ctx, CancellationToken ct)
        {
            var result = await analyze.ExecuteAsync(ctx, ct);
            await pause();
            return result;
        }
    }
}
