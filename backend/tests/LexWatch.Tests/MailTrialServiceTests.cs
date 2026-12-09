using LexWatch.Api.Intake;
using LexWatch.Api.MailTrial;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LexWatch.Tests;

[Collection("pg")]
public class MailTrialServiceTests(PostgresFixture pg) : IAsyncLifetime
{
    private readonly FakeTime _time = new(new DateTimeOffset(2026,12,9,12,0,0,TimeSpan.Zero));
    private readonly MailTrialOptions _options = MailTrialSessionTests.Options();
    public Task InitializeAsync()=>pg.ResetAsync();
    public Task DisposeAsync()=>Task.CompletedTask;
    private MailTrialSessionStore Store()=>new(_time,_options,new EphemeralDataProtectionProvider());
    private MailTrialConnection Connect(MailTrialSessionStore store,string subject="same-account")=>store.Create(subject,"self@example.com","private-token",_time.GetUtcNow().AddHours(1));

    [Fact]
    public async Task Concurrent_reservations_enforce_ten_attempts_and_only_hashes_are_persisted()
    {
        var account=_options.Hash("account","same-account");
        var results=await Task.WhenAll(Enumerable.Range(0,16).Select(async _=>
        {
            await using var db=pg.CreateDb();
            try {await new MailTrialQuota(db,_time,_options).ReserveAsync(account,Guid.NewGuid(),default);return true;}
            catch(MailTrialFailure e) {Assert.Equal("MAIL_TRIAL_DAILY_LIMIT",e.Code);return false;}
        }));
        Assert.Equal(10,results.Count(x=>x));
        await using var check=pg.CreateDb();var rows=await check.Set<MailTrialAttempt>().ToArrayAsync();
        Assert.Equal(10,rows.Length);Assert.All(rows,r=>{Assert.Equal(64,r.AccountHash.Length);Assert.Equal(64,r.RequestHash.Length);});
        Assert.Equal(new[]{"AccountHash","At","RequestHash"},check.Model.FindEntityType(typeof(MailTrialAttempt))!.GetProperties().Select(x=>x.Name).Order().ToArray());
    }

    [Fact]
    public async Task A_request_is_reserved_once_across_sessions_and_old_hashes_are_removed()
    {
        var id=Guid.NewGuid();var account=_options.Hash("account","same-account");
        async Task<bool> Reserve()
        {
            await using var db=pg.CreateDb();
            try {await new MailTrialQuota(db,_time,_options).ReserveAsync(account,id,default);return true;}
            catch(MailTrialFailure e) {Assert.Equal("MAIL_TRIAL_REQUEST_USED",e.Code);return false;}
        }
        var result=await Task.WhenAll(Reserve(),Reserve());Assert.Single(result,x=>x);
        Assert.False(await Reserve());
        _time.Now+=TimeSpan.FromHours(25);Assert.True(await Reserve());
        await using var check=pg.CreateDb();Assert.Single(await check.Set<MailTrialAttempt>().ToArrayAsync());
    }

    [Fact]
    public async Task Duplicate_send_is_once_and_receipt_creates_one_private_intake_and_notice()
    {
        var store=Store();var session=Connect(store).Session;var other=Connect(store).Session;var gateway=new TrialGateway();
        await using var db=pg.CreateDb();var service=new MailTrialService(new(db,_time,_options),_time,gateway);
        var request=Guid.NewGuid();var sent=await service.SendAsync(session,request,"client-update",default);
        Assert.Equal("Sent",sent.MailState);Assert.Null(sent.Intake);
        Assert.Equal(sent.Id,(await service.SendAsync(session,request,"client-update",default)).Id);Assert.Equal(1,gateway.Sends);
        Assert.Equal(404,Assert.Throws<MailTrialFailure>(()=>service.Detail(other,sent.Id)).Status);
        Assert.Null((await service.CheckAsync(session,sent.Id,default)).Intake);
        _time.Now+=TimeSpan.FromSeconds(15);gateway.Receipt="separate-inbox-id";
        var received=await service.CheckAsync(session,sent.Id,default);
        Assert.Equal("Received",received.MailState);Assert.Equal("Assigned",received.Intake!.Status);
        await service.CheckAsync(session,sent.Id,default);
        Assert.Single(service.List(session).Notices);Assert.Single(received.Intake.Events);
        Assert.Equal(0,await db.Set<IntakeRequest>().CountAsync());
        await using(var tx=await db.Database.BeginTransactionAsync()) {await IntakeStorage.EnsureAsync(db,true,default);await tx.CommitAsync();}
        Assert.Equal("Received",service.Detail(session,sent.Id).MailState);
        Assert.Single(await db.Set<MailTrialAttempt>().ToArrayAsync());
        var notice=service.List(session).Notices.Single();await service.ReadAsync(session,notice.Id,default);
        Assert.NotNull(service.List(session).Notices.Single().ReadAt);Assert.Equal("Assigned",service.Detail(session,sent.Id).Intake!.Status);
        await service.CompleteAsync(session,sent.Id,received.Intake.Version,default);
        Assert.Equal("Completed",service.Detail(session,sent.Id).Intake!.Status);
    }

