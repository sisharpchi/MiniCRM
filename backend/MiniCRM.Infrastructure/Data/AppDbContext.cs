using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using MiniCRM.Application.Abstractions;
using MiniCRM.Domain;

namespace MiniCRM.Infrastructure.Data;

public sealed class Account : IdentityUser
{
    public required string DisplayName { get; init; }
}

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<Account>(options), IAppDbContext
{
    public DbSet<Workspace> Workspaces => Set<Workspace>();
    public DbSet<Membership> Memberships => Set<Membership>();
    public DbSet<JoinCode> JoinCodes => Set<JoinCode>();
    public DbSet<Contact> Contacts => Set<Contact>();
    public DbSet<Note> Notes => Set<Note>();
    public DbSet<Stage> Stages => Set<Stage>();
    public DbSet<Deal> Deals => Set<Deal>();
    public DbSet<FollowUpTask> Tasks => Set<FollowUpTask>();
    public DbSet<TelegramConnection> TelegramConnections => Set<TelegramConnection>();
    public DbSet<Chat> Chats => Set<Chat>();
    public DbSet<UpdateReceipt> UpdateReceipts => Set<UpdateReceipt>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<AiUsage> AiUsages => Set<AiUsage>();
    public DbSet<AiCallReservation> AiCallReservations => Set<AiCallReservation>();

    // Serialize related writes only within this business. Never hold this across provider calls.
    public async Task LockWorkspaceAsync(Guid workspaceId, CancellationToken ct)
    {
        if (Database.CurrentTransaction is null) throw new InvalidOperationException("Transaction required.");
        await Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM \"Workspaces\" WHERE \"Id\" = {workspaceId} FOR UPDATE", ct);
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.Entity<Account>().Property(a => a.DisplayName).HasMaxLength(100);
        var ws = model.Entity<Workspace>();
        ws.Property(w => w.Name).HasMaxLength(100);
        ws.Property(w => w.Version).IsConcurrencyToken();
        var members = model.Entity<Membership>();
        members.HasKey(m => new { m.WorkspaceId, m.UserId });
        members.HasOne<Account>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Restrict);
        members.HasOne<Workspace>().WithMany().HasForeignKey(m => m.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
        members.HasIndex(m => m.WorkspaceId).IsUnique().HasFilter("\"Role\" = 'owner' AND \"Active\"");
        members.ToTable(t => t.HasCheckConstraint("CK_Membership_Role",
            """("Role" = 'member' OR ("Role" = 'owner' AND "Active")) AND "Active" = ("RemovedAt" IS NULL)"""));
        var codes = model.Entity<JoinCode>();
        codes.HasIndex(c => c.Digest).IsUnique();
        codes.HasOne<Membership>().WithMany().HasForeignKey(c => new { c.WorkspaceId, c.CreatedBy })
            .OnDelete(DeleteBehavior.Restrict);
        model.ConfigureSales();
        model.ConfigureProviders();
    }
}
