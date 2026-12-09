using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using System.Diagnostics;
using LexWatch.Api.MailTrial;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace LexWatch.Tests;

[Collection("pg")]
public class MailTrialAuthTests(PostgresFixture pg)
{
    [Fact]
    public async Task Actual_framework_cookies_pass_the_typescript_Bff_and_create_a_session()
    {
        using var h=new MailTrialAuthHarness(pg.ConnectionString,network:true);
        var root=new DirectoryInfo(AppContext.BaseDirectory);
        while(root is not null && !Directory.Exists(Path.Combine(root.FullName,"web")))root=root.Parent;
        Assert.NotNull(root);
        var start=new ProcessStartInfo("node") {RedirectStandardOutput=true,RedirectStandardError=true};
        start.ArgumentList.Add("--experimental-strip-types");start.ArgumentList.Add(Path.Combine(root.FullName,"web/scripts/mail-trial-oidc-roundtrip.mjs"));
        start.Environment["TRIAL_TEST_ORIGIN"]=h.Options.Origin;start.Environment["TRIAL_TEST_GATEWAY"]=h.Options.GatewayKey;
        start.Environment["TRIAL_TEST_UPSTREAM"]=h.Factory.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var child=Process.Start(start)!;var output=child.StandardOutput.ReadToEndAsync();var error=child.StandardError.ReadToEndAsync();
        await child.WaitForExitAsync(new CancellationTokenSource(TimeSpan.FromSeconds(30)).Token);
        Assert.True(child.ExitCode==0,await error);Assert.Contains("\"sessionStatus\":200",await output);
    }
    [Fact]
    public async Task Valid_code_uses_pkce_fixed_callback_and_only_an_opaque_cookie()
    {
        using var h=new MailTrialAuthHarness(pg.ConnectionString);
        var challenge=await h.Start();
        Assert.Equal("code",challenge["response_type"]);Assert.Equal("query",challenge.GetValueOrDefault("response_mode","query"));
        Assert.Equal("S256",challenge["code_challenge_method"]);Assert.False(challenge.ContainsKey("access_type") && challenge["access_type"]=="offline");
        Assert.Equal(h.Options.CallbackUri,challenge["redirect_uri"]);
        var callback=await h.Callback(challenge);
        Assert.Equal(HttpStatusCode.Redirect,callback.StatusCode);Assert.Equal("/intake?mode=real",callback.Headers.Location!.OriginalString);
        Assert.Equal(1,h.Exchanges);Assert.True(h.VerifierWasPresent);
        var cookies=string.Join(";",callback.Headers.GetValues("Set-Cookie"));
        Assert.Contains("__Host-lw-mail=",cookies);Assert.Contains("httponly",cookies.ToLowerInvariant());Assert.Contains("secure",cookies.ToLowerInvariant());
        Assert.DoesNotContain("private-google",cookies);Assert.DoesNotContain("self@example.com",cookies);
        var session=await h.Client.GetAsync("/api/mail-trial/session");session.EnsureSuccessStatusCode();
        var text=await session.Content.ReadAsStringAsync();Assert.DoesNotContain("private-google",text);Assert.Contains("self@example.com",text);
        Assert.Equal("no-store",session.Headers.CacheControl!.ToString());
        // The correlation/nonce cookies have been consumed, so replay creates no new session.
        h.Fault="replay";var replay=await h.Callback(challenge);Assert.Contains("mail_error=",replay.Headers.Location!.OriginalString);
        Assert.DoesNotContain(replay.Headers.TryGetValues("Set-Cookie",out var values)?values:[],v=>v.StartsWith("__Host-lw-mail="));
    }

    [Theory]
    [InlineData("state")]
    [InlineData("nonce")]
    [InlineData("audience")]
    [InlineData("issuer")]
    [InlineData("expired")]
    [InlineData("signature")]
    [InlineData("unverified")]
    [InlineData("email")]
    [InlineData("scope")]
    public async Task Invalid_oauth_response_never_creates_a_private_session(string fault)
    {
        using var h=new MailTrialAuthHarness(pg.ConnectionString){Fault=fault};var challenge=await h.Start();
        if(fault=="state")challenge["state"]="invalid-state";
        var response=await h.Callback(challenge);
        Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);Assert.Contains("mail_error=",response.Headers.Location!.OriginalString);
        Assert.DoesNotContain("private-google",response.Headers.Location.OriginalString);
        if(fault is "email" or "unverified" or "scope")Assert.Contains("connection_denied",response.Headers.Location.OriginalString);
        else Assert.NotNull(h.RemoteFailure);
        Assert.Equal(HttpStatusCode.Unauthorized,(await h.Client.GetAsync("/api/mail-trial/session")).StatusCode);
    }

    [Fact]
    public async Task A_second_browser_cannot_consume_the_first_browsers_callback()
    {
        using var h=new MailTrialAuthHarness(pg.ConnectionString);var challenge=await h.Start();
        using var other=h.NewClient();var response=await other.GetAsync(h.CallbackPath(challenge));
        Assert.Contains("mail_error=",response.Headers.Location!.OriginalString);
        Assert.Equal(0,h.Exchanges);Assert.Equal(HttpStatusCode.Unauthorized,(await other.GetAsync("/api/mail-trial/session")).StatusCode);
    }
}