    [Fact]
    public async Task Unknown_send_can_be_recovered_without_resending_and_reconnect_cannot_reuse_request()
    {
        var store=Store();var session=Connect(store).Session;var gateway=new TrialGateway {SendFailure=new(502,"GMAIL_SEND_UNKNOWN","결과 미확인",true)};
        await using var db=pg.CreateDb();var service=new MailTrialService(new(db,_time,_options),_time,gateway);var key=Guid.NewGuid();
        var run=await service.SendAsync(session,key,"new-clear",default);Assert.Equal("SendUnknown",run.MailState);
        Assert.Null(run.Intake);Assert.Equal(run.Id,(await service.SendAsync(session,key,"new-clear",default)).Id);
        gateway.Receipt="inbox-copy";run=await service.CheckAsync(session,run.Id,default);
        Assert.Equal("Received",run.MailState);Assert.Equal(1,gateway.Sends);
        var reconnected=Connect(store).Session;
        var error=await Assert.ThrowsAsync<MailTrialFailure>(()=>service.SendAsync(reconnected,key,"new-clear",default));
        Assert.Equal("MAIL_TRIAL_REQUEST_USED",error.Code);Assert.Empty(service.List(reconnected).Runs);Assert.Equal(1,gateway.Sends);
    }

    [Fact]
    public async Task Logout_during_send_never_restores_the_session_or_resends()
    {
        var store=Store();var connection=Connect(store);var entered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gateway=new TrialGateway {BeforeSend=async()=>{entered.SetResult();await release.Task;}};
        await using var db=pg.CreateDb();var service=new MailTrialService(new(db,_time,_options),_time,gateway);
        var sending=service.SendAsync(connection.Session,Guid.NewGuid(),"new-clear",default);await entered.Task;
        var busy=await Assert.ThrowsAsync<MailTrialFailure>(()=>service.SendAsync(connection.Session,Guid.NewGuid(),"new-clear",default));
        Assert.Equal("MAIL_TRIAL_BUSY",busy.Code);
        store.Remove(connection.Cookie);release.SetResult();
        Assert.Equal(401,(await Assert.ThrowsAsync<MailTrialFailure>(()=>sending)).Status);
        Assert.Null(store.Resolve(connection.Cookie));Assert.Equal(1,gateway.Sends);
        Assert.Throws<MailTrialFailure>(()=>service.List(connection.Session));
    }

    [Theory]
    [InlineData("same-matter-opponent")]
    [InlineData("other-matter-opponent")]
    [InlineData("missing-opponent")]
    public async Task Restricted_or_incomplete_intake_cannot_be_cleared(string scenario)
    {
        var session=Connect(Store()).Session;var gateway=new TrialGateway {Receipt="inbox"};
        await using var db=pg.CreateDb();var service=new MailTrialService(new(db,_time,_options),_time,gateway);
        var sent=await service.SendAsync(session,Guid.NewGuid(),scenario,default);var run=await service.CheckAsync(session,sent.Id,default);
        var error=await Assert.ThrowsAsync<MailTrialFailure>(()=>service.DecideAsync(session,run.Id,run.Intake!.Version,"clear","no_hits_reviewed",default));
        Assert.Equal("RESTRICTION_HOLD",error.Code);Assert.DoesNotContain(service.List(session).Notices,n=>n.Kind=="assigned");
    }

    [Fact]
    public async Task Fictional_identity_proof_correction_and_review_are_enforced()
    {
        var session=Connect(Store()).Session;var gateway=new TrialGateway {Receipt="inbox"};
        await using var db=pg.CreateDb();var service=new MailTrialService(new(db,_time,_options),_time,gateway);
        var sent=await service.SendAsync(session,Guid.NewGuid(),"ambiguous-name",default);var run=await service.CheckAsync(session,sent.Id,default);
        var version=run.Intake!.Version;
        Assert.Equal("IDENTITY_UNVERIFIED",(await Assert.ThrowsAsync<MailTrialFailure>(()=>service.PartiesAsync(session,run.Id,version,"kim-2","saebit",null,default))).Code);
        run=await service.PartiesAsync(session,run.Id,version,"kim-1","saebit",null,default);
        Assert.Equal("NeedsReview",run.Intake!.Status);
        Assert.Equal("REQUEST_CHANGED",(await Assert.ThrowsAsync<MailTrialFailure>(()=>service.DecideAsync(session,run.Id,version,"clear","no_hits_reviewed",default))).Code);
        run=await service.DecideAsync(session,run.Id,run.Intake.Version,"clear","no_hits_reviewed",default);
        Assert.Equal("Assigned",run.Intake!.Status);Assert.Single(service.List(session).Notices,n=>n.Kind=="assigned");
    }

