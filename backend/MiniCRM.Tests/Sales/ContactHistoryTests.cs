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
