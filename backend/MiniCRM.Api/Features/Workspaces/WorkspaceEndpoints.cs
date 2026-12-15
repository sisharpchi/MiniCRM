using System.Security.Claims;
using MiniCRM.Application.Features.Workspaces;

namespace MiniCRM.Api.Features.Workspaces;

public static class WorkspaceEndpoints
{
    public static void MapWorkspaces(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/workspaces").RequireAuthorization();
        var invites = app.MapGroup("/api/invites").RequireAuthorization().RequireRateLimiting("access");
        invites.MapPost("/preview", async (Redeem body, TeamService team, CancellationToken ct) =>
            Results.Ok(new { name = await team.PreviewAsync(body.Code, ct) }));
        invites.MapPost("/accept", (Redeem body, ClaimsPrincipal user, TeamService team, CancellationToken ct) =>
            team.AcceptAsync(UserId(user), body.Code, ct));

        var codes = group.MapGroup("/{workspaceId:guid}/invites").RequireRateLimiting("access");
        codes.MapPost("", async (Guid workspaceId, ClaimsPrincipal user, TeamService team, CancellationToken ct) =>
            Results.Json(await team.IssueAsync(UserId(user), workspaceId, ct), statusCode: 201));
        codes.MapGet("", async (Guid workspaceId, ClaimsPrincipal user, TeamService team, CancellationToken ct) =>
        {
            var codes = await team.ListAsync(UserId(user), workspaceId, ct);
            return Results.Ok(new { items = codes.Select(i => new { i.Id, i.ExpiresAt, i.State }), nextCursor = (string?)null });
        });
        codes.MapDelete("/{id:guid}", async (Guid workspaceId, Guid id, ClaimsPrincipal user, TeamService team, CancellationToken ct) =>
        {
            await team.RevokeAsync(UserId(user), workspaceId, id, ct);
            return Results.NoContent();
        });
        group.MapDelete("/{workspaceId:guid}/members/{userId}", async (Guid workspaceId, string userId,
            ClaimsPrincipal user, TeamService team, CancellationToken ct) =>
        {
            await team.RemoveAsync(UserId(user), workspaceId, userId, ct);
            return Results.NoContent();
        });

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
    private sealed record Redeem(string? Code);
}
