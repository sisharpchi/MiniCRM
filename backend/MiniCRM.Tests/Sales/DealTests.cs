using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MiniCRM.Domain;
using MiniCRM.Infrastructure.Data;

namespace MiniCRM.Tests.Sales;

public sealed class DealTests(PilotFactory factory) : IClassFixture<PilotFactory>
{
    [Fact]
    public async Task Board_preserves_exact_values_and_filters_and_pages_scoped_totals()
    {
        using var owner = await factory.UserAsync();
        using var outsider = await factory.UserAsync();
        var (root, contactId, stages) = await SetupAsync(owner);
        var (foreign, foreignContact, foreignStages) = await SetupAsync(outsider);
        await CreateAsync(outsider, foreign, new { contactId = foreignContact, title = "Example", value = "500" });
        var deal = await CreateAsync(owner, root, new { contactId, title = "  Desk  " });
        Assert.Equal("Desk", deal.GetProperty("title").GetString());
        Assert.Equal(stages["new"], deal.GetProperty("stageId").GetGuid());
        Assert.Equal("manual", deal.GetProperty("source").GetString());
        Assert.Equal(JsonValueKind.Null, deal.GetProperty("value").ValueKind);
        Assert.False(deal.GetProperty("replyEligible").GetBoolean());

        foreach (var value in new[] { "12.345", "-1", "1,20", "1e2", "10000000000000000.00", "12.340" })
        {
            using var invalid = await owner.PostAsJsonAsync(root + "/deals", new { contactId, title = "Invalid", value });
            await ExpectErrorAsync(invalid, HttpStatusCode.BadRequest, "invalid_value");
        }
        using var wrongType = await owner.PostAsJsonAsync(root + "/deals", new { contactId, title = "Invalid", value = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, wrongType.StatusCode);
        using var foreignContactWrite = await owner.PostAsJsonAsync(root + "/deals", new { contactId = foreignContact, title = "Invalid" });
        Assert.Equal(HttpStatusCode.NotFound, foreignContactWrite.StatusCode);
        using var foreignStage = await owner.GetAsync(root + $"/deals?stageId={foreignStages["new"]}");
        Assert.Equal(HttpStatusCode.NotFound, foreignStage.StatusCode);
        using var forbidden = await outsider.GetAsync(root + "/deals");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        await CreateAsync(owner, root, new { contactId, title = "Quoted", value = "9999999999999999.99" });
        var zero = await CreateAsync(owner, root, new { contactId, title = "Zero", value = "0" });
        Assert.Equal("0.00", zero.GetProperty("value").GetString());
        var list = await owner.GetFromJsonAsync<JsonElement>(root + "/deals?limit=1&q=LOLA");
        Assert.Single(list.GetProperty("items").EnumerateArray());
        var total = list.GetProperty("stageCounts")[0];
        Assert.Equal(3, total.GetProperty("count").GetInt32());
        Assert.Equal(1, total.GetProperty("unquotedCount").GetInt32());
        Assert.Equal("9999999999999999.99", total.GetProperty("knownValue").GetString());
        var cursor = Uri.EscapeDataString(list.GetProperty("nextCursor").GetString()!);
        var next = await owner.GetFromJsonAsync<JsonElement>(root + $"/deals?limit=2&q=LOLA&cursor={cursor}");
        Assert.Equal(2, next.GetProperty("items").GetArrayLength());
        using var wrongFilter = await owner.GetAsync(root + $"/deals?limit=2&q=desk&cursor={cursor}");
        await ExpectErrorAsync(wrongFilter, HttpStatusCode.BadRequest, "invalid_cursor");
    }

    [Fact]
    public async Task Two_sessions_detect_stale_edits_and_open_stage_moves_persist()
    {
        using var owner = await factory.UserAsync();
        using var member = await factory.UserAsync();
        var (root, contactId, stages) = await SetupAsync(owner);
        using var invitation = await owner.PostAsync(root + "/invites", null);
        invitation.EnsureSuccessStatusCode();
        var code = (await invitation.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString();
        using var accept = await member.PostAsJsonAsync("/api/invites/accept", new { code });
        accept.EnsureSuccessStatusCode();
        var memberId = (await member.GetFromJsonAsync<JsonElement>("/api/auth/me")).GetProperty("userId").GetString();
        var deal = await CreateAsync(owner, root, new { contactId, title = "Consultation", assigneeId = memberId });
        var path = root + "/deals/" + deal.GetProperty("id").GetGuid();
        Assert.Equal(memberId, (await member.GetFromJsonAsync<JsonElement>(path)).GetProperty("assigneeId").GetString());
        var same = await MoveAsync(owner, path, stages["new"], 1);
        Assert.Equal(1, same.GetProperty("deal").GetProperty("version").GetInt32());
        var moved = await MoveAsync(member, path, stages["contacted"], 1);
        Assert.Equal(2, moved.GetProperty("deal").GetProperty("version").GetInt32());
        using var staleMove = await owner.PatchAsJsonAsync(path + "/stage", new { stageId = stages["negotiation"], version = 1 });
        await ExpectErrorAsync(staleMove, HttpStatusCode.Conflict, "stale_version");
        using var staleEdit = await owner.PutAsJsonAsync(path, new { title = "Stale", value = "7.00", version = 1 });
        await ExpectErrorAsync(staleEdit, HttpStatusCode.Conflict, "stale_version");
        var list = await owner.GetFromJsonAsync<JsonElement>(root + $"/deals?stageId={stages["contacted"]}");
        Assert.Equal(stages["contacted"], Assert.Single(list.GetProperty("items").EnumerateArray()).GetProperty("stageId").GetGuid());

        using var remove = await owner.DeleteAsync(root + "/members/" + memberId);
        Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);
        using var inactive = await owner.PutAsJsonAsync(path, new { title = "Consultation", value = "7.00", assigneeId = memberId, version = 3 });
        Assert.Equal(HttpStatusCode.NotFound, inactive.StatusCode);
    }

    [Fact]
    public async Task Close_is_confirmed_and_cancels_only_pending_tasks_while_preserving_history()
    {
        using var owner = await factory.UserAsync();
        var (root, contactId, stages) = await SetupAsync(owner);
        var workspaceId = Guid.Parse(root.Split('/')[^1]);
        var deal = await CreateAsync(owner, root, new { contactId, title = "Example" });
        var dealId = deal.GetProperty("id").GetGuid();
        var path = root + "/deals/" + dealId;
        using var noConfirmation = await owner.PatchAsJsonAsync(path + "/stage", new { stageId = stages["won"], version = 1 });
        await ExpectErrorAsync(noConfirmation, HttpStatusCode.BadRequest, "close_confirmation_required");
        using var unquoted = await owner.PatchAsJsonAsync(path + "/stage", new { stageId = stages["won"], version = 1, confirmClose = true });
        await ExpectErrorAsync(unquoted, HttpStatusCode.BadRequest, "value_required");
        using var edit = await owner.PutAsJsonAsync(path, new { title = "Example", value = "0", version = 1 });
        edit.EnsureSuccessStatusCode();

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;
        db.Tasks.AddRange(
            Task(workspaceId, dealId, "First", now.AddHours(1)),
            Task(workspaceId, dealId, "Second", now.AddHours(2)),
            Task(workspaceId, dealId, "Completed", now, completedAt: now));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var before = await owner.GetFromJsonAsync<JsonElement>(path);
        Assert.Equal(2, before.GetProperty("pendingTaskCount").GetInt32());
        Assert.Equal("First", before.GetProperty("nextTask").GetProperty("title").GetString());

        var closed = await MoveAsync(owner, path, stages["won"], 2, true);
        Assert.Equal(2, closed.GetProperty("cancelledTaskCount").GetInt32());
        var saved = await owner.GetFromJsonAsync<JsonElement>(path);
        var closedAt = saved.GetProperty("closedAt").GetDateTimeOffset();
        Assert.Equal(TimeSpan.Zero, closedAt.Offset);
        Assert.Equal(stages["won"], saved.GetProperty("stageId").GetGuid());
        Assert.Equal(JsonValueKind.Null, saved.GetProperty("nextTask").ValueKind);
        var tasks = await db.Tasks.AsNoTracking().Where(task => task.WorkspaceId == workspaceId && task.DealId == dealId).ToListAsync();
        Assert.Equal(2, tasks.Count(task => task.CancelledAt == closedAt && task.Version == 2));
        Assert.Single(tasks, task => task.CompletedAt.HasValue && task.CancelledAt == null && task.Version == 1);
        using var reopen = await owner.PatchAsJsonAsync(path + "/stage", new { stageId = stages["new"], version = 3 });
        await ExpectErrorAsync(reopen, HttpStatusCode.Conflict, "deal_closed");
        using var modify = await owner.PutAsJsonAsync(path, new { title = "Changed", value = "1", version = 3 });
        await ExpectErrorAsync(modify, HttpStatusCode.Conflict, "deal_closed");
    }

    [Fact]
    public async Task Closing_waits_for_task_creation_and_unresolved_reply_delivery()
    {
        using var owner = await factory.UserAsync();
        var (root, contactId, stages) = await SetupAsync(owner);
        var workspaceId = Guid.Parse(root.Split('/')[^1]);
        var ownerId = (await owner.GetFromJsonAsync<JsonElement>("/api/auth/me")).GetProperty("userId").GetString()!;
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;
        var bot = new TelegramConnection
        {
            WorkspaceId = workspaceId, BotUserId = 4456123, Username = "example_bot",
            State = "active", ProtectedToken = "fixture", SecretDigest = [1],
            CreatedAt = now, UpdatedAt = now
        };
        var chat = new Chat
        {
            WorkspaceId = workspaceId, ConnectionId = bot.Id, ContactId = contactId,
            ExternalChatId = 1, CreatedAt = now
        };
        var deal = new Deal
        {
            WorkspaceId = workspaceId, StageId = stages["new"], ContactId = contactId, ChatId = chat.Id,
            Title = "Inquiry", Source = "telegram", CreatedAt = now, UpdatedAt = now
        };
        var attempt = new Message
        {
            WorkspaceId = workspaceId, DealId = deal.Id, ChatId = chat.Id, ConnectionId = bot.Id,
            ActorId = ownerId, Direction = "outbound", State = "pending", Body = "Example",
            RequestId = Guid.NewGuid(), PreviewNonce = Guid.NewGuid(), PayloadDigest = [1], CreatedAt = now
        };
        db.AddRange(bot, chat, deal, attempt);
        await db.SaveChangesAsync();

        var path = root + "/deals/" + deal.Id;
        var outcome = new { stageId = stages["lost"], version = 1, confirmClose = true, lossReason = "  Declined  " };
        Assert.True((await owner.GetFromJsonAsync<JsonElement>(path)).GetProperty("replyEligible").GetBoolean());
        using var pending = await owner.PatchAsJsonAsync(path + "/stage", outcome);
        await ExpectErrorAsync(pending, HttpStatusCode.Conflict, "reply_pending");
        await db.Messages.Where(message => message.Id == attempt.Id).ExecuteUpdateAsync(update =>
            update.SetProperty(message => message.CreatedAt, now.AddMinutes(-2)));
        using var expired = await owner.PatchAsJsonAsync(path + "/stage", outcome);
        await ExpectErrorAsync(expired, HttpStatusCode.Conflict, "reply_unknown");
        attempt.State = "unknown";
        await db.SaveChangesAsync();
        using var unknown = await owner.PatchAsJsonAsync(path + "/stage", outcome);
        await ExpectErrorAsync(unknown, HttpStatusCode.Conflict, "reply_unknown");
        attempt.AcknowledgedAt = now;
        attempt.AcknowledgedBy = ownerId;
        await db.SaveChangesAsync();

        // Use the same transaction and workspace lock the task writer will take.
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.LockWorkspaceAsync(workspaceId, default);
        db.Tasks.Add(Task(workspaceId, deal.Id, "Call back", now));
        await db.SaveChangesAsync();
        var racingClose = MoveAsync(owner, path, stages["lost"], 1, true, "  Declined  ");
        await transaction.CommitAsync();
        var closed = await racingClose;
        Assert.Equal(1, closed.GetProperty("cancelledTaskCount").GetInt32());
        Assert.Equal("Declined", closed.GetProperty("deal").GetProperty("lossReason").GetString());
        Assert.False(closed.GetProperty("deal").GetProperty("replyEligible").GetBoolean());
        Assert.False(await db.Tasks.AnyAsync(task => task.DealId == deal.Id && task.CancelledAt == null));
    }

    private async Task<(string Root, Guid Contact, Dictionary<string, Guid> Stages)> SetupAsync(HttpClient client)
    {
        var root = $"/api/workspaces/{await factory.WorkspaceAsync(client)}";
        using var contact = await client.PostAsJsonAsync(root + "/contacts", new { name = "Lola" });
        contact.EnsureSuccessStatusCode();
        var id = (await contact.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var stages = await client.GetFromJsonAsync<JsonElement[]>(root + "/stages");
        Assert.Equal(["new", "contacted", "negotiation", "won", "lost"], stages!.Select(stage => stage.GetProperty("key").GetString()));
        return (root, id, stages!.ToDictionary(stage => stage.GetProperty("key").GetString()!, stage => stage.GetProperty("id").GetGuid()));
    }

    private static async Task<JsonElement> CreateAsync(HttpClient client, string root, object input)
    {
        using var response = await client.PostAsJsonAsync(root + "/deals", input);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(root + "/deals/" + body.GetProperty("id").GetGuid(), response.Headers.Location?.ToString());
        return body;
    }

    private static async Task<JsonElement> MoveAsync(HttpClient client, string path, Guid stageId, int version,
        bool? confirmClose = null, string? lossReason = null)
    {
        using var response = await client.PatchAsJsonAsync(path + "/stage", new { stageId, version, confirmClose, lossReason });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task ExpectErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    private static FollowUpTask Task(Guid workspaceId, Guid dealId, string title, DateTimeOffset due, DateTimeOffset? completedAt = null) =>
        new() { WorkspaceId = workspaceId, DealId = dealId, Title = title, DueAt = due, CreatedAt = due, CompletedAt = completedAt };
}
