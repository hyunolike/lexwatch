using System.Security.Cryptography;
using System.Text;

namespace LexWatch.Api.MailTrial;

public static class MailTrialBoundary
{
    public static IApplicationBuilder UseMailTrialBoundary(this IApplicationBuilder app)=>app.Use(async(ctx,next)=>
    {
        if(!ctx.Request.Path.StartsWithSegments("/api/mail-trial")){await next(ctx);return;}
        ctx.Response.Headers.CacheControl="no-store";ctx.Response.Headers.Pragma="no-cache";ctx.Response.Headers["Referrer-Policy"]="no-referrer";
        var options=ctx.RequestServices.GetRequiredService<MailTrialOptions>();
        try
        {
            var config=ctx.Request.Path=="/api/mail-trial/config" && HttpMethods.IsGet(ctx.Request.Method);
            if(!config)
            {
                var supplied=ctx.Request.Headers["X-Mail-Trial-Gateway"].ToString();
                if(!options.Ready)throw new MailTrialFailure(503,"MAIL_TRIAL_NOT_CONFIGURED","실제 메일 체험 설정이 준비되지 않았습니다.");
                if(supplied.Length>256 || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(options.GatewayKey),Encoding.UTF8.GetBytes(supplied)))
                    throw new MailTrialFailure(403,"MAIL_TRIAL_GATEWAY_REQUIRED","같은 사이트의 연결 경로를 이용해 주세요.");
                if(!HttpMethods.IsGet(ctx.Request.Method) && ctx.Request.Headers.Origin.ToString()!=options.Origin)
                    throw new MailTrialFailure(403,"MAIL_TRIAL_ORIGIN_REQUIRED","현재 사이트에서 요청해 주세요.");
                if(ctx.Request.ContentLength>4096)throw new MailTrialFailure(413,"MAIL_TRIAL_REQUEST_TOO_LARGE","요청 크기가 너무 큽니다.");
            }
            await next(ctx);
        }
        catch(MailTrialFailure e) when(!ctx.Response.HasStarted)
        {
            if(e.Status==401)ctx.Response.Cookies.Delete(MailTrialAuth.CookieName(options),MailTrialAuth.CookieOptions(options));
            ctx.Response.StatusCode=e.Status;await ctx.Response.WriteAsJsonAsync(new{code=e.Code,message=e.Message,uncertain=e.Uncertain});
        }
        catch(BadHttpRequestException) when(!ctx.Response.HasStarted)
        {ctx.Response.StatusCode=400;await ctx.Response.WriteAsJsonAsync(new{code="INVALID_REQUEST",message="요청 형식이 올바르지 않습니다."});}
        catch(Exception) when(!ctx.Response.HasStarted)
        {
            // OAuth/provider exceptions can contain claims or tokens. Never attach them to a log or response.
            ctx.Response.StatusCode=502;await ctx.Response.WriteAsJsonAsync(new{code="MAIL_TRIAL_UNAVAILABLE",message="연결 처리를 완료하지 못했습니다. 발송 요청은 자동으로 다시 보내지 않습니다."});
        }
    });
    public static MailTrialSession Session(HttpContext ctx,MailTrialOptions options,MailTrialSessionStore store)
    {
        var session=store.Resolve(ctx.Request.Cookies[MailTrialAuth.CookieName(options)])
            ??throw new MailTrialFailure(401,"MAIL_TRIAL_EXPIRED","Google로 연결한 뒤 체험해 주세요.");
        if(!HttpMethods.IsGet(ctx.Request.Method) && !session.CheckCsrf(ctx.Request.Headers["X-Mail-Trial-CSRF"]))
            throw new MailTrialFailure(403,"MAIL_TRIAL_CSRF_REQUIRED","화면을 새로 열고 다시 시도해 주세요.");
        return session;
    }
}
