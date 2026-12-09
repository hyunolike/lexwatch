using LexWatch.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace LexWatch.Api.MailTrial;

public sealed class MailTrialQuota(LexWatchDb db, TimeProvider time, MailTrialOptions options)
{
    public async Task<int> ReserveAsync(string accountHash, Guid requestId, CancellationToken ct)
    {
        if (requestId == Guid.Empty) throw new MailTrialFailure(400,"INVALID_REQUEST","요청 식별자가 필요합니다.");
        var requestHash=options.Hash("request",requestId.ToString("N"));
        var now=time.GetUtcNow();var day=new DateTimeOffset(now.UtcDateTime.Date,TimeSpan.Zero);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        // Per-account serialization works across browsers, processes and reconnects.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({accountHash}, 7462002))",ct);
        await db.Set<MailTrialAttempt>().Where(x=>x.AccountHash==accountHash && x.At<=now.AddHours(-24)).ExecuteDeleteAsync(ct);
        if(await db.Set<MailTrialAttempt>().AnyAsync(x=>x.AccountHash==accountHash && x.RequestHash==requestHash,ct))
            throw new MailTrialFailure(409,"MAIL_TRIAL_REQUEST_USED","이 발송 요청은 이미 사용됐습니다. 이전 메일이 도착했는지 Gmail에서 확인해 주세요.");
        var count=await db.Set<MailTrialAttempt>().CountAsync(x=>x.AccountHash==accountHash && x.At>=day,ct);
        if(count>=MailTrialOptions.DailyAttempts) throw new MailTrialFailure(429,"MAIL_TRIAL_DAILY_LIMIT","오늘의 발송 시도 10회를 모두 사용했습니다. UTC 기준 다음 날 다시 체험할 수 있습니다.");
        db.Add(new MailTrialAttempt {AccountHash=accountHash,RequestHash=requestHash,At=now});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return MailTrialOptions.DailyAttempts-count-1;
    }
    public async Task<int> RemainingAsync(string accountHash,CancellationToken ct)
    {
        var day=new DateTimeOffset(time.GetUtcNow().UtcDateTime.Date,TimeSpan.Zero);
        return Math.Max(0,MailTrialOptions.DailyAttempts-await db.Set<MailTrialAttempt>().CountAsync(x=>x.AccountHash==accountHash && x.At>=day,ct));
    }
    public Task<int> CleanupAsync(CancellationToken ct) => db.Set<MailTrialAttempt>().Where(x=>x.At<=time.GetUtcNow().AddHours(-24)).ExecuteDeleteAsync(ct);
}
