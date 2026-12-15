using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using MiniCRM.Application.Abstractions;
using MiniCRM.Domain;

namespace MiniCRM.Application.Features.Workspaces;

public record Invitation(Guid Id, DateTimeOffset ExpiresAt, string State, string? Code = null);

public sealed class TeamService(IAppDbContext db, IWorkspaceAccess access, TimeProvider time)
{
    public async Task<List<Invitation>> ListAsync(string actor, Guid workspace, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspace, ct, owner: true);
        var now = time.GetUtcNow();
        return await db.JoinCodes.AsNoTracking().Where(c => c.WorkspaceId == workspace)
            .OrderByDescending(c => c.CreatedAt).ThenBy(c => c.Id)
            .Select(c => new Invitation(c.Id, c.ExpiresAt, c.RedeemedAt != null ? "used" :
                c.RevokedAt != null ? "revoked" : c.ExpiresAt <= now ? "expired" : "active", null))
            .ToListAsync(ct);
    }

    public async Task<Invitation> IssueAsync(string actor, Guid workspace, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspace, ct, owner: true);
        var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var now = time.GetUtcNow();
        var row = new JoinCode
        {
            WorkspaceId = workspace, CreatedBy = actor, Digest = Digest(code),
            CreatedAt = now, ExpiresAt = now.AddHours(24)
        };
        db.JoinCodes.Add(row);
        await db.SaveChangesAsync(ct);
        return new(row.Id, row.ExpiresAt, "active", code);
    }

    public async Task RevokeAsync(string actor, Guid workspace, Guid id, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspace, ct, owner: true);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockWorkspaceAsync(workspace, ct);
        var row = await db.JoinCodes.SingleOrDefaultAsync(c => c.WorkspaceId == workspace && c.Id == id, ct);
        var now = time.GetUtcNow();
        if (row is null || !row.IsAvailable(now)) throw Unavailable();
        row.RevokedAt = now;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<string> PreviewAsync(string? code, CancellationToken ct)
    {
        var row = await ResolveAsync(code, ct);
        return await db.Workspaces.Where(w => w.Id == row.WorkspaceId).Select(w => w.Name).SingleAsync(ct);
    }

    public async Task<WorkspaceDto> AcceptAsync(string actor, string? code, CancellationToken ct)
    {
        var candidate = await ResolveAsync(code, ct);
        var id = candidate.WorkspaceId;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockWorkspaceAsync(id, ct);
        // Re-read after taking the lock. Another redemption or revocation may have won.
        var invite = await db.JoinCodes.SingleAsync(c => c.WorkspaceId == id && c.Id == candidate.Id, ct);
        var now = time.GetUtcNow();
        if (!invite.IsAvailable(now)) throw Unavailable();
        var membership = await db.Memberships.SingleOrDefaultAsync(m => m.WorkspaceId == id && m.UserId == actor, ct);
        if (membership is null)
        {
            membership = new Membership { WorkspaceId = id, UserId = actor };
            db.Memberships.Add(membership);
        }
        else if (membership.Active)
            throw new AppError(409, "already_member", "Already a member.");
        membership.Active = true;
        membership.JoinedAt = now;
        membership.RemovedAt = null;
        invite.RedeemedAt = now;
        var w = await db.Workspaces.SingleAsync(w => w.Id == id, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(w.Id, w.Name, membership.Role, w.Zone, w.Currency, w.AiEnabled, w.Version);
    }

    public async Task RemoveAsync(string actor, Guid workspace, string userId, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspace, ct, owner: true);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockWorkspaceAsync(workspace, ct);
        var member = await db.Memberships.SingleOrDefaultAsync(
            m => m.WorkspaceId == workspace && m.UserId == userId && m.Active, ct)
            ?? throw new AppError(404, "no_member", "Member unavailable.");
        if (member.Role == "owner") throw new AppError(409, "owner_required", "Cannot remove the owner.");

        var now = time.GetUtcNow();
        member.Active = false;
        member.RemovedAt = now;
        await db.Deals.Where(d => d.WorkspaceId == workspace && d.AssigneeId == userId && d.ClosedAt == null)
            .ExecuteUpdateAsync(x => x.SetProperty(d => d.AssigneeId, (string?)null)
                .SetProperty(d => d.UpdatedAt, now).SetProperty(d => d.Version, d => d.Version + 1), ct);
        await db.Tasks.Where(t => t.WorkspaceId == workspace && t.AssigneeId == userId &&
                t.CompletedAt == null && t.CancelledAt == null)
            .ExecuteUpdateAsync(x => x.SetProperty(t => t.AssigneeId, (string?)null)
                .SetProperty(t => t.Version, t => t.Version + 1), ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private async Task<JoinCode> ResolveAsync(string? code, CancellationToken ct)
    {
        var trimmed = code?.Trim();
        if (trimmed is not { Length: 64 }) throw Unavailable();
        var digest = Digest(trimmed);
        var row = await db.JoinCodes.AsNoTracking().SingleOrDefaultAsync(c => c.Digest == digest, ct);
        return row is not null && row.IsAvailable(time.GetUtcNow()) ? row : throw Unavailable();
    }

    private static byte[] Digest(string code) => SHA256.HashData(Encoding.UTF8.GetBytes(code));
    private static AppError Unavailable() => new(404, "invalid_invite", "Invitation unavailable.");
}
