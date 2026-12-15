namespace MiniCRM.Application.Abstractions;

public record MemberDto(string UserId, string DisplayName, string Role);

public interface IMemberDirectory
{
    Task<IReadOnlyList<MemberDto>> MembersAsync(Guid workspaceId, CancellationToken ct);
}

public record SessionDto(string UserId, string Email, string DisplayName);

public interface IAccounts
{
    Task<string> RegisterAsync(string email, string password, string displayName);
    Task<SessionDto> LoginAsync(string email, string password);
    Task<SessionDto> ProfileAsync(string id);
    Task SignOutAsync(string id);
}
