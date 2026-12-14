using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LexWatch.Api.Data;
using LexWatch.Api.Data.Entities;
using LexWatch.Api.ResponseTasks;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LexWatch.Tests;

[Collection("pg")]
public class ResponseTaskTests(PostgresFixture pg) : IAsyncLifetime
{
    public static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-14T03:00:00Z");
    public Task InitializeAsync() => pg.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;
    public static ResponseTaskService Service(LexWatchDb db, TimeProvider time) => new(db, time, new(db, time));
    public static async Task<TaskCreate> Request(PostgresFixture pg, TimeProvider time, string? due = "2026-12-20", ReviewStatus state = ReviewStatus.Approved)
    {
        var (run, _) = await AiSeed.RunWithEvidenceAsync(pg);
        var group = await AiSeed.GroupAsync(pg, run.Id, "labor", ReviewStatus.Approved);
        await using var db = pg.CreateDb();
        db.MemoDrafts.Add(new() { Id = Guid.NewGuid(), GroupReviewId = group.Id, Version = 1, CreatedBy = "agent",
            SentencesJson = """[{"sentence":"취업규칙 확인이 필요합니다.","citations":["law:L1:제23조"]}]""", OpenQuestionsJson = "[]" });
        await db.SaveChangesAsync();
        var context = await Service(db, time).Context(group.Id, default);
        if (state != ReviewStatus.Approved)
        { (await db.GroupReviews.SingleAsync(g => g.Id == group.Id)).Status = state; await db.SaveChangesAsync(); }
        return new(Guid.NewGuid(), group.Id, 1, context.ContextVersion, "취업규칙 검토", "가상 업무", "demo-labor", due, null, null, null, [context.Evidence[0].Id]);
    }
    public static async Task<Guid> Create(PostgresFixture pg, TimeProvider time, TaskCreate request)
    {
        await using var db = pg.CreateDb();
        var value = await Service(db, time).Create(request, "lawyer", default);
        return JsonSerializer.SerializeToElement(value).GetProperty("id").GetGuid();
    }
    private async Task<ResponseTaskFailure> Failure(TaskCreate request, string role = "lawyer")
    {
        await using var db = pg.CreateDb();
        return await Assert.ThrowsAsync<ResponseTaskFailure>(() => Service(db, new FakeTime(Now)).Create(request, role, default));
    }
    [Fact]
    public async Task Create_retry_is_idempotent_and_changed_payload_or_role_is_not_reused()
    {
        var clock = new FakeTime(Now); var request = await Request(pg, clock);
        var ids = await Task.WhenAll(Create(pg, clock, request), Create(pg, clock, request));
        Assert.Equal(ids[0], ids[1]);
        Assert.Equal("CREATE_REQUEST_CONFLICT", (await Failure(request with { Title = "다른 업무" })).Code);
        Assert.Equal("CREATE_REQUEST_CONFLICT", (await Failure(request, "partner")).Code);
        Assert.Equal("FORBIDDEN", (await Failure(request, "admin")).Code);
        await using var db = pg.CreateDb();
        Assert.Single(await db.ResponseTasks.ToListAsync()); Assert.Single(await db.ResponseTaskEvents.ToListAsync());
        Assert.Single(await db.ResponseTaskNotices.ToListAsync());
        var context = await Service(db, clock).Context(request.ReviewId, default);
        Assert.Equal(new DateOnly(2027, 5, 1), context.EffectiveDate);
        Assert.Null((await db.ResponseTasks.SingleAsync()).ApplicationOn);
    }
    [Theory]
    [InlineData(ReviewStatus.WaitingApproval)]
    [InlineData(ReviewStatus.AwaitingPartner)]
    [InlineData(ReviewStatus.Rejected)]
    public async Task Unapproved_reviews_are_blocked(ReviewStatus state)
    {
        var request = await Request(pg, new FakeTime(Now), state: state);
        Assert.Equal("REVIEW_NOT_APPROVED", (await Failure(request)).Code);
    }
    [Fact]
    public async Task Notified_and_pending_notify_allowed_but_own_analysis_and_wrong_sources_blocked()
    {
        var clock = new FakeTime(Now); var request = await Request(pg, clock, state: ReviewStatus.Notified);
        await using (var db = pg.CreateDb())
        {
            var group = await db.GroupReviews.SingleAsync(g => g.Id == request.ReviewId);
            db.StepRuns.Add(new() { Id = Guid.NewGuid(), RunId = group.RunId, GroupReviewId = group.Id, Step = "notify", Status = StepStatus.Pending });
            var other = new GroupReview { Id = Guid.NewGuid(), RunId = group.RunId, GroupCode = "privacy", Status = ReviewStatus.Analyzing };
            db.GroupReviews.Add(other);
            db.StepRuns.Add(new() { Id = Guid.NewGuid(), RunId = group.RunId, GroupReviewId = other.Id, Step = "analyze", Status = StepStatus.Running });
            await db.SaveChangesAsync();
        }
        await Create(pg, clock, request);
        Assert.Equal("EVIDENCE_INVALID", (await Failure(request with { RequestId = Guid.NewGuid(), EvidenceIds = ["law:OTHER:제1조"] })).Code);
        await using (var db = pg.CreateDb())
        {
            var group = await db.GroupReviews.SingleAsync(g => g.Id == request.ReviewId);
            db.StepRuns.Add(new() { Id = Guid.NewGuid(), RunId = group.RunId, GroupReviewId = group.Id, Step = "analyze", Status = StepStatus.Running });
            await db.SaveChangesAsync();
        }
        Assert.Equal("ANALYSIS_IN_PROGRESS", (await Failure(request with { RequestId = Guid.NewGuid() })).Code);
    }
    [Fact]
    public async Task Changed_evidence_invalidates_context_but_same_creation_retry_still_returns_existing()
    {
        var clock = new FakeTime(Now); var request = await Request(pg, clock); var id = await Create(pg, clock, request);
        await using (var db = pg.CreateDb()) { (await db.Evidence.FirstAsync()).Body += "변경"; await db.SaveChangesAsync(); }
        Assert.Equal("SOURCE_CHANGED", (await Failure(request with { RequestId = Guid.NewGuid() })).Code);
        Assert.Equal(id, await Create(pg, clock, request));
    }
    [Fact]
    public async Task Concurrent_updates_preserve_one_winner_and_event_order()
    {
        var clock = new FakeTime(Now); var request = await Request(pg, clock); var id = await Create(pg, clock, request);
        uint version;
        await using (var db = pg.CreateDb()) version = (await db.ResponseTasks.SingleAsync()).Version;
        async Task<string> Change(string title)
        {
            await using var db = pg.CreateDb();
            try { await Service(db, clock).Update(id, new(version, title, "", null, "2026-12-21", null, null, null, null), "partner", default); return "ok"; }
            catch (ResponseTaskFailure e) { return e.Code; }
        }
        var results = await Task.WhenAll(Change("첫 변경"), Change("두 번째 변경"));
        Assert.Single(results, r => r == "ok"); Assert.Single(results, r => r == "TASK_CHANGED");
        await using var verify = pg.CreateDb();
        Assert.Equal(new[] { 1, 2 }, await verify.ResponseTaskEvents.OrderBy(e => e.Sequence).Select(e => e.Sequence).ToArrayAsync());
        Assert.Equal(2, (await verify.ResponseTasks.SingleAsync()).ReminderCycle);
    }
    [Fact]
    public async Task Listing_filters_and_detail_have_current_notices_and_snapshot_but_not_request_hash()
    {
        var clock = new FakeTime(Now); var request = await Request(pg, clock, "2026-12-13"); var id = await Create(pg, clock, request);
        await using var db = pg.CreateDb();
        var service = Service(db, clock);
        var list = JsonSerializer.SerializeToElement(await service.List(null, "labor", null, "overdue", 0, 50, "lawyer", default));
        Assert.Equal(1, list.GetProperty("total").GetInt32());
        Assert.Single(list.GetProperty("notices").EnumerateArray());
        var empty = JsonSerializer.SerializeToElement(await service.List(null, null, null, "undated", 0, 50, "lawyer", default));
        Assert.Empty(empty.GetProperty("tasks").EnumerateArray());
        var detail = ResponseTaskJson.Write(await service.Detail(id, "lawyer", default));
        Assert.Contains("bodySha256", detail); Assert.DoesNotContain("requestHash", detail);
        Assert.Contains("\"sequence\":1", detail);
        var sources = JsonSerializer.SerializeToElement(await service.Sources(null, 0, 20, default));
        Assert.Equal(1, sources.GetProperty("total").GetInt32());
    }
    [Fact]
    public async Task Api_roles_bad_inputs_and_cache_policy_are_enforced()
    {
        var clock = new FakeTime(Now); var request = await Request(pg, clock);
        Environment.SetEnvironmentVariable("DATABASE_URL", pg.ConnectionString);
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.ConfigureServices(s => { s.RemoveAll<TimeProvider>(); s.AddSingleton<TimeProvider>(clock); }));
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/response-tasks")).StatusCode);
        client.DefaultRequestHeaders.Add("X-Demo-Role", "admin");
        var list = await client.GetAsync("/api/response-tasks"); list.EnsureSuccessStatusCode();
        Assert.True(list.Headers.CacheControl?.NoStore);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/response-tasks", request)).StatusCode);
        client.DefaultRequestHeaders.Remove("X-Demo-Role"); client.DefaultRequestHeaders.Add("X-Demo-Role", "lawyer");
        var response = await client.PostAsJsonAsync("/api/response-tasks", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/response-tasks", request)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/response-tasks?state=2")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/response-tasks?limit=101")).StatusCode);
    }
}
