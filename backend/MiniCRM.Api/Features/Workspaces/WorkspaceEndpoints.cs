using System.Security.Claims;
using MiniCRM.Application.Features.Workspaces;

namespace MiniCRM.Api.Features.Workspaces;

public static class WorkspaceEndpoints
{
    public static void MapWorkspaces(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/workspaces").RequireAuthorization();

        group.MapGet("", async (ClaimsPrincipal user, WorkspaceService service, CancellationToken ct) =>
        {
            var items = await service.ListAsync(UserId(user), ct);
            return Results.Ok(new { items, nextCursor = (string?)null });
        });

        group.MapPost("", async (CreateWorkspace body, ClaimsPrincipal user, WorkspaceService service, CancellationToken ct) =>
        {
            var workspace = await service.CreateAsync(UserId(user), body.Name, ct);
            return Results.Created($"/api/workspaces/{workspace.Id}/settings", workspace);
        });

        group.MapGet("/{workspaceId:guid}/settings", (Guid workspaceId, ClaimsPrincipal user,
            WorkspaceService service, CancellationToken ct) => service.SettingsAsync(UserId(user), workspaceId, ct));

        group.MapGet("/{workspaceId:guid}/members", async (Guid workspaceId, ClaimsPrincipal user,
            WorkspaceService service, CancellationToken ct) =>
        {
            var items = await service.MembersAsync(UserId(user), workspaceId, ct);
            return Results.Ok(new { items, nextCursor = (string?)null });
        });
    }

    private static string UserId(ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private sealed record CreateWorkspace(string? Name);
}
