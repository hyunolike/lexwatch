using System.Reflection;
using System.Text.Json;
using LexWatch.Api.Ai;
using LexWatch.Api.Data;
using LexWatch.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace LexWatch.Api.Demo;

/// <summary>
/// 데모 데이터: 실습 그룹 복원, 재현 실행 시드, 일일 초기화.
/// 임베딩은 다루지 않는다(ClassifyStep이 필요할 때 채운다). AI 서비스가 꺼져 있어도 초기화가 성공해야 한다.
/// </summary>
public class DemoSeeder(LexWatchDb db, TimeProvider time)
{
    public const string KeyPrefix = "demo-replay:";
    private const long LockKey = 7_461_001;
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web);

    private static readonly (string Code, string Name, string Interest)[] Groups =
    [
        ("labor", "노동", "근로기준·임금·근로시간·산업안전 관련 법령 개정에 관심이 있다."),
        ("privacy", "개인정보", "개인정보 처리·정보통신망·위치정보 관련 법령 개정에 관심이 있다."),
        ("finance", "금융", "금융소비자 보호·자본시장·전자금융 관련 법령 개정에 관심이 있다."),
    ];

    /// <summary>
    /// 재현 실행(결정·알림·초안 포함)과 채팅 할당량을 지우고 재현 실행을 다시 넣는다.
    /// 실제 실행은 결정·알림·초안·상태를 포함해 건드리지 않는다. 결정된 실제 그룹을 되돌리면
    /// 크리틱이 걸려 검토 필요였던 초안이 깨끗한 승인 대기처럼 보이게 되기 때문이다(설계 §2, §6).
    /// </summary>
    public async Task ResetAsync(CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockAsync(ct);
        await db.ResponseTasks.ExecuteDeleteAsync(ct);
        await Intake.IntakeStorage.EnsureAsync(db, true, ct);
        await DeleteReplaysAsync(ct);
        await db.ChatQuotas.ExecuteDeleteAsync(ct);
        var cutoff = time.GetUtcNow().AddDays(-Governance.AiUsage.RetentionDays);
        await db.AiUsageLogs.Where(l => l.At < cutoff).ExecuteDeleteAsync(ct);
        await db.BillCollectLogs.Where(l => l.StartedAt < cutoff).ExecuteDeleteAsync(ct);

        await EnsureGroupsAsync(ct);
        await InsertReplaysAsync(ct);
        await tx.CommitAsync(ct);
    }

    /// <summary>재현 실행이 하나도 없을 때만 넣는다(새 배포 직후). 승인 등 다른 데이터는 건드리지 않는다.</summary>
    public async Task<bool> SeedIfEmptyAsync(CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockAsync(ct);
        await Intake.IntakeStorage.EnsureAsync(db, false, ct);
        if (await db.WorkflowRuns.AnyAsync(r => r.IsReplay, ct))
        { await tx.CommitAsync(ct); return false; }
        await EnsureGroupsAsync(ct);
        await InsertReplaysAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    private Task LockAsync(CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({LockKey})", ct);

    private async Task DeleteReplaysAsync(CancellationToken ct)
    {
        var runs = db.WorkflowRuns.Where(r => r.IsReplay).Select(r => r.Id);
        var groups = db.GroupReviews.Where(g => runs.Contains(g.RunId)).Select(g => g.Id);
        var drafts = db.MemoDrafts.Where(d => groups.Contains(d.GroupReviewId)).Select(d => d.Id);
        var steps = db.StepRuns.Where(s => runs.Contains(s.RunId)).Select(s => s.Id);
        var laws = db.WorkflowRuns.Where(r => r.IsReplay).Select(r => r.LawChangeId);

        await db.CriticFindings.Where(f => drafts.Contains(f.MemoDraftId)).ExecuteDeleteAsync(ct);
        await db.MemoDrafts.Where(d => groups.Contains(d.GroupReviewId)).ExecuteDeleteAsync(ct);
        await db.Approvals.Where(a => groups.Contains(a.GroupReviewId)).ExecuteDeleteAsync(ct);
        await db.Notifications.Where(n => n.GroupReviewId != null && groups.Contains(n.GroupReviewId.Value)).ExecuteDeleteAsync(ct);
        await db.AgentToolCalls.Where(t => steps.Contains(t.StepRunId)).ExecuteDeleteAsync(ct);
        await db.StepRuns.Where(s => runs.Contains(s.RunId)).ExecuteDeleteAsync(ct);
        await db.Evidence.Where(e => runs.Contains(e.RunId)).ExecuteDeleteAsync(ct);
        await db.GroupReviews.Where(g => runs.Contains(g.RunId)).ExecuteDeleteAsync(ct);
        var lawIds = await laws.ToListAsync(ct);
        await db.WorkflowRuns.Where(r => r.IsReplay).ExecuteDeleteAsync(ct);
        await db.LawChanges.Where(l => lawIds.Contains(l.Id) && l.IdempotencyKey.StartsWith(KeyPrefix)).ExecuteDeleteAsync(ct);
    }

    private async Task EnsureGroupsAsync(CancellationToken ct)
    {
        var existing = await db.PracticeGroups.ToDictionaryAsync(p => p.Code, ct);
        foreach (var (code, name, interest) in Groups)
        {
            if (!existing.TryGetValue(code, out var g))
                db.PracticeGroups.Add(new PracticeGroup { Code = code, Name = name, InterestText = interest });
            else if (string.IsNullOrWhiteSpace(g.InterestText))
                g.InterestText = interest;
        }
        foreach (var g in db.PracticeGroups.Local)
            if (g.WatchLawNames.Length == 0 && Radar.BillWatch.Defaults.TryGetValue(g.Code, out var names))
                g.WatchLawNames = names;
        await db.SaveChangesAsync(ct);
    }

    public static IReadOnlyList<ReplayFile> LoadReplays()
    {
        var asm = typeof(DemoSeeder).Assembly;
        return asm.GetManifestResourceNames().Where(n => n.StartsWith("replay/", StringComparison.Ordinal)).Order()
            .Select(n =>
            {
                using var s = asm.GetManifestResourceStream(n)!;
                return JsonSerializer.Deserialize<ReplayFile>(s, J)!;
            }).ToList();
    }

    private async Task InsertReplaysAsync(CancellationToken ct)
    {
        var now = time.GetUtcNow();
        foreach (var f in LoadReplays())
        {
            var start = now - TimeSpan.FromMinutes(f.AgoMinutes);
            var law = new LawChange
            {
                Id = Guid.NewGuid(), LawId = f.Law.LawId, LawName = f.Law.LawName, Mst = f.Law.Mst ?? "",
                // 실제 공포일이 아니다. 열이 null을 허용하지 않아 시드 날짜를 넣고, 화면은 재현이면 날짜 대신 안내를 보여준다.
                PromulgationDate = DateOnly.FromDateTime(start.UtcDateTime), EffectiveDate = null,
                RawJson = JsonSerializer.Serialize(new { demo = true, replay = f.Slug, note = f.Note }, J),
                RawSha256 = "replay-" + f.Slug, FetchedAt = start, IdempotencyKey = KeyPrefix + f.Slug,
            };
            var run = new WorkflowRun
            {
                Id = Guid.NewGuid(), LawChangeId = law.Id, Status = Enum.Parse<RunStatus>(f.RunStatus),
                TraceId = "replay-" + f.Slug, IsReplay = true, CreatedAt = start,
                FinishedAt = f.RunStatus == nameof(RunStatus.Completed) ? start + TimeSpan.FromMinutes(6) : null,
            };
            db.AddRange(law, run);
            await db.SaveChangesAsync(ct);   // 외래키 순서를 보장한다.

            foreach (var e in f.Evidence)
                db.Evidence.Add(new Data.Entities.Evidence { RunId = run.Id, EvidenceId = e.Id, Kind = e.Kind, Title = e.Title, Body = e.Body, FetchedAt = start });

            var reviews = new Dictionary<string, GroupReview>();
            foreach (var g in f.Groups)
            {
                var review = new GroupReview
                {
                    Id = Guid.NewGuid(), RunId = run.Id, GroupCode = g.Code,
                    Status = Enum.Parse<ReviewStatus>(g.Status), Confidence = g.Confidence, Reason = g.Reason,
                };
                reviews[g.Code] = review;
                db.GroupReviews.Add(review);
            }
            await db.SaveChangesAsync(ct);

            foreach (var g in f.Groups)
            {
                var review = reviews[g.Code];
                if (g.Draft is { } d)
                {
                    var draft = new MemoDraft
                    {
                        Id = Guid.NewGuid(), GroupReviewId = review.Id, Version = 1, CreatedBy = d.CreatedBy,
                        SentencesJson = JsonSerializer.Serialize(d.Sentences.Select(s => new MemoSentenceDto(s.Sentence, s.Citations)), AiMapping.Json),
                        OpenQuestionsJson = JsonSerializer.Serialize(d.OpenQuestions, AiMapping.Json),
                    };
                    db.MemoDrafts.Add(draft);
                    await db.SaveChangesAsync(ct);
                    foreach (var x in d.Findings)
                        db.CriticFindings.Add(new CriticFinding
                        {
                            Id = Guid.NewGuid(), MemoDraftId = draft.Id, Tier = x.Tier, SentenceIndex = x.SentenceIndex,
                            RuleId = x.RuleId, Message = x.Message,
                        });
                }
                if (g.Approval is { } a)
                    db.Approvals.Add(new Approval
                    {
                        Id = Guid.NewGuid(), GroupReviewId = review.Id, Decision = a.Decision, ActorRole = a.ActorRole,
                        Comment = a.Comment, DecidedAt = start + TimeSpan.FromSeconds(a.AtOffset),
                    });
            }

            foreach (var s in f.Steps)
            {
                var at = start + TimeSpan.FromSeconds(s.At);
                var step = new StepRun
                {
                    Id = Guid.NewGuid(), RunId = run.Id, GroupReviewId = s.Group is null ? null : reviews[s.Group].Id,
                    Step = s.Step, Attempt = s.Attempt, Status = Enum.Parse<StepStatus>(s.Status), NotBefore = at,
                    StartedAt = at, FinishedAt = at + TimeSpan.FromMilliseconds(s.DurationMs), DurationMs = s.DurationMs,
                    OutputJson = s.Output is { ValueKind: not JsonValueKind.Null } o ? o.GetRawText() : null,
                    ErrorCode = s.ErrorCode, ErrorMessage = s.ErrorMessage, ProviderKind = "replay", ProviderName = "재현 기록",
                };
                db.StepRuns.Add(step);
                var seq = 0;
                foreach (var t in s.ToolCalls ?? [])
                    db.AgentToolCalls.Add(new AgentToolCall
                    {
                        Id = Guid.NewGuid(), StepRunId = step.Id, Seq = seq++, Tool = t.Tool, ArgsJson = t.Args.GetRawText(),
                        ResultSummary = t.ResultSummary, EvidenceIds = [.. t.EvidenceIds],
                    });
            }
            await db.SaveChangesAsync(ct);
        }
    }
}
