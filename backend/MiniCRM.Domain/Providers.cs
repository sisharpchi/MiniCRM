namespace MiniCRM.Domain;

public sealed class TelegramConnection
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid WorkspaceId { get; init; }
    public long BotUserId { get; init; }
    public required string Username { get; set; }
    public string? ProtectedToken { get; set; }
    public byte[]? SecretDigest { get; set; }
    public string State { get; set; } = "connecting";
    public int Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class Chat
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid WorkspaceId { get; init; }
    public Guid ConnectionId { get; init; }
    public long ExternalChatId { get; init; }
    public Guid ContactId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed class UpdateReceipt
{
    public Guid WorkspaceId { get; init; }
    public Guid ConnectionId { get; init; }
    public long UpdateId { get; init; }
    public DateTimeOffset ReceivedAt { get; init; }
}

public sealed class Message
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid WorkspaceId { get; init; }
    public Guid DealId { get; init; }
    public Guid ChatId { get; init; }
    public Guid ConnectionId { get; init; }
    public long? UpdateId { get; init; }
    public long? ProviderMessageId { get; set; }
    public required string Direction { get; init; }
    public required string Body { get; init; }
    public required string State { get; set; }
    public string? ActorId { get; init; }
    public Guid? RequestId { get; init; }
    public Guid? PreviewNonce { get; init; }
    public byte[]? PayloadDigest { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? AcknowledgedAt { get; set; }
    public string? AcknowledgedBy { get; set; }
}

public sealed class AiUsage
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid WorkspaceId { get; init; }
    public DateOnly Day { get; init; }
    public int Reserved { get; set; }
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
}
