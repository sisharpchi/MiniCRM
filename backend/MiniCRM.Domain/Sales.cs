namespace MiniCRM.Domain;

public sealed class Contact
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid WorkspaceId { get; init; }
    public required string Name { get; set; }
    public string? Phone { get; set; }
    public string? PhoneDigits { get; set; }
    public string? Email { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }
    public int Version { get; set; } = 1;
}

public sealed class Note
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid WorkspaceId { get; init; }
    public Guid ContactId { get; init; }
    public required string AuthorId { get; init; }
    public required string Text { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed class Stage
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid WorkspaceId { get; init; }
    public required string Key { get; init; }
    public int SortOrder { get; init; }
    public required string Outcome { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed class Deal
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid WorkspaceId { get; init; }
    public Guid ContactId { get; init; }
    public Guid StageId { get; set; }
    public required string Title { get; set; }
    public decimal? Value { get; set; }
    public string? AssigneeId { get; set; }
    public string Source { get; init; } = "manual";
    public Guid? ChatId { get; init; }
    public DateTimeOffset? ClosedAt { get; set; }
    public string? LossReason { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }
    public int Version { get; set; } = 1;
}

public sealed class FollowUpTask
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid WorkspaceId { get; init; }
    public Guid? DealId { get; init; }
    public string? AssigneeId { get; set; }
    public required string Title { get; set; }
    public DateTimeOffset DueAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public int Version { get; set; } = 1;
}
