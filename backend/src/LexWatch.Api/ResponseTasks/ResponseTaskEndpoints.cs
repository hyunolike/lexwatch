using System.Text.Json;
using LexWatch.Api.Governance;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LexWatch.Api.ResponseTasks;

public static class ResponseTaskEndpoints
{
    private static string Role(HttpContext h) => h.Request.Headers["X-Demo-Role"].ToString();
    private static IResult Json(object value, int status = 200) => Results.Json(value, ResponseTaskJson.Options, statusCode: status);
    public static void MapResponseTaskEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/response-tasks").AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            if (!DemoRoles.IsKnown(Role(context.HttpContext))) return Json(new { code = "FORBIDDEN", message = "알려진 데모 역할이 필요합니다." }, 403);
            try { return await next(context); }
            catch (ResponseTaskFailure e) { return Json(new { code = e.Code, message = e.Message, field = e.Field }, e.Status); }
            catch (DbUpdateConcurrencyException) { return Json(new { code = "TASK_CHANGED", message = "최신 업무를 다시 확인해 주세요." }, 409); }
            catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.LockNotAvailable)
            { return Json(new { code = "TASK_BUSY", message = "다른 작업이 진행 중입니다. 목록을 갱신한 뒤 다시 시도해 주세요." }, 503); }
            catch (JsonException) { return Json(new { code = "INVALID_INPUT", message = "입력값을 확인해 주세요." }, 400); }
        });
        api.MapGet("/options", () => Json(new { assignees = ResponseTaskPolicy.Assignees, states = Enum.GetNames<ResponseTaskState>() }));
        api.MapGet("/sources", async (string? group, int? offset, int? limit, ResponseTaskService service, CancellationToken ct) =>
            Json(await service.Sources(group, offset ?? 0, limit ?? 20, ct)));
        api.MapGet("/context/{reviewId:guid}", async (Guid reviewId, ResponseTaskService service, CancellationToken ct) => Json(await service.Context(reviewId, ct)));
        api.MapGet("", async (Guid? reviewId, string? group, string? state, string? due, int? offset, int? limit, HttpContext h, ResponseTaskService service, CancellationToken ct) =>
            Json(await service.List(reviewId, group, state, due ?? "all", offset ?? 0, limit ?? 50, Role(h), ct)));
        api.MapGet("/{id:guid}", async (Guid id, HttpContext h, ResponseTaskService service, CancellationToken ct) => Json(await service.Detail(id, Role(h), ct)));
        api.MapPost("", async (TaskCreate request, HttpContext h, ResponseTaskService service, CancellationToken ct) =>
        {
            var result = await service.Create(request, Role(h), ct);
            var created = JsonSerializer.SerializeToElement(result, ResponseTaskJson.Options).GetProperty("created").GetBoolean();
            return Json(result, created ? 201 : 200);
        });
        api.MapPost("/{id:guid}/update", async (Guid id, TaskUpdate request, HttpContext h, ResponseTaskService service, CancellationToken ct) => Json(await service.Update(id, request, Role(h), ct)));
        api.MapPost("/{id:guid}/transition", async (Guid id, TaskTransition request, HttpContext h, ResponseTaskService service, CancellationToken ct) => Json(await service.Transition(id, request, Role(h), ct)));
        api.MapPost("/notices/{id:guid}/read", async (Guid id, HttpContext h, ResponseTaskService service, CancellationToken ct) =>
        { await service.ReadNotice(id, Role(h), ct); return Results.Ok(); });
    }
}
