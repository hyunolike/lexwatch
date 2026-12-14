using LexWatch.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace LexWatch.Api.ResponseTasks;

public class ResponseTaskReminders(LexWatchDb db, TimeProvider time)
{
    public async Task<(int Created, int Invalidated)> Reconcile(ResponseTask task, CancellationToken ct, List<ResponseTaskNotice>? loaded = null)
    {
        var today = ResponseTaskPolicy.Today(time);
        var notices = loaded ?? await db.ResponseTaskNotices.Where(n => n.TaskId == task.Id).ToListAsync(ct);
        var invalidated = 0;
        foreach (var notice in notices.Where(n => n.InvalidatedAt is null && !ResponseTaskPolicy.Current(n, task, today)))
        { notice.InvalidatedAt = time.GetUtcNow(); invalidated++; }
        var kind = ResponseTaskPolicy.NoticeKind(task, today);
        if (kind is null || notices.Any(n => n.ReminderCycle == task.ReminderCycle && n.Kind == kind)) return (0, invalidated);
        db.ResponseTaskNotices.Add(new() { TaskId = task.Id, DueOn = task.DueOn!.Value, ReminderCycle = task.ReminderCycle,
            Kind = kind, CreatedAt = time.GetUtcNow() });
        return (1, invalidated);
    }

    public async Task<ReminderResult> Run(CancellationToken ct)
    {
        var began = time.GetTimestamp();
        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(30), time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, budget.Token);
        var token = linked.Token;
        var checkedCount = 0; var created = 0; var invalidated = 0;
        Guid? cursor = null;
        try
        {
            var last = await db.ResponseTasks.AsNoTracking().OrderByDescending(t => t.Id).Select(t => (Guid?)t.Id).FirstOrDefaultAsync(token);
            if (last is null) return new(0, 0, 0, true);
            while (true)
            {
                if (time.GetElapsedTime(began) >= TimeSpan.FromSeconds(30)) return new(checkedCount, created, invalidated, false);
                await using var tx = await db.Database.BeginTransactionAsync(token);
                await ResponseTaskStorage.Lock(db, token);
                var query = db.ResponseTasks.Where(t => t.Id.CompareTo(last.Value) <= 0);
                if (cursor is { } after) query = query.Where(t => t.Id.CompareTo(after) > 0);
                var batch = await query.OrderBy(t => t.Id).Take(1000).ToListAsync(token);
                var ids = batch.Select(t => t.Id).ToArray();
                var notices = (await db.ResponseTaskNotices.Where(n => ids.Contains(n.TaskId)).ToListAsync(token)).ToLookup(n => n.TaskId);
                var adds = 0; var removals = 0;
                foreach (var task in batch)
                {
                    token.ThrowIfCancellationRequested();
                    var result = await Reconcile(task, token, notices[task.Id].ToList());
                    adds += result.Created; removals += result.Invalidated;
                }
                await db.SaveChangesAsync(token);
                await tx.CommitAsync(token);
                checkedCount += batch.Count; created += adds; invalidated += removals;
                if (batch.Count < 1000) return new(checkedCount, created, invalidated, true);
                cursor = batch[^1].Id;
                db.ChangeTracker.Clear();
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { db.ChangeTracker.Clear(); return new(checkedCount, created, invalidated, false); }
    }
}
