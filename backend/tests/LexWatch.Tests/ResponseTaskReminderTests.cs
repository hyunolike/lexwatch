using LexWatch.Api.Data.Entities;
using LexWatch.Api.Demo;
using LexWatch.Api.ResponseTasks;
using Microsoft.EntityFrameworkCore;

namespace LexWatch.Tests;

[Collection("pg")]
public class ResponseTaskReminderTests(PostgresFixture pg) : IAsyncLifetime
{
    public Task InitializeAsync() => pg.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;
    [Fact]
    public async Task Deadline_change_completion_reopen_and_read_have_distinct_effects()
    {
        var clock = new FakeTime(ResponseTaskTests.Now); var request = await ResponseTaskTests.Request(pg, clock);
        var id = await ResponseTaskTests.Create(pg, clock, request);
        await using (var db = pg.CreateDb())
        {
            var notice = await db.ResponseTaskNotices.SingleAsync();
            var version = (await db.ResponseTasks.SingleAsync()).Version;
            await ResponseTaskTests.Service(db, clock).ReadNotice(notice.Id, "lawyer", default);
            Assert.Equal(version, (await db.ResponseTasks.AsNoTracking().SingleAsync()).Version);
        }
        await using (var db = pg.CreateDb())
        {
            var task = await db.ResponseTasks.SingleAsync();
            await ResponseTaskTests.Service(db, clock).Transition(id, new(task.Version, "Completed", null, "규정 확인 완료", null), "lawyer", default);
            Assert.DoesNotContain(await db.ResponseTaskNotices.ToListAsync(), n => n.InvalidatedAt is null);
        }
        await using (var db = pg.CreateDb())
        {
            var task = await db.ResponseTasks.SingleAsync();
            await ResponseTaskTests.Service(db, clock).Transition(id, new(task.Version, "Todo", "재확인", null, null), "partner", default);
            Assert.Null(task.CompletionNote); Assert.Null(task.CompletedAt);
            Assert.Equal(2, task.ReminderCycle);
            var result = await new ResponseTaskReminders(db, clock).Run(default);
            Assert.Equal(0, result.Created);
        }
        await using var verify = pg.CreateDb();
        Assert.Equal(2, await verify.ResponseTaskNotices.CountAsync());
        Assert.Equal(3, await verify.ResponseTaskEvents.CountAsync());
        Assert.Equal("규정 확인 완료", System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>((await verify.ResponseTaskEvents.SingleAsync(e => e.Sequence == 2)).AfterJson).GetProperty("completionNote").GetString());
        Assert.Equal(ReviewStatus.Approved, (await verify.GroupReviews.SingleAsync()).Status);
    }
    [Fact]
    public async Task Yesterday_notice_is_hidden_before_scheduler_and_overdue_is_not_duplicated()
    {
        var clock = new FakeTime(ResponseTaskTests.Now); var request = await ResponseTaskTests.Request(pg, clock, "2026-12-14");
        await ResponseTaskTests.Create(pg, clock, request);
        clock.Now = clock.Now.AddDays(1);
        await using var db = pg.CreateDb();
        var notice = await db.ResponseTaskNotices.SingleAsync(); var task = await db.ResponseTasks.SingleAsync();
        Assert.False(ResponseTaskPolicy.Current(notice, task, ResponseTaskPolicy.Today(clock)));
        var first = await new ResponseTaskReminders(db, clock).Run(default);
        Assert.Equal(1, first.Created); Assert.Equal(1, first.Invalidated);
        var second = await new ResponseTaskReminders(db, clock).Run(default);
        Assert.Equal(0, second.Created); Assert.Equal(0, second.Invalidated);
    }
    [Fact]
    public async Task Reset_removes_demo_tasks_but_preserves_actual_review_and_startup_seed_does_not_reset_tasks()
    {
        var clock = new FakeTime(ResponseTaskTests.Now); var request = await ResponseTaskTests.Request(pg, clock);
        await ResponseTaskTests.Create(pg, clock, request);
        await using (var db = pg.CreateDb()) { await new DemoSeeder(db, clock).SeedIfEmptyAsync(); Assert.Single(await db.ResponseTasks.ToListAsync()); }
        await using (var db = pg.CreateDb()) await new DemoSeeder(db, clock).ResetAsync();
        await using var verify = pg.CreateDb();
        Assert.Empty(await verify.ResponseTasks.ToListAsync()); Assert.Empty(await verify.ResponseTaskEvents.ToListAsync()); Assert.Empty(await verify.ResponseTaskNotices.ToListAsync());
        Assert.Equal(ReviewStatus.Approved, (await verify.GroupReviews.SingleAsync(g => g.Id == request.ReviewId)).Status);
    }
}
