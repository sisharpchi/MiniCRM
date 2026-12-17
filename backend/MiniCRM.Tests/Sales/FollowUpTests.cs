using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MiniCRM.Domain;
using MiniCRM.Infrastructure.Data;

namespace MiniCRM.Tests.Sales;

public sealed class FollowUpFactory : PilotFactory
{
    public static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-15T05:00:00Z");

    public FollowUpFactory()
    {
        ConfigureServicesForTest = services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(new FixedClock());
        };
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }
}

public sealed class FollowUpTests(FollowUpFactory factory) : IClassFixture<FollowUpFactory>
{
    [Fact]
    public async Task Classifies_exact_Tashkent_boundaries_and_preserves_completion_on_replay()
    {
        using var user = await factory.UserAsync();
        var workspace = await factory.WorkspaceAsync(user);
        var path = $"/api/workspaces/{workspace}/tasks";
        var nextDay = FollowUpFactory.Now.AddHours(14);
        var fixtures = new (string Bucket, DateTimeOffset Due)[]
        {
            ("overdue", FollowUpFactory.Now.AddMinutes(-1)),
            ("today", FollowUpFactory.Now),
            ("upcoming", nextDay),
            ("later", nextDay.AddDays(7))
        };

        foreach (var (bucket, dueAt) in fixtures)
        {
            var item = await Body(await user.PostAsJsonAsync(path, new { title = bucket, dueAt }), HttpStatusCode.Created);
            Assert.Equal(bucket, item.GetProperty("bucket").GetString());
            Assert.NotEqual(JsonValueKind.Null, item.GetProperty("assigneeId").ValueKind);
        }
        var overdue = (await user.GetFromJsonAsync<JsonElement>(path + "?bucket=overdue")).GetProperty("items").EnumerateArray().Single();
        var itemPath = path + "/" + overdue.GetProperty("id").GetGuid();
        var edited = await Body(await user.PatchAsJsonAsync(itemPath, new
        {
            version = 1, dueAt = FollowUpFactory.Now.AddHours(5), assigneeId = (string?)null
        }), HttpStatusCode.OK);
        Assert.Equal("today", edited.GetProperty("bucket").GetString());
        Assert.Equal(JsonValueKind.Null, edited.GetProperty("assigneeId").ValueKind);

        var completion = new { version = 2, state = "completed" };
        var done = await Body(await user.PatchAsJsonAsync(itemPath, completion), HttpStatusCode.OK);
        var again = await Body(await user.PatchAsJsonAsync(itemPath, completion), HttpStatusCode.OK);
        Assert.Equal(done.GetProperty("completedAt").GetDateTimeOffset(), again.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(done.GetProperty("version").GetInt32(), again.GetProperty("version").GetInt32());
        using var stale = await user.PatchAsJsonAsync(itemPath, new { version = 2, title = "Stale" });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
    }

    [Fact]
    public async Task Counts_each_deal_once_and_scopes_related_ids_and_totals()
    {
        using var atlas = await factory.UserAsync();
        using var bravo = await factory.UserAsync();
        var a = await factory.WorkspaceAsync(atlas);
        var b = await factory.WorkspaceAsync(bravo, "Bravo");
        var (open, _, _) = await SeedDeals(a);
        var (foreign, _, _) = await SeedDeals(b);
        var path = $"/api/workspaces/{a}";
        var dueAt = FollowUpFactory.Now;
        using var denied = await atlas.PostAsJsonAsync(path + "/tasks", new { title = "Foreign", dueAt, dealId = foreign });
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        using var forbidden = await bravo.GetAsync(path + "/dashboard");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        foreach (var title in new[] { "First", "Second" })
            await Body(await atlas.PostAsJsonAsync(path + "/tasks", new { title, dueAt, dealId = open }), HttpStatusCode.Created);
        var summary = await atlas.GetFromJsonAsync<JsonElement>(path + "/dashboard");
        Assert.Equal(2, summary.GetProperty("openCount").GetInt32());
        Assert.Equal("1200000.00", summary.GetProperty("openValue").GetString());
        Assert.Equal(1, summary.GetProperty("unquotedCount").GetInt32());
        Assert.Equal(1, summary.GetProperty("missingFollowUpCount").GetInt32());
        Assert.Equal(1, summary.GetProperty("wonCount").GetInt32());
        Assert.Equal("800000.00", summary.GetProperty("wonValue").GetString());
        Assert.Equal(2, summary.GetProperty("todayCount").GetInt32());
        Assert.Equal(1, summary.GetProperty("stageCounts").GetProperty("lost").GetInt32());
    }

    [Fact]
    public async Task Closing_and_creating_follow_up_cannot_leave_pending_work()
    {
        using var user = await factory.UserAsync();
        var workspace = await factory.WorkspaceAsync(user);
        var (deal, lost, _) = await SeedDeals(workspace);
        var path = $"/api/workspaces/{workspace}";
        var creating = user.PostAsJsonAsync(path + "/tasks", new
        {
            title = "Call", dueAt = FollowUpFactory.Now, dealId = deal
        });
        var closing = user.PatchAsJsonAsync(path + $"/deals/{deal}/stage", new
        {
            stageId = lost, version = 1, confirmClose = true
        });
        using var created = await creating;
        using var closed = await closing;
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        Assert.Contains(created.StatusCode, new[] { HttpStatusCode.Created, HttpStatusCode.Conflict });
        var pending = await user.GetFromJsonAsync<JsonElement>(path + $"/tasks?dealId={deal}&state=pending");
        Assert.Equal(0, pending.GetProperty("items").GetArrayLength());
    }

    private async Task<(Guid Open, Guid Lost, Guid Contact)> SeedDeals(Guid workspace)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = FollowUpFactory.Now;
        var stages = await db.Stages.Where(s => s.WorkspaceId == workspace).ToDictionaryAsync(s => s.Key, s => s.Id);
        var contact = new Contact { WorkspaceId = workspace, Name = "Synthetic", CreatedAt = now, UpdatedAt = now };
        db.Contacts.Add(contact);
        Deal Row(string stage, decimal? value, bool closed = false) => new()
        {
            WorkspaceId = workspace, ContactId = contact.Id, StageId = stages[stage],
            Title = stage, Value = value, CreatedAt = now, UpdatedAt = now, ClosedAt = closed ? now : null
        };
        var open = Row("negotiation", 1200000m);
        db.Deals.AddRange(Row("new", null), open, Row("won", 800000m, true), Row("lost", 400000m, true));
        await db.SaveChangesAsync();
        return (open.Id, stages["lost"], contact.Id);
    }

    private static async Task<JsonElement> Body(HttpResponseMessage response, HttpStatusCode status)
    {
        using (response)
        {
            Assert.Equal(status, response.StatusCode);
            return await response.Content.ReadFromJsonAsync<JsonElement>();
        }
    }
}
