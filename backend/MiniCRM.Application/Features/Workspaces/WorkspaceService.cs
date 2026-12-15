using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MiniCRM.Application.Abstractions;
using MiniCRM.Domain;

namespace MiniCRM.Application.Features.Workspaces;

public static class WorkspaceRegistration
{
    public static IServiceCollection AddWorkspaces(this IServiceCollection services) =>
        services.AddScoped<WorkspaceService>().AddScoped<TeamService>();
}

public sealed record WorkspaceDto(Guid Id, string Name, string Role, string Zone, string Currency, bool AiEnabled, int Version);
public sealed record SettingsDto(string Name, string Zone, string Currency, bool AiEnabled, int Version);

public sealed class WorkspaceService(
    IAppDbContext db, IWorkspaceAccess access, IMemberDirectory directory, TimeProvider clock)
{
    public Task<List<WorkspaceDto>> ListAsync(string userId, CancellationToken ct) =>
        (from m in db.Memberships.AsNoTracking()
         join w in db.Workspaces.AsNoTracking() on m.WorkspaceId equals w.Id
         where m.UserId == userId && m.Active
         orderby w.CreatedAt descending, w.Id
         select new WorkspaceDto(w.Id, w.Name, m.Role, w.Zone, w.Currency, w.AiEnabled, w.Version))
        .ToListAsync(ct);

    public async Task<WorkspaceDto> CreateAsync(string userId, string? name, CancellationToken ct)
    {
        name = name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 100 || name.Contains('\0'))
            throw new AppError(400, "invalid_name", "Workspace name must contain 1–100 characters");

        var now = clock.GetUtcNow();
        var workspace = new Workspace { Name = name, CreatedAt = now };
        var owner = new Membership { WorkspaceId = workspace.Id, UserId = userId, Role = "owner", JoinedAt = now };
        db.Workspaces.Add(workspace);
        db.Memberships.Add(owner);
        string[] keys = ["new", "contacted", "negotiation", "won", "lost"];
        db.Stages.AddRange(keys.Select((key, index) => new Stage
        {
            WorkspaceId = workspace.Id,
            Key = key,
            Outcome = key is "won" or "lost" ? key : "open",
            SortOrder = index,
            CreatedAt = now
        }));
        await db.SaveChangesAsync(ct);
        return new(workspace.Id, name, owner.Role, workspace.Zone, workspace.Currency, workspace.AiEnabled, workspace.Version);
    }

    public async Task<SettingsDto> SettingsAsync(string userId, Guid workspaceId, CancellationToken ct)
    {
        await access.RequireAsync(userId, workspaceId, ct);
        return await db.Workspaces.AsNoTracking().Where(w => w.Id == workspaceId)
            .Select(w => new SettingsDto(w.Name, w.Zone, w.Currency, w.AiEnabled, w.Version))
            .SingleAsync(ct);
    }

    public async Task<IReadOnlyList<MemberDto>> MembersAsync(string userId, Guid workspaceId, CancellationToken ct)
    {
        await access.RequireAsync(userId, workspaceId, ct);
        return await directory.MembersAsync(workspaceId, ct);
    }
}
