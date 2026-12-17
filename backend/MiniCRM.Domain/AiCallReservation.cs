namespace MiniCRM.Domain;

public sealed class AiCallReservation
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid WorkspaceId { get; init; }
    public required string UserId { get; init; }
    public DateTimeOffset ReservedAt { get; init; }
}
