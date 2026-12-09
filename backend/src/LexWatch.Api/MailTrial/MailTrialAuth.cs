using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace LexWatch.Api.MailTrial;

public static class MailTrialAuth
{
    public const string Scheme="lw-mail";
    private const string DiscardScheme="lw-mail-discard";
    public static string CookieName(MailTrialOptions options)=>options.IsLoopback && options.Origin.StartsWith("http:",StringComparison.Ordinal)?"lw-mail-trial":"__Host-lw-mail";
    public static CookieOptions CookieOptions(MailTrialOptions o,DateTimeOffset? expires=null)=>new()
    {Path="/",HttpOnly=true,Secure=!(o.IsLoopback && o.Origin.StartsWith("http:",StringComparison.Ordinal)),SameSite=SameSiteMode.Lax,Expires=expires,IsEssential=true};

    public static IServiceCollection AddMailTrial(this IServiceCollection services,IConfiguration configuration)
    {
        services.AddSingleton(MailTrialOptions.From(configuration));
        services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        services.AddSingleton<MailTrialSessionStore>();services.AddScoped<MailTrialQuota>();services.AddScoped<MailTrialService>();
        services.AddHttpClient<IGmailTrialGateway,GmailTrialGateway>(c=>c.Timeout=TimeSpan.FromSeconds(25))
            .ConfigurePrimaryHttpMessageHandler(()=>new SocketsHttpHandler {AllowAutoRedirect=false});
        services.AddHostedService<MailTrialCleanup>();
        services.AddAuthentication().AddCookie(DiscardScheme,o=>
        {
            // Successful OIDC tickets are consumed in OnTicketReceived; a provider ticket is never persisted.
            o.Events.OnSigningIn=_=>throw new MailTrialFailure(500,"MAIL_TRIAL_AUTH_FAILED","연결을 완료하지 못했습니다.");
        }).AddOpenIdConnect(Scheme,_=>{});
        services.AddOptions<OpenIdConnectOptions>(Scheme).Configure<MailTrialOptions,IDataProtectionProvider>((o,options,protection)=>
        {
            o.Authority="https://accounts.google.com";o.ClientId=string.IsNullOrEmpty(options.GoogleClientId)?"unconfigured":options.GoogleClientId;
            o.ClientSecret=options.GoogleClientSecret;o.SignInScheme=DiscardScheme;o.CallbackPath="/api/mail-trial/oauth/callback";
            o.ResponseType=OpenIdConnectResponseType.Code;o.ResponseMode=OpenIdConnectResponseMode.Query;o.UsePkce=true;
            o.MapInboundClaims=false;o.SaveTokens=true;o.GetClaimsFromUserInfoEndpoint=false;o.DataProtectionProvider=protection;
            o.RemoteAuthenticationTimeout=TimeSpan.FromMinutes(5);o.TokenValidationParameters.ClockSkew=TimeSpan.FromSeconds(30);
            o.Scope.Clear();foreach(var scope in MailTrialOptions.Scopes)o.Scope.Add(scope);
            o.CorrelationCookie.Name=".AspNetCore.Correlation.lw-mail.";o.NonceCookie.Name=".AspNetCore.OpenIdConnect.Nonce.lw-mail.";
            foreach(var cookie in new[]{o.CorrelationCookie,o.NonceCookie})
            {cookie.HttpOnly=true;cookie.SameSite=SameSiteMode.Lax;cookie.SecurePolicy=options.IsLoopback && options.Origin.StartsWith("http:",StringComparison.Ordinal)?CookieSecurePolicy.None:CookieSecurePolicy.Always;cookie.Path="/";}
            o.Events=new()
            {
                OnRedirectToIdentityProvider=ctx=>{ctx.ProtocolMessage.RedirectUri=options.CallbackUri;ctx.ProtocolMessage.SetParameter("access_type","online");ctx.ProtocolMessage.Prompt="consent";return Task.CompletedTask;},
                OnAuthorizationCodeReceived=ctx=>{ctx.TokenEndpointRequest!.RedirectUri=options.CallbackUri;return Task.CompletedTask;},
                OnTokenValidated=ctx=>
                {
                    var scopes=(ctx.TokenEndpointResponse?.Scope??"").Split(' ',StringSplitOptions.RemoveEmptyEntries);
                    ctx.Properties!.Items["mail-grants-ok"]=MailTrialOptions.Scopes.Where(x=>x.Contains("/gmail.",StringComparison.Ordinal)).All(scopes.Contains)?"yes":"no";
                    return Task.CompletedTask;
                },
                OnTicketReceived=ctx=>
                {
                    // This runs after protocol/nonce validation, unlike OnTokenValidated.
                    try
                    {
                        var principal=ctx.Principal;var email=principal?.FindFirstValue("email");var subject=principal?.FindFirstValue("sub");
                        var verified=principal?.FindFirstValue("email_verified");var token=ctx.Properties?.GetTokenValue("access_token");
                        if(!options.Ready || email is null || subject is null || verified!="true" || !options.AllowsEmail(email)
                            || ctx.Properties is null || !ctx.Properties.Items.TryGetValue("mail-grants-ok",out var grants) || grants!="yes" || string.IsNullOrWhiteSpace(token)
                            || !DateTimeOffset.TryParse(ctx.Properties.GetTokenValue("expires_at"),CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out var expiry))
                            throw new MailTrialFailure(403,"GOOGLE_CONNECTION_DENIED","필요한 권한과 테스트 계정을 확인해 주세요.");
                        var store=ctx.HttpContext.RequestServices.GetRequiredService<MailTrialSessionStore>();
                        var connection=store.Create(subject,email,token,expiry);
                        // Reconnecting this browser replaces only its previous connection.
                        store.Remove(ctx.Request.Cookies[CookieName(options)]);
                        ctx.Response.Cookies.Append(CookieName(options),connection.Cookie,CookieOptions(options,connection.Session.ExpiresAt));
                        ctx.Response.Redirect("/intake?mode=real");
                    }
                    catch(MailTrialFailure){ctx.Response.Redirect("/intake?mode=real&mail_error=connection_denied");}
                    finally {ctx.Properties?.StoreTokens([]);ctx.HandleResponse();}
                    return Task.CompletedTask;
                },
                OnRemoteFailure=ctx=>{ctx.Response.Redirect("/intake?mode=real&mail_error=authentication_failed");ctx.HandleResponse();return Task.CompletedTask;},
            };
        });
        return services;
    }
}