    [Fact]
    public async Task Disabling_Gmail_does_not_disable_expired_attempt_cleanup()
    {
        await using(var db=pg.CreateDb())
        {
            db.Add(new MailTrialAttempt {AccountHash=_options.Hash("account","old"),RequestHash=_options.Hash("request","old"),At=_time.GetUtcNow().AddHours(-25)});
            await db.SaveChangesAsync();
        }
        await using var services=new ServiceCollection().AddScoped(_=>pg.CreateDb()).AddSingleton<TimeProvider>(_time).AddSingleton(_options with {Enabled=false}).AddScoped<MailTrialQuota>().BuildServiceProvider();
        var worker=new MailTrialCleanup(Store(),services.GetRequiredService<IServiceScopeFactory>());
        await worker.SweepOnceAsync(default);
        await using var check=pg.CreateDb();Assert.Empty(await check.Set<MailTrialAttempt>().ToArrayAsync());
    }

    [Fact]
    public async Task Gmail_401_invalidates_server_session_before_any_further_quota_reservation()
    {
        var store=Store();var connection=Connect(store);var gateway=new TrialGateway {SendFailure=new(401,"GMAIL_RECONNECT_REQUIRED","만료")};
        await using var db=pg.CreateDb();var service=new MailTrialService(new(db,_time,_options),_time,gateway);
        await Assert.ThrowsAsync<MailTrialFailure>(()=>service.SendAsync(connection.Session,Guid.NewGuid(),"new-clear",default));
        Assert.Null(store.Resolve(connection.Cookie));
        Assert.Equal(401,(await Assert.ThrowsAsync<MailTrialFailure>(()=>service.SendAsync(connection.Session,Guid.NewGuid(),"new-clear",default))).Status);
        Assert.Single(await db.Set<MailTrialAttempt>().ToArrayAsync());
    }

    [Fact]
    public async Task Receipt_401_also_closes_the_server_connection()
    {
        var store=Store();var connection=Connect(store);var gateway=new TrialGateway();
        await using var db=pg.CreateDb();var service=new MailTrialService(new(db,_time,_options),_time,gateway);
        var sent=await service.SendAsync(connection.Session,Guid.NewGuid(),"new-clear",default);
        gateway.FindFailure=new(401,"GMAIL_RECONNECT_REQUIRED","만료");
        await Assert.ThrowsAsync<MailTrialFailure>(()=>service.CheckAsync(connection.Session,sent.Id,default));
        Assert.Null(store.Resolve(connection.Cookie));Assert.Throws<MailTrialFailure>(()=>service.List(connection.Session));
    }

    [Fact]
    public async Task Failed_send_counts_as_an_attempt_and_cannot_create_intake()
    {
        var session=Connect(Store()).Session;var gateway=new TrialGateway {SendFailure=new(403,"GMAIL_ACCESS_DENIED","권한 없음")};
        await using var db=pg.CreateDb();var service=new MailTrialService(new(db,_time,_options),_time,gateway);
        var sent=await service.SendAsync(session,Guid.NewGuid(),"new-clear",default);
        Assert.Equal("Failed",sent.MailState);Assert.Null(sent.Intake);
        Assert.Equal("MAIL_TRIAL_NOT_CHECKABLE",(await Assert.ThrowsAsync<MailTrialFailure>(()=>service.CheckAsync(session,sent.Id,default))).Code);
        Assert.Single(await db.Set<MailTrialAttempt>().ToArrayAsync());
    }
}

internal sealed class TrialGateway : IGmailTrialGateway
{
    public int Sends;public string? Receipt;public MailTrialFailure? SendFailure;public MailTrialFailure? FindFailure;public Func<Task>? BeforeSend;
    public async Task<string> SendAsync(string token,MailTrialMessage message,CancellationToken ct)
    {Interlocked.Increment(ref Sends);if(BeforeSend is not null)await BeforeSend();if(SendFailure is not null)throw SendFailure;return "sent-only";}
    public Task<string?> FindInboxAsync(string token,MailTrialMessage message,string? sentId,CancellationToken ct)=>FindFailure is {} failure?Task.FromException<string?>(failure):Task.FromResult(Receipt);
}
