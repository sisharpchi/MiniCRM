using System.Globalization;
using System.Security.Claims;
using MiniCRM.Application.Abstractions;
using MiniCRM.Application.Features.Assistance;

namespace MiniCRM.Api.Features.Assistance;

public static class AssistanceEndpoints
{
    public static void MapAssistance(this IEndpointRouteBuilder app)
    {
        var workspace = app.MapGroup("/api/workspaces/{workspaceId:guid}").RequireAuthorization();
        workspace.MapPatch("/settings", (Guid workspaceId, ChangeSettings body, ClaimsPrincipal user,
            AssistanceService service, CancellationToken ct) =>
            service.SetEnabledAsync(Actor(user), workspaceId, body.AiEnabled, body.Version, ct));

        var ai = workspace.MapGroup("/ai").AddEndpointFilter(async (context, next) =>
        {
            try { return await next(context); }
            catch (AssistanceLimit limit)
            {
                context.HttpContext.Response.Headers.RetryAfter = limit.RetryAfterSeconds.ToString(CultureInfo.InvariantCulture);
                throw new AppError(429, limit.Code, limit.Message);
            }
        });
        ai.MapPost("/summary", (Guid workspaceId, SummaryRequest body, ClaimsPrincipal user,
            AssistanceService service, CancellationToken ct) =>
            service.SuggestAsync(Actor(user), workspaceId, body.ContactId, AssistanceKind.Summary, body.Language, null, ct));
        ai.MapPost("/draft", (Guid workspaceId, DraftRequest body, ClaimsPrincipal user,
            AssistanceService service, CancellationToken ct) =>
            service.SuggestAsync(Actor(user), workspaceId, body.DealId, AssistanceKind.Draft, body.Language, body.Instruction, ct));
    }

    private static string Actor(ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private sealed record ChangeSettings(bool? AiEnabled, int? Version);
    private sealed record SummaryRequest(Guid? ContactId, string? Language);
    private sealed record DraftRequest(Guid? DealId, string? Language, string? Instruction);
}
