using System.Text.Json;
using LexWatch.Api.MailTrial;
using Microsoft.AspNetCore.DataProtection;

namespace LexWatch.Tests;

public class MailTrialSessionTests
{
    internal static MailTrialOptions Options() => new()
    {
        Enabled=true, Origin="https://web.example", GatewayKey=Convert.ToBase64String(new byte[32]),
        AccountKey=Convert.ToBase64String(Enumerable.Repeat((byte)7,32).ToArray()),
        GoogleClientId="mail-test.apps.googleusercontent.com", GoogleClientSecret="test-only-client-secret",
        AllowedEmails=["self@example.com"],
    };
    private static MailTrialSessionStore Store(FakeTime time) => new(time,Options(),new EphemeralDataProtectionProvider());

    [Fact]
    public void Sessions_expire_at_twenty_minutes_or_provider_expiry()
    {
        var time=new FakeTime(DateTimeOffset.UtcNow); var store=Store(time);
        var first=store.Create("google-subject","self@example.com","secret-google-token",time.GetUtcNow().AddHours(1));
        Assert.Same(first.Session,store.Resolve(first.Cookie));
        Assert.Equal(time.GetUtcNow().AddMinutes(20),first.Session.ExpiresAt);
        Assert.Equal("secret-google-token",first.Session.Token());
        var second=store.Create("subject2","self@example.com","other-token",time.GetUtcNow().AddMinutes(2));
        time.Now+=TimeSpan.FromMinutes(2);
        Assert.Null(store.Resolve(second.Cookie));
        time.Now+=TimeSpan.FromMinutes(18);
        Assert.Null(store.Resolve(first.Cookie));
        Assert.False(first.Session.Active);
        Assert.Throws<MailTrialFailure>(()=>first.Session.Token());
    }

    [Fact]
    public void Same_google_account_has_independent_cookie_and_csrf_and_logout()
    {
        var time=new FakeTime(DateTimeOffset.UtcNow);var store=Store(time);
        var a=store.Create("same-sub","self@example.com","token-a",time.GetUtcNow().AddHours(1));
        var b=store.Create("same-sub","self@example.com","token-b",time.GetUtcNow().AddHours(1));
        Assert.NotEqual(a.Cookie,b.Cookie);Assert.NotEqual(a.Session.Csrf,b.Session.Csrf);
        Assert.Equal(a.Session.AccountHash,b.Session.AccountHash);
        Assert.False(a.Session.CheckCsrf(b.Session.Csrf));Assert.True(a.Session.CheckCsrf(a.Session.Csrf));
        store.Remove(a.Cookie);store.Remove(a.Cookie);
        Assert.Null(store.Resolve(a.Cookie));Assert.False(a.Session.Active);
        Assert.Same(b.Session,store.Resolve(b.Cookie));Assert.False(a.Session.CheckCsrf(a.Session.Csrf));
        Assert.True(a.Session.Lifetime.IsCancellationRequested);
    }

    [Fact]
    public void Restart_invalidates_old_session_and_json_contains_no_google_token()
    {
        var time=new FakeTime(DateTimeOffset.UtcNow);var store=Store(time);
        var result=store.Create("google-subject","self@example.com","never-serialize-this-token",time.GetUtcNow().AddHours(1));
        Assert.DoesNotContain("never-serialize",JsonSerializer.Serialize(result.Session));
        Assert.DoesNotContain("google-subject",result.Session.AccountHash);
        Assert.Null(Store(time).Resolve(result.Cookie));
        Assert.Null(store.Resolve("invalid-cookie"));
    }

    [Fact]
    public void Capacity_is_bounded_and_expired_slots_are_reclaimed()
    {
        var time=new FakeTime(DateTimeOffset.UtcNow);var store=Store(time);
        for(int i=0;i<100;i++) store.Create(i.ToString(),"self@example.com","token",time.GetUtcNow().AddHours(1));
        Assert.Equal(429,Assert.Throws<MailTrialFailure>(()=>store.Create("overflow","self@example.com","token",time.GetUtcNow().AddHours(1))).Status);
        time.Now+=TimeSpan.FromMinutes(20);store.Sweep();
        Assert.NotNull(store.Create("new","self@example.com","token",time.GetUtcNow().AddHours(1)));
    }
}
