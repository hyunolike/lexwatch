using LexWatch.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace LexWatch.Api.Intake;

public class IntakeRegistry
{
    public string Id { get; set; } = "demo";
    public string DataJson { get; set; } = "{}";
    public uint Version { get; set; }
}
public class IntakeRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ScenarioId { get; set; } = "";
    public string Provider { get; set; } = "sample";
    public string Mailbox { get; set; } = "demo";
    public string MessageId { get; set; } = "";
    public string InputJson { get; set; } = "{}";
    public string CheckJson { get; set; } = "{}";
    public uint CheckedRegistryVersion { get; set; }
    public IntakeStatus Status { get; set; }
    public string? Owner { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public uint Version { get; set; }
}
public class IntakeEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public string Kind { get; set; } = "";
    public string? ReasonCode { get; set; }
    public string ActorRole { get; set; } = "";
    public string InputJson { get; set; } = "{}";
    public uint RegistryVersion { get; set; }
    public DateTimeOffset At { get; set; }
}
public class IntakeNotice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public string Audience { get; set; } = "";
    public string Kind { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
}
public static class IntakeStorage
{
    public const long LockKey = 7462001;
    public static void ConfigureIntake(this ModelBuilder b)
    {
        b.Entity<IntakeRegistry>(e => { e.ToTable("IntakeRegistries"); e.Property(x => x.DataJson).HasColumnType("jsonb"); e.Property(x=>x.Version).IsRowVersion(); });
        b.Entity<IntakeRequest>(e =>
        {
            e.ToTable("IntakeRequests"); e.HasIndex(x=>new{x.Provider,x.Mailbox,x.MessageId}).IsUnique();
            e.Property(x=>x.InputJson).HasColumnType("jsonb"); e.Property(x=>x.CheckJson).HasColumnType("jsonb");
            e.Property(x=>x.Status).HasConversion<string>(); e.Property(x=>x.Version).IsRowVersion();
        });
        b.Entity<IntakeEvent>(e => { e.ToTable("IntakeEvents"); e.Property(x=>x.InputJson).HasColumnType("jsonb"); e.HasOne<IntakeRequest>().WithMany().HasForeignKey(x=>x.RequestId).OnDelete(DeleteBehavior.Cascade); e.HasIndex(x=>new{x.RequestId,x.At}); });
        b.Entity<IntakeNotice>(e => { e.ToTable("IntakeNotices"); e.HasIndex(x=>new{x.RequestId,x.Audience,x.Kind}).IsUnique(); e.HasOne<IntakeRequest>().WithMany().HasForeignKey(x=>x.RequestId).OnDelete(DeleteBehavior.Cascade); });
    }
    // Caller owns the transaction. Lock order: DemoSeeder lock, then this lock; never reverse.
    public static async Task EnsureAsync(LexWatchDb db, bool reset, CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({LockKey})",ct);
        if(reset)
        {
            await db.Set<IntakeRequest>().ExecuteDeleteAsync(ct);
            await db.Set<IntakeRegistry>().ExecuteDeleteAsync(ct);
        }
        if(!await db.Set<IntakeRegistry>().AnyAsync(ct))
        {
            db.Set<IntakeRegistry>().Add(new(){DataJson=IntakeJson.Write(IntakeSamples.Registry)});
            await db.SaveChangesAsync(ct);
        }
    }
}
