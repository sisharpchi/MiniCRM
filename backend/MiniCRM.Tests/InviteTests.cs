using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MiniCRM.Domain;
using MiniCRM.Infrastructure.Data;

namespace MiniCRM.Tests;

public class InviteTests(PilotFactory factory) : IClassFixture<PilotFactory>
{
    private static async Task<(Guid Id, string Code)> InviteAsync(HttpClient owner, Guid workspace)
    {
        using var response = await owner.PostAsync($"/api/workspaces/{workspace}/invites", null);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (result.GetProperty("id").GetGuid(), result.GetProperty("code").GetString()!);
    }

    [Fact]
    public async Task Concurrent_redeemers_can_only_add_one_member()
    {
        using var owner = await factory.UserAsync();
        using var first = await factory.UserAsync();
        using var second = await factory.UserAsync();
        var workspace = await factory.WorkspaceAsync(owner);
        var (_, code) = await InviteAsync(owner, workspace);
        using var preview = await first.PostAsJsonAsync("/api/invites/preview", new { code });
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        Assert.Equal("Atlas", (await preview.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("name").GetString());

        var results = await Task.WhenAll(
            first.PostAsJsonAsync("/api/invites/accept", new { code }),
            second.PostAsJsonAsync("/api/invites/accept", new { code }));
        using var accepted = Assert.Single(results, r => r.StatusCode == HttpStatusCode.OK);
        using var rejected = Assert.Single(results, r => r.StatusCode == HttpStatusCode.NotFound);
        var joined = await accepted.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(workspace, joined.GetProperty("id").GetGuid());
        Assert.Equal("member", joined.GetProperty("role").GetString());

        var members = await owner.GetFromJsonAsync<JsonElement>($"/api/workspaces/{workspace}/members");
        var roles = members.GetProperty("items").EnumerateArray().Select(m => m.GetProperty("role").GetString());
        Assert.Equal(["member", "owner"], roles.Order());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Expired_or_revoked_code_cannot_be_previewed_or_redeemed(bool expire)
    {
        using var owner = await factory.UserAsync();
        using var guest = await factory.UserAsync();
        var workspace = await factory.WorkspaceAsync(owner);
        var (id, code) = await InviteAsync(owner, workspace);
        var uri = $"/api/workspaces/{workspace}/invites";
        var invites = await owner.GetFromJsonAsync<JsonElement>(uri);
        var invite = Assert.Single(invites.GetProperty("items").EnumerateArray());
        Assert.Equal(id, invite.GetProperty("id").GetGuid());
        Assert.False(invite.TryGetProperty("code", out _));

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var saved = await db.JoinCodes.AsNoTracking().SingleAsync(c => c.Id == id);
        Assert.Equal(TimeSpan.FromHours(24), saved.ExpiresAt - saved.CreatedAt);
        Assert.False(saved.IsAvailable(saved.ExpiresAt));
        if (expire)
        {
            await db.JoinCodes.Where(c => c.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.ExpiresAt, saved.CreatedAt));
        }
        else
        {
            using var revoke = await owner.DeleteAsync($"{uri}/{id}");
            Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
        }

        using var preview = await guest.PostAsJsonAsync("/api/invites/preview", new { code });
        using var accept = await guest.PostAsJsonAsync("/api/invites/accept", new { code });
        Assert.Equal(HttpStatusCode.NotFound, preview.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, accept.StatusCode);
        Assert.Equal(1, await db.Memberships.CountAsync(m => m.WorkspaceId == workspace));
    }

    [Fact]
    public async Task Removal_releases_work_without_losing_authorship_and_revokes_existing_session()
    {
        using var owner = await factory.UserAsync();
        using var member = await factory.UserAsync();
        var workspace = await factory.WorkspaceAsync(owner);
        var root = $"/api/workspaces/{workspace}";
        var (_, code) = await InviteAsync(owner, workspace);
        using var joined = await member.PostAsJsonAsync("/api/invites/accept", new { code });
        Assert.Equal(HttpStatusCode.OK, joined.StatusCode);
        var ownerId = (await owner.GetFromJsonAsync<JsonElement>("/api/auth/me")).GetProperty("userId").GetString();
        var memberId = (await member.GetFromJsonAsync<JsonElement>("/api/auth/me")).GetProperty("userId").GetString()!;
        using var issue = await member.PostAsync($"{root}/invites", null);
        Assert.Equal(HttpStatusCode.Forbidden, issue.StatusCode);
        using var self = await owner.DeleteAsync($"{root}/members/{ownerId}");
        Assert.Equal(HttpStatusCode.Conflict, self.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await member.GetAsync($"{root}/settings")).StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stage = await db.Stages.SingleAsync(s => s.WorkspaceId == workspace && s.Key == "new");
        var now = DateTimeOffset.UtcNow;
        var contact = new Contact { WorkspaceId = workspace, Name = "Example", CreatedAt = now, UpdatedAt = now };
        var deal = new Deal
        {
            WorkspaceId = workspace, StageId = stage.Id, ContactId = contact.Id, AssigneeId = memberId,
            Title = "Example deal", CreatedAt = now, UpdatedAt = now
        };
        var pending = new FollowUpTask
        {
            WorkspaceId = workspace, DealId = deal.Id, AssigneeId = memberId,
            Title = "Follow up", CreatedAt = now, DueAt = now.AddDays(1)
        };
        var note = new Note
        {
            WorkspaceId = workspace, ContactId = contact.Id, AuthorId = memberId, Text = "Example", CreatedAt = now
        };
        db.AddRange(contact, deal, pending, note);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        using var remove = await owner.DeleteAsync($"{root}/members/{memberId}");
        Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync($"{root}/settings")).StatusCode);
        var membership = await db.Memberships.SingleAsync(m => m.WorkspaceId == workspace && m.UserId == memberId);
        Assert.False(membership.Active);
        Assert.NotNull(membership.RemovedAt);
        Assert.Null((await db.Deals.SingleAsync(d => d.Id == deal.Id)).AssigneeId);
        Assert.Null((await db.Tasks.SingleAsync(t => t.Id == pending.Id)).AssigneeId);
        Assert.Equal(memberId, (await db.Notes.SingleAsync(n => n.Id == note.Id)).AuthorId);
    }
}
