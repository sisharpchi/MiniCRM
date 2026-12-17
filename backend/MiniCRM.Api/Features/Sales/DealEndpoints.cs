using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using MiniCRM.Application.Features.Sales;

namespace MiniCRM.Api.Features.Sales;

internal static class DealEndpoints
{
    internal static void MapDeals(this RouteGroupBuilder sales)
    {
        sales.MapGet("/stages", (Guid workspaceId, ClaimsPrincipal user, DealService service, CancellationToken ct) =>
            service.StagesAsync(Actor(user), workspaceId, ct));

        var deals = sales.MapGroup("/deals");
        deals.MapGet("", async (Guid workspaceId, Guid? stageId, string? q, Guid? contactId, string? source,
            string? followUp, string? assigneeId, int? limit, string? cursor, ClaimsPrincipal user, DealService service,
            IDataProtectionProvider keys, CancellationToken ct) =>
        {
            var filters = new DealFilters(stageId, q, contactId, source, followUp, assigneeId);
            var page = Pagination.Read(keys, workspaceId, JsonSerializer.Serialize(filters), cursor, limit);
            var result = await service.ListAsync(Actor(user), workspaceId, filters, page.Offset, page.Limit, ct);
            return Results.Ok(new
            {
                items = result.Items.Take(page.Limit),
                nextCursor = page.Next(result.Items.Count > page.Limit),
                stageCounts = result.StageCounts
            });
        });
        deals.MapPost("", async (Guid workspaceId, CreateDeal body, ClaimsPrincipal user, DealService service, CancellationToken ct) =>
        {
            var deal = await service.CreateAsync(Actor(user), workspaceId, body.ContactId, body.Title, body.Value, body.AssigneeId, ct);
            return Results.Created($"/api/workspaces/{workspaceId}/deals/{deal.Id}", deal);
        });
        deals.MapGet("/{id:guid}", (Guid workspaceId, Guid id, ClaimsPrincipal user, DealService service, CancellationToken ct) =>
            service.GetAsync(Actor(user), workspaceId, id, ct));
        deals.MapPut("/{id:guid}", (Guid workspaceId, Guid id, EditDeal body, ClaimsPrincipal user,
            DealService service, CancellationToken ct) =>
            service.EditAsync(Actor(user), workspaceId, id, body.Title, body.Value, body.AssigneeId, body.Version, ct));
        deals.MapPatch("/{id:guid}/stage", (Guid workspaceId, Guid id, MoveDeal body, ClaimsPrincipal user,
            DealService service, CancellationToken ct) =>
            service.MoveAsync(Actor(user), workspaceId, id, body.StageId, body.Version, body.ConfirmClose, body.LossReason, ct));
    }

    private static string Actor(ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private sealed record CreateDeal(Guid? ContactId, string? Title, string? Value, string? AssigneeId);
    private sealed record EditDeal(string? Title, string? Value, string? AssigneeId, int? Version);
    private sealed record MoveDeal(Guid? StageId, int? Version, bool? ConfirmClose, string? LossReason);
}