internal sealed class MailTrialAuthHarness : IDisposable
{
    private readonly RSA _rsa=RSA.Create(2048);
    private string _nonce="";
    public string Fault="";
    public int Exchanges;
    public bool VerifierWasPresent;
    public Exception? RemoteFailure;
    public MailTrialOptions Options=MailTrialSessionTests.Options();
    public TrialGateway Gateway {get;}=new() {Receipt="inbox"};
    public WebApplicationFactory<Program> Factory {get;}
    public HttpClient Client {get;}
    public MailTrialAuthHarness(string connection,bool network=false)
    {
        Environment.SetEnvironmentVariable("DATABASE_URL",connection);
        Factory=new WebApplicationFactory<Program>().WithWebHostBuilder(b=>b.ConfigureTestServices(s=>
        {
            s.RemoveAll<IHostedService>();s.RemoveAll<MailTrialOptions>();s.AddSingleton(_=>Options);
            s.RemoveAll<IGmailTrialGateway>();s.AddSingleton<IGmailTrialGateway>(Gateway);
            s.PostConfigure<OpenIdConnectOptions>(MailTrialAuth.Scheme,o=>
            {
                var safeFailure=o.Events.OnRemoteFailure;
                o.Events.OnRemoteFailure=ctx=>{RemoteFailure=ctx.Failure;return safeFailure(ctx);};
                var redirect=o.Events.OnRedirectToIdentityProvider;
                o.Events.OnRedirectToIdentityProvider=async ctx=>{await redirect(ctx);_nonce=ctx.ProtocolMessage.Nonce;};
                var key=new RsaSecurityKey(_rsa){KeyId="trial-test-key"};
                var config=new OpenIdConnectConfiguration {Issuer="https://accounts.google.com",AuthorizationEndpoint="https://accounts.google.com/o/oauth2/v2/auth",TokenEndpoint="https://oauth2.googleapis.com/token"};
                config.SigningKeys.Add(key);o.ConfigurationManager=new StaticConfigurationManager<OpenIdConnectConfiguration>(config);
                o.Backchannel=new HttpClient(new AsyncMailHandler(async request=>
                {
                    Exchanges++;var form=QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync());
                    VerifierWasPresent=form["code_verifier"].ToString().Length>=43;
                    Assert.Equal(Options.CallbackUri,form["redirect_uri"].ToString());
                    var now=DateTime.UtcNow;
                    using var badRsa=RSA.Create(2048);
                    var signing=Fault=="signature"?new RsaSecurityKey(badRsa){KeyId=key.KeyId}:key;
                    var jwt=new JwtSecurityToken(Fault=="issuer"?"https://invalid.example":"https://accounts.google.com",Fault=="audience"?"other-client":Options.GoogleClientId,
                        [new("sub","private-google-subject"),new("iat",new DateTimeOffset(now).ToUnixTimeSeconds().ToString(),ClaimValueTypes.Integer64),new("email",Fault=="email"?"other@example.com":"self@example.com"),new("email_verified",Fault=="unverified"?"false":"true",ClaimValueTypes.Boolean),new("nonce",Fault=="nonce"?"wrong-nonce":_nonce)],
                        now.AddHours(-2),Fault=="expired"?now.AddHours(-1):now.AddMinutes(30),new SigningCredentials(signing,SecurityAlgorithms.RsaSha256));
                    return new(HttpStatusCode.OK){Content=JsonContent.Create(new {access_token="private-google-access-token",token_type="Bearer",expires_in=3600,
                        id_token=new JwtSecurityTokenHandler().WriteToken(jwt),scope=Fault=="scope"?"openid email":string.Join(' ',MailTrialOptions.Scopes)})};
                }));
            });
        }));
        if(network)Factory.UseKestrel(k=>k.Listen(System.Net.IPAddress.Loopback,0));
        Client=NewClient();
    }
    public HttpClient NewClient()
    {
        var c=Factory.CreateClient(new(){BaseAddress=new Uri("https://web.example"),AllowAutoRedirect=false});
        c.DefaultRequestHeaders.Add("X-Mail-Trial-Gateway",Options.GatewayKey);c.DefaultRequestHeaders.Add("Origin",Options.Origin);return c;
    }
    public async Task<Dictionary<string,string>> Start()
    {
        var response=await Client.PostAsync("/api/mail-trial/connect",null);Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
        var query=QueryHelpers.ParseQuery(response.Headers.Location!.Query).ToDictionary(x=>x.Key,x=>x.Value.ToString());_nonce=query["nonce"];return query;
    }
    public string CallbackPath(Dictionary<string,string> challenge)=>"/api/mail-trial/oauth/callback?code=one-use-test-code&state="+Uri.EscapeDataString(challenge["state"]);
    public async Task<HttpResponseMessage> Callback(Dictionary<string,string> challenge)
    {
        var response=await Client.GetAsync(CallbackPath(challenge));
        if(Fault=="")Assert.True(response.Headers.Location?.OriginalString=="/intake?mode=real",RemoteFailure?.ToString()??response.Headers.Location?.OriginalString);
        return response;
    }
    public void Dispose(){Client.Dispose();Factory.Dispose();_rsa.Dispose();}
}
