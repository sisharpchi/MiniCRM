using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using MiniCRM.Domain;

namespace MiniCRM.Application.Abstractions;

public interface IAppDbContext
{
    DatabaseFacade Database { get; }
    DbSet<Workspace> Workspaces { get; }
    DbSet<Membership> Memberships { get; }
    DbSet<JoinCode> JoinCodes { get; }
    DbSet<Contact> Contacts { get; }
    DbSet<Note> Notes { get; }
    DbSet<Stage> Stages { get; }
    DbSet<Deal> Deals { get; }
    DbSet<FollowUpTask> Tasks { get; }
    DbSet<TelegramConnection> TelegramConnections { get; }
    DbSet<Chat> Chats { get; }
    DbSet<UpdateReceipt> UpdateReceipts { get; }
    DbSet<Message> Messages { get; }
    DbSet<AiUsage> AiUsages { get; }
    DbSet<AiCallReservation> AiCallReservations { get; }
    Task LockWorkspaceAsync(Guid workspaceId, CancellationToken ct);
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

public interface IWorkspaceAccess
{
    Task<Membership> RequireAsync(string userId, Guid workspaceId, CancellationToken ct, bool owner = false);
}

public sealed class AppError(int status, string code, string title) : Exception(title)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}
