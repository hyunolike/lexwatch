using LexWatch.Api.ResponseTasks;
using Microsoft.EntityFrameworkCore;

namespace LexWatch.Tests;

[Collection("pg")]
public class ResponseTaskStorageTests(PostgresFixture pg) : IAsyncLifetime
{
    public Task InitializeAsync() => pg.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;
    [Fact]
    public async Task Migration_has_no_pending_changes_and_cascade_keeps_review_graph_consistent()
    {
        var clock = new FakeTime(ResponseTaskTests.Now); var request = await ResponseTaskTests.Request(pg, clock);
        await ResponseTaskTests.Create(pg, clock, request);
        await using var db = pg.CreateDb();
        Assert.False(db.Database.HasPendingModelChanges());
        await db.GroupReviews.Where(g => g.Id == request.ReviewId).ExecuteDeleteAsync();
        Assert.Empty(await db.ResponseTasks.ToListAsync()); Assert.Empty(await db.ResponseTaskNotices.ToListAsync()); Assert.Empty(await db.ResponseTaskEvents.ToListAsync());
    }
    [Fact]
    public async Task Event_constraint_failure_rolls_back_task_and_new_event_together()
    {
        var clock = new FakeTime(ResponseTaskTests.Now); var request = await ResponseTaskTests.Request(pg, clock);
        var id = await ResponseTaskTests.Create(pg, clock, request);
        await using (var db = pg.CreateDb())
        {
            // Reserve next sequence to force the event insert to fail after the update is attempted.
            db.ResponseTaskEvents.Add(new() { TaskId = id, Sequence = 2, AfterJson = "{}", ActorRole = "lawyer" });
            await db.SaveChangesAsync();
        }
        await using (var db = pg.CreateDb())
        {
            var task = await db.ResponseTasks.SingleAsync();
            await Assert.ThrowsAsync<DbUpdateException>(() => ResponseTaskTests.Service(db, clock).Transition(id,
                new(task.Version, "InProgress", null, null, null), "lawyer", default));
        }
        await using var verify = pg.CreateDb();
        Assert.Equal(ResponseTaskState.Todo, (await verify.ResponseTasks.SingleAsync()).State);
        Assert.Equal(2, await verify.ResponseTaskEvents.CountAsync());
    }
    [Fact]
    public async Task Reset_and_create_serialize_without_orphaned_history_or_notice()
    {
        var clock = new FakeTime(ResponseTaskTests.Now); var request = await ResponseTaskTests.Request(pg, clock);
        await using var gate = pg.CreateDb(); await using var tx = await gate.Database.BeginTransactionAsync();
        await ResponseTaskStorage.Lock(gate, default);
        async Task Reset()
        { await using var db = pg.CreateDb(); await new LexWatch.Api.Demo.DemoSeeder(db, clock).ResetAsync(); }
        var reset = Reset(); var create = ResponseTaskTests.Create(pg, clock, request);
        await tx.CommitAsync(); await Task.WhenAll(reset, create);
        await using var verify = pg.CreateDb();
        var count = await verify.ResponseTasks.CountAsync();
        Assert.Equal(count, await verify.ResponseTaskEvents.CountAsync()); Assert.Equal(count, await verify.ResponseTaskNotices.CountAsync());
        Assert.True(count is 0 or 1);
    }
}
