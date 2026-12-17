using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.DataProtection;
using MiniCRM.Application.Abstractions;
using MiniCRM.Application.Features.Sales;

namespace MiniCRM.Api.Features.Sales;

public static class SalesEndpoints
{
    public static void MapSales(this IEndpointRouteBuilder app)
    {
        var sales = app.MapGroup("/api/workspaces/{workspaceId:guid}").RequireAuthorization();
        sales.MapDeals();
        app.MapFollowUps();
        var contacts = sales.MapGroup("/contacts");
        contacts.MapGet("", async (Guid workspaceId, string? q, int? limit, string? cursor,
            ClaimsPrincipal user, ContactService service, IDataProtectionProvider keys, CancellationToken ct) =>
        {
            var page = Pagination.Read(keys, workspaceId, $"contacts:{q}", cursor, limit);
            return page.Result(await service.ListAsync(Actor(user), workspaceId, q, page.Offset, page.Limit, ct));
        });
        contacts.MapPost("", async (Guid workspaceId, CreateContact body, ClaimsPrincipal user,
            ContactService service, CancellationToken ct) =>
        {
            var result = await service.SaveAsync(Actor(user), workspaceId, null, body.Name, body.Phone, body.Email, null, ct);
            return Results.Created($"/api/workspaces/{workspaceId}/contacts/{result.Id}", result);
        });
        contacts.MapGet("/{id:guid}", (Guid workspaceId, Guid id, ClaimsPrincipal user,
            ContactService service, CancellationToken ct) => service.GetAsync(Actor(user), workspaceId, id, ct));
        contacts.MapPut("/{id:guid}", (Guid workspaceId, Guid id, EditContact body, ClaimsPrincipal user,
            ContactService service, CancellationToken ct) =>
            service.SaveAsync(Actor(user), workspaceId, id, body.Name, body.Phone, body.Email, body.Version, ct));
        contacts.MapDelete("/{id:guid}", async (Guid workspaceId, Guid id, HttpRequest request, ClaimsPrincipal user,
            ContactService service, CancellationToken ct) =>
        {
            var tag = request.Headers.IfMatch.ToString();
            if (tag.Length < 3 || tag[0] != '"' || tag[^1] != '"' ||
                !int.TryParse(tag.AsSpan(1, tag.Length - 2), NumberStyles.None, CultureInfo.InvariantCulture, out var version))
                throw new AppError(400, "invalid_version", "Supply a quoted version in If-Match.");
            await service.DeleteAsync(Actor(user), workspaceId, id, version, ct);
            return Results.NoContent();
        });
        contacts.MapGet("/{id:guid}/notes", async (Guid workspaceId, Guid id, int? limit, string? cursor,
            ClaimsPrincipal user, ContactService service, IDataProtectionProvider keys, CancellationToken ct) =>
        {
            var page = Pagination.Read(keys, workspaceId, $"notes:{id}", cursor, limit);
            return page.Result(await service.NotesAsync(Actor(user), workspaceId, id, page.Offset, page.Limit, ct));
        });
        contacts.MapPost("/{id:guid}/notes", async (Guid workspaceId, Guid id, CreateNote body,
            ClaimsPrincipal user, ContactService service, CancellationToken ct) =>
            Results.Json(await service.AddNoteAsync(Actor(user), workspaceId, id, body.Text, ct), statusCode: 201));
    }

    private static string Actor(ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private sealed record CreateContact(string? Name, string? Phone, string? Email);
    private sealed record EditContact(string? Name, string? Phone, string? Email, int? Version);
    private sealed record CreateNote(string? Text);
}
