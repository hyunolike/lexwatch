using LexWatch.Api.Data;
using LexWatch.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace LexWatch.Api.ResponseTasks;

public static class ResponseTaskStorage
{
    // Same order and key as DemoSeeder: reset must not race task writes.
    public const long LockKey = 7461001;
    public static async Task Lock(LexWatchDb db, CancellationToken ct)
    {
        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '5s'", ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({LockKey})", ct);
    }
    public static void ConfigureResponseTasks(this ModelBuilder builder)
    {
        builder.Entity<ResponseTask>(e =>
        {
            e.ToTable("ResponseTasks");
            e.HasOne<GroupReview>().WithMany().HasForeignKey(t => t.GroupReviewId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(t => t.RequestId).IsUnique();
            e.HasIndex(t => new { t.State, t.DueOn, t.CreatedAt, t.Id });
            e.Property(t => t.Version).IsRowVersion();
            e.Property(t => t.State).HasConversion<string>().HasMaxLength(32);
            e.Property(t => t.RequestHash).HasMaxLength(64);
            e.Property(t => t.Title).HasMaxLength(160);
            e.Property(t => t.Description).HasMaxLength(2000);
            e.Property(t => t.ApplicationNote).HasMaxLength(1000);
            e.Property(t => t.CompletionNote).HasMaxLength(1000);
            e.Property(t => t.CompletionUrl).HasMaxLength(2000);
            e.Property(t => t.EvidenceJson).HasColumnType("jsonb");
        });
        builder.Entity<ResponseTaskEvent>(e =>
        {
            e.ToTable("ResponseTaskEvents");
            e.HasOne<ResponseTask>().WithMany().HasForeignKey(t => t.TaskId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(t => new { t.TaskId, t.Sequence }).IsUnique();
            e.Property(t => t.BeforeJson).HasColumnType("jsonb");
            e.Property(t => t.AfterJson).HasColumnType("jsonb");
        });
        builder.Entity<ResponseTaskNotice>(e =>
        {
            e.ToTable("ResponseTaskNotices");
            e.HasOne<ResponseTask>().WithMany().HasForeignKey(t => t.TaskId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(t => new { t.TaskId, t.ReminderCycle, t.Kind }).IsUnique();
        });
    }
}
