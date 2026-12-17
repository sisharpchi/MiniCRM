using System.Net.Http.Json;
using System.Text.Json;
using MiniCRM.Application.Features.Telegram;

namespace MiniCRM.Infrastructure.Telegram;

public sealed class TelegramHttpProvider(HttpClient http) : ITelegramProvider
{
    public async Task<TelegramBot?> GetBotAsync(string token, CancellationToken ct)
    {
        var response = await CallAsync(token, "getMe", new { }, ct);
        var result = response.Result;
        if (result.ValueKind == JsonValueKind.Object && result.TryGetProperty("is_bot", out var isBot) &&
            isBot.ValueKind == JsonValueKind.True && result.TryGetProperty("id", out var id) &&
            id.ValueKind == JsonValueKind.Number && id.TryGetInt64(out var botId) && botId > 0 &&
            result.TryGetProperty("username", out var user) && user.ValueKind == JsonValueKind.String &&
            user.GetString() is { Length: > 0 and <= 64 } username)
            return new(botId, username);
        return null;
    }

    public async Task<string?> GetWebhookAsync(string token, CancellationToken ct)
    {
        var response = await CallAsync(token, "getWebhookInfo", new { }, ct);
        return response.Result.ValueKind == JsonValueKind.Object && response.Result.TryGetProperty("url", out var url) &&
            url.ValueKind == JsonValueKind.String ? url.GetString() : null;
    }

    public async Task<bool> RegisterWebhookAsync(string token, Uri url, string secret, CancellationToken ct)
    {
        var response = await CallAsync(token, "setWebhook", new
        {
            url = url.AbsoluteUri, secret_token = secret, allowed_updates = new[] { "message" }, drop_pending_updates = false
        }, ct);
        return response.Result.ValueKind == JsonValueKind.True;
    }

    public async Task<bool> DeleteWebhookAsync(string token, CancellationToken ct)
    {
        var response = await CallAsync(token, "deleteWebhook", new { drop_pending_updates = false }, ct);
        return response.Result.ValueKind == JsonValueKind.True;
    }

    public async Task<TelegramSendResult> SendAsync(string token, long chatId, string text, CancellationToken ct)
    {
        var response = await CallAsync(token, "sendMessage", new { chat_id = chatId, text }, ct);
        if (response.Rejected) return new(TelegramDelivery.Failed);
        if (response.Result.ValueKind == JsonValueKind.Object && response.Result.TryGetProperty("message_id", out var value) &&
            value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var id) && id > 0)
            return new(TelegramDelivery.Accepted, id);
        return new(TelegramDelivery.Unknown);
    }

    private async Task<ProviderResponse> CallAsync(string token, string method, object data, CancellationToken ct)
    {
        try
        {
            using var response = await http.PostAsJsonAsync($"bot{token}/{method}", data, ct);
            using var document = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(ct));
            var body = document.RootElement;
            if (body.ValueKind != JsonValueKind.Object || !body.TryGetProperty("ok", out var ok)) return default;
            if (response.IsSuccessStatusCode && ok.ValueKind == JsonValueKind.True && body.TryGetProperty("result", out var result))
                return new(result.Clone(), false);
            var rejected = (int)response.StatusCode is >= 400 and < 500 && ok.ValueKind == JsonValueKind.False;
            return new(default, rejected);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException or JsonException)
        {
            // The request URI carries the credential and provider responses may include customer content.
            return default;
        }
    }

    private readonly record struct ProviderResponse(JsonElement Result, bool Rejected);
}
