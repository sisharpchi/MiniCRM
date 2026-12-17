namespace MiniCRM.Application.Features.Telegram;

public sealed record TelegramBot(long Id, string Username);

public interface ITelegramProvider
{
    Task<TelegramBot?> GetBotAsync(string token, CancellationToken ct);
    Task<string?> GetWebhookAsync(string token, CancellationToken ct);
    Task<bool> RegisterWebhookAsync(string token, Uri url, string secret, CancellationToken ct);
    Task<bool> DeleteWebhookAsync(string token, CancellationToken ct);
    Task<TelegramSendResult> SendAsync(string token, long chatId, string text, CancellationToken ct);
}

public enum TelegramDelivery { Unknown, Accepted, Failed }

public readonly record struct TelegramSendResult(TelegramDelivery State, long? ProviderMessageId = null);

public interface ITelegramProtection
{
    string ProtectToken(Guid workspaceId, string token);
    string? ReadToken(Guid workspaceId, string protectedToken);
    string ProtectPreview(ReplyReview review);
    ReplyReview? ReadPreview(string proof);
}

public sealed record ReplyReview(string Actor, Guid WorkspaceId, Guid DealId, Guid ChatId, Guid ConnectionId,
    int ConnectionVersion, string Recipient, string TextDigest, DateTimeOffset ExpiresAt, Guid Nonce);

public sealed record TelegramConnectionView(string State, string? BotUsername, int Version, bool CanRetry = false);
public sealed record TelegramReplyPreview(string Recipient, string BotUsername, string Text, string Proof, DateTimeOffset ExpiresAt);
public sealed record TelegramAttempt(Guid RequestId, string State, Guid MessageId, DateTimeOffset? AcknowledgedAt, string? AcknowledgedBy);
public sealed record TelegramAttemptResult(TelegramAttempt Attempt, bool Created);
public sealed record TelegramMessage(Guid Id, string Direction, string Text, string State, DateTimeOffset CreatedAt,
    Guid? RequestId, string? ActorId, DateTimeOffset? AcknowledgedAt, string? AcknowledgedBy);
public sealed record IncomingTelegramText(long UpdateId, long MessageId, long ChatId, string? FirstName, string? LastName,
    string Text, DateTimeOffset SentAt);

public sealed record TelegramWebhookAddress(Uri? PublicBaseUrl)
{
    public Uri ForConnection(Guid connectionId) => PublicBaseUrl is { } origin
        ? new Uri(origin, $"/api/telegram/webhook/{connectionId}")
        : throw new Abstractions.AppError(503, "telegram_unavailable", "Telegram setup is unavailable.");
}
