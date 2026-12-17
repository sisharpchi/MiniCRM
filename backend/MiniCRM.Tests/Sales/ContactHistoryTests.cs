using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MiniCRM.Domain;
using MiniCRM.Infrastructure.Data;

namespace MiniCRM.Tests.Sales;

public sealed class ContactHistoryTests(PilotFactory factory) : IClassFixture<PilotFactory>
{
    [Fact]
    public async Task Bound_chat_blocks_deletion_and_team_notes_remain_internal()
    {
        using var owner = await factory.UserAsync();
        var workspace = await factory.WorkspaceAsync(owner);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;
        var bot = new TelegramConnection
        {
            WorkspaceId = workspace, Username = "example_bot", BotUserId = 4501,
            State = "disconnected", CreatedAt = now, UpdatedAt = now
        };
        var contact = new Contact { WorkspaceId = workspace, Name = "Visitor", CreatedAt = now, UpdatedAt = now };
        var chat = new Chat
        {
            WorkspaceId = workspace, ConnectionId = bot.Id, ContactId = contact.Id,
            ExternalChatId = 101, CreatedAt = now
        };
        db.AddRange(bot, contact, chat);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var path = $"/api/workspaces/{workspace}/contacts/{contact.Id}";
        using var deletion = new HttpRequestMessage(HttpMethod.Delete, path);
        deletion.Headers.IfMatch.ParseAdd("\"1\"");
        using var result = await owner.SendAsync(deletion);
        Assert.Equal(HttpStatusCode.Conflict, result.StatusCode);
        using var note = await owner.PostAsJsonAsync($"{path}/notes", new { text = "Internal only" });
        Assert.Equal(HttpStatusCode.Created, note.StatusCode);
        Assert.False(await db.Messages.AnyAsync(m => m.WorkspaceId == workspace));
        Assert.True(await db.Notes.AnyAsync(n => n.WorkspaceId == workspace && n.ContactId == contact.Id));
    }

    [Fact]
    public async Task Lost_deal_alone_preserves_contact_and_history()
    {
        using var owner = await factory.UserAsync();
        var workspace = await factory.WorkspaceAsync(owner);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stage = await db.Stages.SingleAsync(s => s.WorkspaceId == workspace && s.Key == "lost");
        var now = DateTimeOffset.UtcNow;
        var contact = new Contact { WorkspaceId = workspace, Name = "Example", CreatedAt = now, UpdatedAt = now };
        var deal = new Deal
        {
            WorkspaceId = workspace, ContactId = contact.Id, StageId = stage.Id, Title = "Declined quote",
            CreatedAt = now, ClosedAt = now, UpdatedAt = now
        };
        db.AddRange(contact, deal);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        using var request = new HttpRequestMessage(HttpMethod.Delete, $"/api/workspaces/{workspace}/contacts/{contact.Id}");
        request.Headers.IfMatch.ParseAdd("\"1\"");
        using var response = await owner.SendAsync(request);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("contact_in_use", problem.GetProperty("code").GetString());
        Assert.True(await db.Contacts.AnyAsync(c => c.Id == contact.Id));
        Assert.True(await db.Deals.AnyAsync(d => d.Id == deal.Id && d.ContactId == contact.Id));
    }
}
