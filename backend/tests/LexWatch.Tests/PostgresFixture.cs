using LexWatch.Api.Data;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Npgsql;
using System.Text.RegularExpressions;

namespace LexWatch.Tests;

public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer? _container;
    private readonly string? _override;

    public PostgresFixture()
    {
        if (Environment.GetEnvironmentVariable("LEXWATCH_TEST_DATABASE") is { } value)
            _override = ValidateOverride(value);
        else
            _container = new PostgreSqlBuilder("pgvector/pgvector:pg16").Build();
    }

    public static string ValidateOverride(string value)
    {
        var cs = new NpgsqlConnectionStringBuilder(value);
        if (!(cs.Host is "127.0.0.1" or "::1" or "localhost") ||
            !Regex.IsMatch(cs.Database ?? "", @"\Alexwatch_[a-z0-9_]+_test\z"))
            throw new ArgumentException("An isolated loopback test database is required.");
        return cs.ConnectionString;
    }

    public string ConnectionString => _override ?? _container!.GetConnectionString();

    public LexWatchDb CreateDb() => new(
        new DbContextOptionsBuilder<LexWatchDb>().UseNpgsql(ConnectionString, o => o.UseVector()).Options);

    public async Task InitializeAsync()
    {
        if (_container is not null) await _container.StartAsync();
        await using var db = CreateDb();
        await db.Database.MigrateAsync();
    }

    /// <summary>테스트마다 호출. 시드된 PracticeGroup 행은 유지하고 나머지 데이터를 비운다.</summary>
    public async Task ResetAsync()
    {
        await using var db = CreateDb();
        await db.Database.ExecuteSqlRawAsync("""
            TRUNCATE "LawChanges","WorkflowRuns","GroupReviews","StepRuns","Evidence","AgentToolCalls",
                     "MemoDrafts","CriticFindings","Approvals","Notifications","ChatQuotas","CollectLogs","ArticleChunks","AiUsageLogs","Bills","BillEvents","BillCollectLogs",
                     "IntakeRegistries","IntakeRequests","IntakeEvents","IntakeNotices","MailTrialAttempts",
                     "ResponseTasks","ResponseTaskEvents","ResponseTaskNotices" RESTART IDENTITY CASCADE;
            DELETE FROM "PracticeGroups" WHERE "Code" NOT IN ('labor','privacy','finance');
            UPDATE "PracticeGroups" SET "Embedding" = NULL;
            """);
    }

    public async Task DisposeAsync()
    {
        if (_container is not null) await _container.DisposeAsync();
    }
}

[CollectionDefinition("pg")]
public class PgCollection : ICollectionFixture<PostgresFixture>;
