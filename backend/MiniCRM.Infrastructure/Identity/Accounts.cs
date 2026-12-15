using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using MiniCRM.Application.Abstractions;
using MiniCRM.Domain;
using MiniCRM.Infrastructure.Data;

namespace MiniCRM.Infrastructure.Identity;

public sealed class WorkspaceAccess(AppDbContext db) : IWorkspaceAccess, IMemberDirectory
{
    public async Task<Membership> RequireAsync(string userId, Guid workspaceId, CancellationToken ct, bool owner = false)
    {
        var member = await db.Memberships.AsNoTracking()
            .SingleOrDefaultAsync(m => m.WorkspaceId == workspaceId && m.UserId == userId && m.Active, ct);
        if (member is null || owner && member.Role != "owner")
            throw new AppError(403, "access_denied", "Workspace access denied.");
        return member;
    }

    public async Task<IReadOnlyList<MemberDto>> MembersAsync(Guid workspaceId, CancellationToken ct) =>
        await (from member in db.Memberships
               join account in db.Users on member.UserId equals account.Id
               where member.WorkspaceId == workspaceId && member.Active
               orderby account.DisplayName, account.Id
               select new MemberDto(account.Id, account.DisplayName, member.Role)).ToListAsync(ct);
}

public sealed class Accounts(UserManager<Account> users, SignInManager<Account> signIn,
    IHostEnvironment env, IConfiguration config) : IAccounts
{
    public async Task<string> RegisterAsync(string email, string password, string displayName)
    {
        var allowed = config.GetSection("Pilot:VerifiedEmails").GetChildren();
        if (!env.IsDevelopment() && !env.IsEnvironment("Testing")
            && !allowed.Any(entry => string.Equals(entry.Value, email, StringComparison.OrdinalIgnoreCase)))
            throw new AppError(403, "enrollment_closed", "Pilot enrollment required.");

        var account = new Account { Email = email, UserName = email, DisplayName = displayName };
        var result = await users.CreateAsync(account, password);
        if (!result.Succeeded)
            throw new AppError(400, "registration_failed", "Unable to create this account.");
        return account.Id;
    }

    public async Task<SessionDto> LoginAsync(string email, string password)
    {
        var account = await users.FindByEmailAsync(email);
        if (account is null || !(await signIn.PasswordSignInAsync(account, password, false, true)).Succeeded)
            throw new AppError(401, "invalid_credentials", "Sign in failed.");
        return Profile(account);
    }

    public async Task<SessionDto> ProfileAsync(string id) =>
        Profile(await users.FindByIdAsync(id) ?? throw new AppError(401, "signed_out", "Sign in required."));

    public async Task SignOutAsync(string id)
    {
        if (await users.FindByIdAsync(id) is { } account)
        {
            var result = await users.UpdateSecurityStampAsync(account);
            if (!result.Succeeded) throw new AppError(409, "session_changed", "Refresh your session.");
        }
        await signIn.SignOutAsync();
    }

    private static SessionDto Profile(Account account) => new(account.Id, account.Email!, account.DisplayName);
}
