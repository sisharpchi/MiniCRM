using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using MiniCRM.Api.Features.Sales;
using MiniCRM.Application.Abstractions;
using MiniCRM.Application.Features.Telegram;
using MiniCRM.Infrastructure.Telegram;

namespace MiniCRM.Api.Features.Telegram;

public static class TelegramEndpoints
{
    public static void AddTelegram(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(_ => ReadWebhookAddress(configuration["Telegram:PublicBaseUrl"]));
        services.AddSingleton<ITelegramProtection, TelegramProtection>();
        services.AddScoped<TelegramConnectionService>();
        services.AddScoped<TelegramCapture>();
        services.AddScoped<TelegramReplies>();
        services.AddSingleton(_ => PartitionedRateLimiter.Create<Guid, Guid>(connectionId =>
            RateLimitPartition.GetFixedWindowLimiter(connectionId, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 120,
                Window = TimeSpan.FromMinutes(1)
            })));
        services.AddHttpClient<ITelegramProvider, TelegramHttpProvider>(client =>
        {
            client.BaseAddress = new Uri("https://api.telegram.org/");
            client.Timeout = TimeSpan.FromSeconds(10);
            client.MaxResponseContentBufferSize = 256 * 1024;
        }).RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(services =>
        {
            var environment = services.GetRequiredService<IHostEnvironment>();
            return environment.IsDevelopment() || environment.IsEnvironment("Testing")
                ? new DisabledTransport() : new SocketsHttpHandler { AllowAutoRedirect = false };
        });
    }

    private static TelegramWebhookAddress ReadWebhookAddress(string? address)
    {
        if (string.IsNullOrWhiteSpace(address)) return new(null);
        if (!Uri.TryCreate(address, UriKind.Absolute, out var origin) || origin.Scheme != "https" ||
            origin.UserInfo.Length > 0 || origin.PathAndQuery != "/" || origin.Fragment.Length > 0)
            throw new InvalidOperationException("Set Telegram:PublicBaseUrl to a public HTTPS origin.");
        return new(origin);
    }

    public static void MapTelegram(this IEndpointRouteBuilder app)
    {
        var workspace = app.MapGroup("/api/workspaces/{workspaceId:guid}").RequireAuthorization();
        var connection = workspace.MapGroup("/telegram");
        connection.MapGet("", (Guid workspaceId, ClaimsPrincipal user, TelegramConnectionService service, CancellationToken ct) =>
            service.GetAsync(Actor(user), workspaceId, ct));
        connection.MapPost("/connect", (Guid workspaceId, ConnectBot body, ClaimsPrincipal user,
            TelegramConnectionService service, CancellationToken ct) => service.ConnectAsync(Actor(user), workspaceId, body.Token, ct))
            .WithMetadata(new RequestSizeLimitAttribute(4096));
        connection.MapDelete("", async (Guid workspaceId, HttpRequest request, ClaimsPrincipal user,
            TelegramConnectionService service, CancellationToken ct) =>
        {
            var tag = request.Headers.IfMatch.ToString();
            if (tag.Length < 3 || tag[0] != '"' || tag[^1] != '"' ||
                !int.TryParse(tag.AsSpan(1, tag.Length - 2), NumberStyles.None, CultureInfo.InvariantCulture, out var version))
                throw new AppError(400, "invalid_version", "Supply a quoted version in If-Match.");
            await service.DisconnectAsync(Actor(user), workspaceId, version, ct);
            return Results.NoContent();
        });

        var deal = workspace.MapGroup("/deals/{dealId:guid}");
        deal.MapGet("/messages", async (Guid workspaceId, Guid dealId, string? cursor, int? limit, ClaimsPrincipal user,
            TelegramReplies service, IDataProtectionProvider keys, CancellationToken ct) =>
        {
            var page = Pagination.Read(keys, workspaceId, $"messages:{dealId}", cursor, limit);
            return page.Result(await service.ThreadAsync(Actor(user), workspaceId, dealId, page.Offset, page.Limit, ct));
        });
        deal.MapPost("/replies/preview", (Guid workspaceId, Guid dealId, PreviewReply body, ClaimsPrincipal user,
            TelegramReplies service, CancellationToken ct) => service.PreviewAsync(Actor(user), workspaceId, dealId, body.Text, ct))
            .WithMetadata(new RequestSizeLimitAttribute(64 * 1024));
        deal.MapPost("/replies", async (Guid workspaceId, Guid dealId, ConfirmReply body, ClaimsPrincipal user,
            TelegramReplies service, CancellationToken ct) =>
        {
            var result = await service.SendAsync(Actor(user), workspaceId, dealId, body.Text, body.Proof, body.RequestId, ct);
            var location = $"/api/workspaces/{workspaceId}/deals/{dealId}/replies/{body.RequestId}";
            if (result.Attempt.State == "pending") return Results.Accepted(location, result.Attempt);
            return result.Created ? Results.Created(location, result.Attempt) : Results.Ok(result.Attempt);
        }).WithMetadata(new RequestSizeLimitAttribute(64 * 1024));
        deal.MapGet("/replies/{requestId:guid}", (Guid workspaceId, Guid dealId, Guid requestId, ClaimsPrincipal user,
            TelegramReplies service, CancellationToken ct) => service.GetAsync(Actor(user), workspaceId, dealId, requestId, ct));
        deal.MapPost("/replies/{requestId:guid}/acknowledge", (Guid workspaceId, Guid dealId, Guid requestId, AcknowledgeReply body,
            ClaimsPrincipal user, TelegramReplies service, CancellationToken ct) =>
            service.AcknowledgeAsync(Actor(user), workspaceId, dealId, requestId, body.Understood, ct))
            .WithMetadata(new RequestSizeLimitAttribute(4096));

        app.MapPost("/api/telegram/webhook/{connectionId}", TelegramWebhook.PostAsync).AllowAnonymous()
            .WithMetadata(new RequestSizeLimitAttribute(TelegramWebhook.BodyLimit));
    }

    private static string Actor(ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private sealed record ConnectBot(string? Token);
    private sealed record PreviewReply(string? Text);
    private sealed record ConfirmReply(string? Text, string? Proof, Guid RequestId);
    private sealed record AcknowledgeReply(bool? Understood);

    private sealed class DisabledTransport : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromException<HttpResponseMessage>(new HttpRequestException("Telegram transport is disabled in this environment."));
    }
}
