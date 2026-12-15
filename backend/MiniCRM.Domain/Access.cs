namespace MiniCRM.Domain;

public sealed class Workspace
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Name { get; init; }
    public string Currency { get; init; } = "UZS";
    public string Zone { get; init; } = "Asia/Tashkent";
    public bool AiEnabled { get; set; }
    public int Version { get; set; } = 1;
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed class Membership
{
    public Guid WorkspaceId { get; init; }
    public required string UserId { get; init; }
    public string Role { get; init; } = "member";
    public DateTimeOffset JoinedAt { get; set; }
    public DateTimeOffset? RemovedAt { get; set; }
    public bool Active { get; set; } = true;
}

public sealed class JoinCode
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid WorkspaceId { get; init; }
    public required byte[] Digest { get; init; }
    public required string CreatedBy { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
    public DateTimeOffset? RevokedAt { get; set; }
    public DateTimeOffset? RedeemedAt { get; set; }

    public bool IsAvailable(DateTimeOffset now) =>
        RevokedAt is null && RedeemedAt is null && ExpiresAt > now;
}
