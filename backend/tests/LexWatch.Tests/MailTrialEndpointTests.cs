using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LexWatch.Api.MailTrial;
using LexWatch.Api.Observability;
using LexWatch.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LexWatch.Tests;

[Collection("pg")]
public class MailTrialEndpointTests(PostgresFixture pg):IAsyncLifetime
{
    public Task InitializeAsync()=>pg.ResetAsync();
    public Task DisposeAsync()=>Task.CompletedTask;
    [Fact]
    public async Task Config_is_public_but_demo_role_gateway_origin_and_csrf_do_not_grant_a_session()
    {
        using var h=new MailTrialAuthHarness(pg.ConnectionString);using var guest=h.NewClient();
        guest.DefaultRequestHeaders.Remove("X-Mail-Trial-Gateway");guest.DefaultRequestHeaders.Add("X-Demo-Role","partner");
        Assert.Equal(HttpStatusCode.OK,(await guest.GetAsync("/api/mail-trial/config")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await guest.GetAsync("/api/mail-trial/session")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await h.Client.GetAsync("/api/mail-trial/session")).StatusCode);
        guest.DefaultRequestHeaders.Add("X-Mail-Trial-Gateway",h.Options.GatewayKey);guest.DefaultRequestHeaders.Remove("Origin");guest.DefaultRequestHeaders.Add("Origin","https://evil.example");
        Assert.Equal(HttpStatusCode.Forbidden,(await guest.PostAsync("/api/mail-trial/connect",null)).StatusCode);
        await h.Callback(await h.Start());
        Assert.Equal(HttpStatusCode.Forbidden,(await h.Client.PostAsJsonAsync("/api/mail-trial/send",new {requestId=Guid.NewGuid(),scenarioId="new-clear"})).StatusCode);
    }
    [Fact]
    public async Task Private_flow_rejects_extra_fields_and_logout_removes_current_session_only()
    {
        using var h=new MailTrialAuthHarness(pg.ConnectionString);await h.Callback(await h.Start());
        var session=await h.Client.GetFromJsonAsync<JsonElement>("/api/mail-trial/session");
        h.Client.DefaultRequestHeaders.Add("X-Mail-Trial-CSRF",session.GetProperty("csrf").GetString());
        Assert.Equal(HttpStatusCode.BadRequest,(await h.Client.PostAsJsonAsync("/api/mail-trial/send",new{requestId=Guid.NewGuid(),scenarioId="new-clear",to="outside@example.com"})).StatusCode);
        var send=await h.Client.PostAsJsonAsync("/api/mail-trial/send",new{requestId=Guid.NewGuid(),scenarioId="new-clear"});send.EnsureSuccessStatusCode();
        var data=await send.Content.ReadFromJsonAsync<JsonElement>();var id=data.GetProperty("id").GetGuid();Assert.Equal("Sent",data.GetProperty("mailState").GetString());
        var check=await h.Client.PostAsync($"/api/mail-trial/runs/{id}/check",null);check.EnsureSuccessStatusCode();
        Assert.Equal("Received",(await check.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("mailState").GetString());
        using var other=h.NewClient();await other.PostAsync("/api/mail-trial/logout",null); // Missing session/CSRF cannot log out this browser.
        Assert.Equal(HttpStatusCode.OK,(await h.Client.GetAsync("/api/mail-trial/runs")).StatusCode);
        (await h.Client.PostAsync("/api/mail-trial/logout",null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized,(await h.Client.GetAsync($"/api/mail-trial/runs/{id}")).StatusCode);
    }
    [Fact]
    public async Task Provider_401_deletes_browser_cookie_and_cannot_be_restored_by_refresh()
    {
        using var h=new MailTrialAuthHarness(pg.ConnectionString);await h.Callback(await h.Start());
        var session=await h.Client.GetFromJsonAsync<JsonElement>("/api/mail-trial/session");
        h.Client.DefaultRequestHeaders.Add("X-Mail-Trial-CSRF",session.GetProperty("csrf").GetString());
        h.Gateway.SendFailure=new(401,"GMAIL_RECONNECT_REQUIRED","다시 연결");
        var response=await h.Client.PostAsJsonAsync("/api/mail-trial/send",new{requestId=Guid.NewGuid(),scenarioId="new-clear"});
        Assert.Equal(HttpStatusCode.Unauthorized,response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"),v=>v.StartsWith("__Host-lw-mail=;") && v.Contains("expires=",StringComparison.OrdinalIgnoreCase));
        Assert.Equal(HttpStatusCode.Unauthorized,(await h.Client.GetAsync("/api/mail-trial/session")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await h.Client.PostAsJsonAsync("/api/mail-trial/send",new{requestId=Guid.NewGuid(),scenarioId="new-clear"})).StatusCode);
        await using var scope=h.Factory.Services.CreateAsyncScope();
        Assert.Single(await scope.ServiceProvider.GetRequiredService<LexWatchDb>().Set<MailTrialAttempt>().ToArrayAsync());
    }

    [Fact]
    public async Task Disabled_setup_preserves_virtual_demo_and_does_not_offer_connection()
    {
        using var h=new MailTrialAuthHarness(pg.ConnectionString);h.Options=h.Options with {Enabled=false};
        var config=await h.Client.GetFromJsonAsync<JsonElement>("/api/mail-trial/config");Assert.False(config.GetProperty("ready").GetBoolean());
        Assert.Equal(HttpStatusCode.ServiceUnavailable,(await h.Client.PostAsync("/api/mail-trial/connect",null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await h.Client.GetAsync("/health")).StatusCode);
    }
    [Fact]
    public void Private_requests_and_google_calls_are_excluded_from_application_traces()
    {
        Assert.False(Telemetry.ShouldTraceRequest("/api/mail-trial/oauth/callback"));Assert.False(Telemetry.ShouldTraceRequest("/api/mail-trial/runs"));
        Assert.False(Telemetry.ShouldTraceOutbound(new("https://gmail.googleapis.com/gmail/v1/users/me/messages")));
        Assert.False(Telemetry.ShouldTraceOutbound(new("https://oauth2.googleapis.com/token")));
        Assert.False(Telemetry.ShouldTraceOutbound(new("https://accounts.google.com/.well-known/openid-configuration")));
    }
}
