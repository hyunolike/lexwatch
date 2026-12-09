using LexWatch.Api.Governance;

namespace LexWatch.Api.Intake;

public static class IntakeEndpoints
{
    private static string Role(HttpContext h)=>h.Request.Headers["X-Demo-Role"].ToString();
    private static IResult Json<T>(T value)=>Results.Json(value,IntakeJson.Options);
    public static void MapIntakeEndpoints(this IEndpointRouteBuilder app)
    {
        var api=app.MapGroup("/api/intake").AddEndpointFilter(async(ctx,next)=>
        {
            if(!DemoRoles.IsKnown(Role(ctx.HttpContext))) return Results.Json(new{code="FORBIDDEN",message="알려진 데모 역할이 필요합니다."},statusCode:403);
            try {return await next(ctx);}
            catch(IntakeFailure e) {return Results.Json(new{code=e.Code,message=e.Message},statusCode:e.Status);}
        });
        api.MapGet("/scenarios",()=>Json(IntakeSamples.All.Select(s=>new{s.Id,s.Title})));
        api.MapPost("/samples/{scenarioId}",async(string scenarioId,HttpContext h,IntakeService service,CancellationToken ct)=>
        {
            // Inspect the stream as well as Content-Length: chunked bodies must not become arbitrary mail input.
            var buffer=new byte[1];
            if(await h.Request.Body.ReadAsync(buffer,ct)>0) throw new IntakeFailure(400,"SAMPLE_ONLY","고정 샘플만 접수합니다. 메일 본문을 보내지 마세요.");
            return Json(await service.Receive(scenarioId,Role(h),ct));
        });
        api.MapGet("",async(HttpContext h,IntakeService service,CancellationToken ct)=>Json(await service.List(Role(h),ct)));
        api.MapGet("/registry",async(HttpContext h,IntakeService service,CancellationToken ct)=>
        { Require(h,DemoRoles.Partner); return Json(await service.Registry(ct)); });
        api.MapGet("/{id:guid}",async(Guid id,HttpContext h,IntakeService service,CancellationToken ct)=>Json(await service.Detail(id,Role(h),ct)));
        api.MapPost("/{id:guid}/parties",async(Guid id,IntakeParties body,HttpContext h,IntakeService service,CancellationToken ct)=>
        { Require(h,DemoRoles.Partner); await service.Change(id,Role(h),body.Version,"parties",body,null,ct); return Results.Ok(); });
        api.MapPost("/{id:guid}/recheck",async(Guid id,IntakeVersion body,HttpContext h,IntakeService service,CancellationToken ct)=>
        { Require(h,DemoRoles.Partner); await service.Change(id,Role(h),body.Version,"recheck",null,null,ct); return Results.Ok(); });
        api.MapPost("/{id:guid}/decisions",async(Guid id,IntakeDecision body,HttpContext h,IntakeService service,CancellationToken ct)=>
        { Require(h,DemoRoles.Partner); await service.Change(id,Role(h),body.Version,"decision",null,body,ct); return Results.Ok(); });
        api.MapPost("/{id:guid}/complete",async(Guid id,IntakeVersion body,HttpContext h,IntakeService service,CancellationToken ct)=>
        { Require(h,DemoRoles.Lawyer); await service.Change(id,Role(h),body.Version,"complete",null,null,ct); return Results.Ok(); });
        api.MapPost("/notices/{id:guid}/read",async(Guid id,HttpContext h,IntakeService service,CancellationToken ct)=>
        { await service.ReadNotice(id,Role(h),ct); return Results.Ok(); });
    }
    private static void Require(HttpContext h,string role)
    { if(Role(h)!=role) throw new IntakeFailure(403,"FORBIDDEN","이 데모 역할에서는 처리할 수 없습니다."); }
}
