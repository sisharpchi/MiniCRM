using System.Data.Common;
using System.Globalization;
using System.Threading.RateLimiting;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using MiniCRM.Application.Abstractions;
using MiniCRM.Application.Features.Telegram;

namespace MiniCRM.Api.Features.Telegram;

internal static class TelegramWebhook
{
    internal const int BodyLimit = 64 * 1024;

    internal static async Task<IResult> PostAsync(string connectionId, HttpRequest request, HttpResponse response,
        TelegramCapture capture, PartitionedRateLimiter<Guid> rateLimiter, CancellationToken ct)
    {
        if (!Guid.TryParse(connectionId, out var id) ||
            !request.Headers.TryGetValue("X-Telegram-Bot-Api-Secret-Token", out var values) || values.Count != 1)
            throw new AppError(403, "invalid_webhook", "Telegram webhook credentials are invalid.");

        var secret = values.ToString();
        try
        {
            var workspace = await capture.VerifyAsync(id, secret, ct);
            using var permit = rateLimiter.AttemptAcquire(id);
            if (!permit.IsAcquired)
            {
                response.Headers.RetryAfter = permit.TryGetMetadata(MetadataName.RetryAfter, out var delay)
                    ? Math.Max(1, Math.Ceiling(delay.TotalSeconds)).ToString(CultureInfo.InvariantCulture) : "60";
                throw new AppError(429, "telegram_rate_limit", "Telegram intake is temporarily limited.");
            }
            var body = await ReadAsync(request, ct);
            if (ToText(body) is { } incoming) await capture.CaptureAsync(workspace, id, secret, incoming, ct);
            return Results.Ok();
        }
        catch (Exception ex) when (ex is DbException or DbUpdateException or TimeoutException)
        {
            // Telegram can retry the verified update, with the receipt protecting committed captures.
            throw new AppError(503, "telegram_unavailable", "Telegram intake is temporarily unavailable.");
        }
    }

    private static async Task<BotUpdate?> ReadAsync(HttpRequest request, CancellationToken ct)
    {
        if (request.ContentLength > BodyLimit) throw TooLarge();
        var buffer = new byte[BodyLimit + 1];
        var bytes = await request.Body.ReadAtLeastAsync(buffer, buffer.Length, false, ct);
        if (bytes > BodyLimit) throw TooLarge();
        try { return JsonSerializer.Deserialize<BotUpdate>(buffer.AsSpan(0, bytes)); }
        catch (JsonException) { throw new AppError(400, "invalid_update", "Invalid Telegram update."); }
    }

    private static IncomingTelegramText? ToText(BotUpdate? update)
    {
        if (update is not { Id: >= 0, Message: { Id: > 0, Date: >= 0 and <= 253402300799,
                Sender.IsBot: false, Chat.Type: "private", Text: { Length: > 0 } text } message } ||
            message.Chat!.Id is not { } chatId || chatId == 0 || string.IsNullOrWhiteSpace(text) || text.Contains('\0') ||
            text.TrimStart().StartsWith('/') || message.Entities?.Any(e => e?.Type == "bot_command") == true)
            return null;
        return new(update.Id!.Value, message.Id!.Value, chatId, message.Sender!.FirstName, message.Sender.LastName,
            text, DateTimeOffset.FromUnixTimeSeconds(message.Date!.Value));
    }

    private static AppError TooLarge() => new(413, "update_too_large", "Telegram update is too large.");

    private sealed record BotUpdate([property: JsonPropertyName("update_id")] long? Id,
        [property: JsonPropertyName("message")] BotMessage? Message);
    private sealed record BotMessage([property: JsonPropertyName("message_id")] long? Id,
        [property: JsonPropertyName("date")] long? Date,
        [property: JsonPropertyName("from")] BotSender? Sender,
        [property: JsonPropertyName("chat")] BotChat? Chat,
        [property: JsonPropertyName("text")] string? Text,
        [property: JsonPropertyName("entities")] BotEntity?[]? Entities);
    private sealed record BotChat([property: JsonPropertyName("id")] long? Id,
        [property: JsonPropertyName("type")] string? Type);
    private sealed record BotSender([property: JsonPropertyName("is_bot")] bool? IsBot,
        [property: JsonPropertyName("first_name")] string? FirstName,
        [property: JsonPropertyName("last_name")] string? LastName);
    private sealed record BotEntity([property: JsonPropertyName("type")] string? Type);
}
