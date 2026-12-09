using LexWatch.Api.Intake;
using Microsoft.AspNetCore.Authentication;

namespace LexWatch.Api.MailTrial;

public static class MailTrialEndpoints
{
    public static void MapMailTrialEndpoints(this WebApplication app)
    {
        var g=app.MapGroup("/api/mail-trial");
        g.MapGet("/config",(MailTrialOptions options)=>Results.Ok(new{ready=options.Ready,sessionMinutes=20,dailyAttempts=10,testAccountsOnly=true}));
        g.MapPost("/connect",()=>Results.Challenge(new AuthenticationProperties {RedirectUri="/intake?mode=real"},[MailTrialAuth.Scheme]));
        g.MapGet("/session",async(HttpContext ctx,MailTrialOptions options,MailTrialSessionStore store,MailTrialQuota quota,CancellationToken ct)=>
        {
            var s=MailTrialBoundary.Session(ctx,options,store);var remaining=await quota.RemainingAsync(s.AccountHash,ct);
            lock(s.Sync)
            {
                s.RequireActive();var samples=IntakeSamples.All.Select(sample=>
                {
                    var preview=MailTrialMessage.Create(s.Email,sample,Guid.NewGuid(),"preview-only-marker",DateTimeOffset.UtcNow);
                    return new MailTrialPreview(sample.Id,sample.Title,preview.Subject,preview.Body);
                }).ToArray();
                return Results.Ok(new MailTrialSessionDto(s.Email,s.Csrf,s.ExpiresAt,remaining,samples));
            }
        });
        g.MapGet("/runs",(HttpContext ctx,MailTrialOptions o,MailTrialSessionStore store,MailTrialService svc)=>Results.Ok(svc.List(MailTrialBoundary.Session(ctx,o,store))));
        g.MapGet("/runs/{id:guid}",(Guid id,HttpContext ctx,MailTrialOptions o,MailTrialSessionStore store,MailTrialService svc)=>Results.Ok(svc.Detail(MailTrialBoundary.Session(ctx,o,store),id)));
        g.MapPost("/send",async(MailTrialSend body,HttpContext ctx,MailTrialOptions o,MailTrialSessionStore store,MailTrialService svc,CancellationToken ct)=>
            Results.Ok(await svc.SendAsync(MailTrialBoundary.Session(ctx,o,store),body.RequestId,body.ScenarioId,ct)));
        g.MapPost("/runs/{id:guid}/check",async(Guid id,HttpContext ctx,MailTrialOptions o,MailTrialSessionStore store,MailTrialService svc,CancellationToken ct)=>
            Results.Ok(await svc.CheckAsync(MailTrialBoundary.Session(ctx,o,store),id,ct)));
        g.MapPost("/runs/{id:guid}/decisions",async(Guid id,MailTrialDecision body,HttpContext ctx,MailTrialOptions o,MailTrialSessionStore store,MailTrialService svc,CancellationToken ct)=>
            Results.Ok(await svc.DecideAsync(MailTrialBoundary.Session(ctx,o,store),id,body.Version,body.Action,body.ReasonCode,ct)));
        g.MapPost("/runs/{id:guid}/parties",async(Guid id,MailTrialParties body,HttpContext ctx,MailTrialOptions o,MailTrialSessionStore store,MailTrialService svc,CancellationToken ct)=>
            Results.Ok(await svc.PartiesAsync(MailTrialBoundary.Session(ctx,o,store),id,body.Version,body.ClientId,body.OpponentId,body.MatterId,ct)));
        g.MapPost("/runs/{id:guid}/complete",async(Guid id,MailTrialVersion body,HttpContext ctx,MailTrialOptions o,MailTrialSessionStore store,MailTrialService svc,CancellationToken ct)=>
            Results.Ok(await svc.CompleteAsync(MailTrialBoundary.Session(ctx,o,store),id,body.Version,ct)));
        // The id is a notice id; neither it nor a run id grants access without the private session.
        g.MapPost("/runs/{id:guid}/read",async(Guid id,HttpContext ctx,MailTrialOptions o,MailTrialSessionStore store,MailTrialService svc,CancellationToken ct)=>
        {await svc.ReadAsync(MailTrialBoundary.Session(ctx,o,store),id,ct);return Results.NoContent();});
        g.MapPost("/logout",(HttpContext ctx,MailTrialOptions o,MailTrialSessionStore store)=>
        {
            MailTrialBoundary.Session(ctx,o,store);store.Remove(ctx.Request.Cookies[MailTrialAuth.CookieName(o)]);
            ctx.Response.Cookies.Delete(MailTrialAuth.CookieName(o),MailTrialAuth.CookieOptions(o));return Results.NoContent();
        });
    }
}
