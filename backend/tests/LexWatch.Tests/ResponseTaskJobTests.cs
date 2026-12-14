using System.Net;
using System.Diagnostics;
using LexWatch.Api.ResponseTasks;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace LexWatch.Tests;

[Collection("pg")]
public class ResponseTaskJobTests(PostgresFixture pg) : IAsyncLifetime
{
    public Task InitializeAsync() => pg.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;
    [Fact]
    public async Task Job_token_is_required_even_for_admin_and_repeat_is_safe()
    {
        Environment.SetEnvironmentVariable("DATABASE_URL", pg.ConnectionString);
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) =>
            c.AddInMemoryCollection(new Dictionary<string, string?> { ["JOB_TOKEN"] = "response-test-token" })));
        using var client = factory.CreateClient(); client.DefaultRequestHeaders.Add("X-Demo-Role", "admin");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/jobs/response-task-reminders", null)).StatusCode);
        client.DefaultRequestHeaders.Add("X-Job-Token", "wrong");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/jobs/response-task-reminders", null)).StatusCode);
        client.DefaultRequestHeaders.Remove("X-Job-Token"); client.DefaultRequestHeaders.Add("X-Job-Token", "response-test-token");
        (await client.PostAsync("/jobs/response-task-reminders", null)).EnsureSuccessStatusCode();
        (await client.PostAsync("/jobs/response-task-reminders", null)).EnsureSuccessStatusCode();
    }
    [Fact]
    public async Task More_than_one_batch_is_checked_without_duplicate_notices()
    {
        var clock = new FakeTime(ResponseTaskTests.Now); var request = await ResponseTaskTests.Request(pg, clock);
        await using (var db = pg.CreateDb())
        {
            for (var i = 0; i < 1001; i++) db.ResponseTasks.Add(new() { GroupReviewId = request.ReviewId, RequestId = Guid.NewGuid(), Title = "가상 배치 업무", DueOn = new(2026, 12, 13) });
            await db.SaveChangesAsync();
        }
        await using (var db = pg.CreateDb())
        {
            var result = await new ResponseTaskReminders(db, clock).Run(default);
            Assert.True(result.Completed); Assert.Equal(1001, result.Checked); Assert.Equal(1001, result.Created);
        }
        await using var verify = pg.CreateDb();
        Assert.Equal(1001, await verify.ResponseTaskNotices.CountAsync());
    }

    private sealed class BatchBudgetTime : TimeProvider
    {
        private int reads;
        public override DateTimeOffset GetUtcNow() => ResponseTaskTests.Now;
        public override long GetTimestamp() => Interlocked.Increment(ref reads) <= 2 ? 0 : 31 * Stopwatch.Frequency;
    }
    [Fact]
    public async Task Time_budget_reports_only_committed_batch_and_retry_finishes_remaining_work()
    {
        var clock = new FakeTime(ResponseTaskTests.Now); var request = await ResponseTaskTests.Request(pg, clock);
        await using (var db = pg.CreateDb())
        {
            for (var i = 0; i < 1001; i++) db.ResponseTasks.Add(new() { GroupReviewId = request.ReviewId, RequestId = Guid.NewGuid(), Title = "가상 배치", DueOn = new(2026, 12, 13) });
            await db.SaveChangesAsync();
        }
        await using (var db = pg.CreateDb())
        {
            var result = await new ResponseTaskReminders(db, new BatchBudgetTime()).Run(default);
            Assert.False(result.Completed); Assert.Equal(1000, result.Checked); Assert.Equal(1000, result.Created);
        }
        await using (var db = pg.CreateDb())
        {
            var result = await new ResponseTaskReminders(db, clock).Run(default);
            Assert.True(result.Completed); Assert.Equal(1, result.Created);
            Assert.Equal(1001, await db.ResponseTaskNotices.CountAsync());
        }
    }
    [Fact]
    public async Task Caller_cancellation_does_not_report_success_or_create_notices()
    {
        await using var db = pg.CreateDb(); using var cancel = new CancellationTokenSource(); cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new ResponseTaskReminders(db, new FakeTime(ResponseTaskTests.Now)).Run(cancel.Token));
        Assert.Empty(await db.ResponseTaskNotices.ToListAsync());
    }
}
