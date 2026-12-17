using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using MiniCRM.Application.Abstractions;
using MiniCRM.Application.Features.Sales;

namespace MiniCRM.Api.Features.Sales;

public static class TaskEndpoints
{
    public static void MapFollowUps(this IEndpointRouteBuilder app)
    {
        var scoped = app.MapGroup("/api/workspaces/{workspaceId:guid}").RequireAuthorization();
        var tasks = scoped.MapGroup("/tasks");
        tasks.MapGet("", async (Guid workspaceId, Guid? dealId, string? state, string? bucket, string? assigneeId,
            string? cursor, int? limit, ClaimsPrincipal user, TaskService service, IDataProtectionProvider keys, CancellationToken ct) =>
        {
            var filters = JsonSerializer.Serialize(new { dealId, state, bucket, assigneeId });
            var page = Pagination.Read(keys, workspaceId, "tasks:" + filters, cursor, limit);
            return page.Result(await service.ListAsync(Actor(user), workspaceId, dealId, state, bucket, assigneeId,
                page.Offset, page.Limit, ct));
        });
        tasks.MapGet("/{id:guid}", (Guid workspaceId, Guid id, ClaimsPrincipal user, TaskService service, CancellationToken ct) =>
            service.GetAsync(Actor(user), workspaceId, id, ct));
        tasks.MapPost("", async (Guid workspaceId, CreateTask body, ClaimsPrincipal user, TaskService service, CancellationToken ct) =>
        {
            var result = await service.CreateAsync(Actor(user), workspaceId, body.Title, body.DueAt, body.DealId,
                Assignee(body.AssigneeId), body.AssigneeId.ValueKind != JsonValueKind.Undefined, ct);
            return Results.Created($"/api/workspaces/{workspaceId}/tasks/{result.Id}", result);
        });
        tasks.MapPatch("/{id:guid}", (Guid workspaceId, Guid id, EditTask body, ClaimsPrincipal user,
            TaskService service, CancellationToken ct) => service.EditAsync(Actor(user), workspaceId, id, body.Version,
            body.Title, body.DueAt, Assignee(body.AssigneeId), body.AssigneeId.ValueKind != JsonValueKind.Undefined, body.State, ct));
        scoped.MapGet("/dashboard", (Guid workspaceId, string? assigneeId, ClaimsPrincipal user, DashboardService service,
            CancellationToken ct) => service.ReadAsync(Actor(user), workspaceId, assigneeId, ct));
    }

    private static string? Assignee(JsonElement field) => field.ValueKind switch
    {
        JsonValueKind.Undefined or JsonValueKind.Null => null,
        JsonValueKind.String when field.GetString() is { Length: >= 1 and <= 450 } id && !id.Contains('\0') => id,
        _ => throw new AppError(400, "invalid_assignee", "Supply a member ID or null.")
    };

    private static string Actor(ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private sealed record CreateTask(string? Title, string? DueAt, Guid? DealId, JsonElement AssigneeId);
    private sealed record EditTask(int? Version, string? Title, string? DueAt, JsonElement AssigneeId, string? State);
}
