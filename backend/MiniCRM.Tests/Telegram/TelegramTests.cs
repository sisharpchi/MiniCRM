using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MiniCRM.Application.Features.Telegram;
using MiniCRM.Infrastructure.Data;

namespace MiniCRM.Tests.Telegram;

public sealed class TelegramTests(TelegramTestFactory factory) : IClassFixture<TelegramTestFactory>
{
    [Fact]
    public async Task Unknown_webhook_and_invalid_secret_are_denied()
    {
        using var webhook = factory.Browser();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/telegram/webhook/{Guid.NewGuid()}")
        {
            Content = JsonContent.Create(new { update_id = 51 })
        };
        request.Headers.Add("X-Telegram-Bot-Api-Secret-Token", "invalid");
        using var response = await webhook.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Owners_bind_one_dedicated_bot_and_disconnect_without_exposing_secrets()
    {
        using var owner = await factory.UserAsync();
        using var member = await factory.UserAsync();
        var (workspace, root) = await WorkspaceAsync(owner);
        await JoinAsync(owner, member, root);
        var (_, foreign) = await WorkspaceAsync(member);
        var bot = factory.Provider.NewBot(7001);
        using var notOwner = await member.PostAsJsonAsync(root + "/telegram/connect", new { bot.Token });
        Assert.Equal(HttpStatusCode.Forbidden, notOwner.StatusCode);
        Assert.Same(factory.Provider, factory.Services.GetRequiredService<ITelegramProvider>());
        Assert.Equal("pilot.example.test", factory.Services.GetRequiredService<TelegramWebhookAddress>().PublicBaseUrl?.Host);
        Assert.Equal(0, bot.Registrations);
        var existing = factory.Provider.NewBot(7002, "https://other.example.test/hook");
        using var unrelated = await owner.PostAsJsonAsync(root + "/telegram/connect", new { existing.Token });
        await ExpectAsync(unrelated, HttpStatusCode.Conflict, "telegram_webhook_in_use");
        Assert.Equal(0, existing.Registrations);

        var status = await ConnectAsync(owner, root, bot);
        Assert.Equal(bot.Username, status.GetProperty("botUsername").GetString());
        Assert.Equal(new[] { "botUsername", "canRetry", "state", "version" },
            status.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal).ToArray());
        using var inUse = await member.PostAsJsonAsync(foreign + "/telegram/connect", new { bot.Token });
        await ExpectAsync(inUse, HttpStatusCode.Conflict, "telegram_bot_in_use");
        Assert.Equal(1, bot.Registrations);
        var version = status.GetProperty("version").GetInt32();
        using var stale = await DisconnectAsync(owner, root, version - 1);
        await ExpectAsync(stale, HttpStatusCode.Conflict, "stale_version");

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var connected = await db.TelegramConnections.AsNoTracking().SingleAsync(c => c.WorkspaceId == workspace);
        Assert.NotNull(connected.ProtectedToken);
        Assert.NotEqual(bot.Token, connected.ProtectedToken);
        Assert.Equal(32, connected.SecretDigest!.Length);
        bot.CleanupFails = true;
        using var disconnect = await DisconnectAsync(owner, root, version);
        await ExpectAsync(disconnect, HttpStatusCode.ServiceUnavailable, "telegram_cleanup_failed");
        var disconnected = await db.TelegramConnections.AsNoTracking().SingleAsync(c => c.WorkspaceId == workspace);
        Assert.Equal("disconnected", disconnected.State);
        Assert.Null(disconnected.ProtectedToken);
        Assert.Null(disconnected.SecretDigest);
        Assert.Equal(connected.Id, disconnected.Id);
    }

    [Fact]
    public async Task Expired_setup_can_reconnect_without_losing_chat_identity()
    {
        using var owner = await factory.UserAsync();
        var (workspace, root) = await WorkspaceAsync(owner);
        var bot = factory.Provider.NewBot(7003);
        await ConnectAsync(owner, root, bot);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var connection = await db.TelegramConnections.SingleAsync(c => c.WorkspaceId == workspace);
        connection.State = "connecting";
        connection.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();
        var busy = await owner.GetFromJsonAsync<JsonElement>(root + "/telegram");
        Assert.False(busy.GetProperty("canRetry").GetBoolean());
        connection.UpdatedAt = connection.UpdatedAt.AddMinutes(-2);
        await db.SaveChangesAsync();
        var retry = await owner.GetFromJsonAsync<JsonElement>(root + "/telegram");
        Assert.True(retry.GetProperty("canRetry").GetBoolean());
        var reconnected = await ConnectAsync(owner, root, bot);
        Assert.False(reconnected.GetProperty("canRetry").GetBoolean());
        Assert.Equal($"/api/telegram/webhook/{connection.Id}", bot.Ingress);
    }

    [Fact]
    public async Task Verified_webhook_has_a_connection_specific_limit()
    {
        using var owner = await factory.UserAsync();
        using var hook = factory.Browser();
        var (_, root) = await WorkspaceAsync(owner);
        var bot = factory.Provider.NewBot(7004);
        await ConnectAsync(owner, root, bot);
        for (var attempt = 0; attempt < 120; attempt++)
        {
            using var response = await DeliverAsync(hook, bot, Update(1, 1, 7004, text: "/ignored"));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        using var limited = await DeliverAsync(hook, bot, Update(2, 2, 7004));
        await ExpectAsync(limited, HttpStatusCode.TooManyRequests, "telegram_rate_limit");
        Assert.NotNull(limited.Headers.RetryAfter);
    }

    [Fact]
    public async Task Capture_is_verified_ignores_unsupported_updates_and_deduplicates_parallel_and_reconnected_delivery()
    {
        using var owner = await factory.UserAsync();
        using var hook = factory.Browser();
        var (workspace, root) = await WorkspaceAsync(owner);
        var bot = factory.Provider.NewBot(7011);
        var status = await ConnectAsync(owner, root, bot);
        const long externalChat = 982320004201;
        using var wrongSecret = await DeliverAsync(hook, bot, Update(51, 101, externalChat), "invalid");
        Assert.Equal(HttpStatusCode.Forbidden, wrongSecret.StatusCode);
        foreach (var ignored in new[] { Update(1, 1, externalChat, type: "group"), Update(2, 2, externalChat, text: "/start"),
            Update(3, 3, externalChat, text: null), Update(4, 4, externalChat, fromBot: true) })
        {
            using var response = await DeliverAsync(hook, bot, ignored);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.UpdateReceipts.AnyAsync(r => r.WorkspaceId == workspace));
        Assert.False(await db.Contacts.AnyAsync(c => c.WorkspaceId == workspace));
        var results = await Task.WhenAll(DeliverAsync(hook, bot, Update(52, 102, externalChat, text: "Second")),
            DeliverAsync(hook, bot, Update(51, 101, externalChat, text: "First")), DeliverAsync(hook, bot, Update(51, 101, externalChat, text: "First")));
        foreach (var result in results)
        {
            using var response = result;
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        var first = await db.Deals.AsNoTracking().SingleAsync(d => d.WorkspaceId == workspace);
        Assert.Equal("telegram", first.Source);
        Assert.Null(first.AssigneeId);
        var contact = await db.Contacts.AsNoTracking().SingleAsync(c => c.WorkspaceId == workspace);
        Assert.Equal(contact.Id, first.ContactId);
        var path = $"{root}/deals/{first.Id}";
        var thread = await owner.GetFromJsonAsync<JsonElement>(path + "/messages");
        Assert.Equal(new[] { "First", "Second" }, thread.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("text").GetString()));
        var loss = await db.Stages.SingleAsync(s => s.WorkspaceId == workspace && s.Key == "lost");
        using var close = await owner.PatchAsJsonAsync(path + "/stage", new { stageId = loss.Id, first.Version, confirmClose = true });
        Assert.Equal(HttpStatusCode.OK, close.StatusCode);

        using var disconnect = await DisconnectAsync(owner, root, status.GetProperty("version").GetInt32());
        Assert.Equal(HttpStatusCode.NoContent, disconnect.StatusCode);
        var oldSecret = bot.Secret;
        await ConnectAsync(owner, root, bot);
        Assert.NotEqual(oldSecret, bot.Secret);
        using var restarted = factory.WithWebHostBuilder(_ => { });
        using var otherProcess = restarted.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var oldCredentials = await DeliverAsync(otherProcess, bot, Update(53, 103, externalChat), oldSecret);
        Assert.Equal(HttpStatusCode.Forbidden, oldCredentials.StatusCode);
        using var replay = await DeliverAsync(otherProcess, bot, Update(51, 101, externalChat));
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Single(await db.Deals.AsNoTracking().Where(d => d.WorkspaceId == workspace).ToListAsync());
        using var inquiry = await DeliverAsync(otherProcess, bot, Update(53, 103, externalChat));
        Assert.Equal(HttpStatusCode.OK, inquiry.StatusCode);
        var next = await db.Deals.AsNoTracking().SingleAsync(d => d.WorkspaceId == workspace && d.Id != first.Id);
        Assert.Equal(first.ContactId, next.ContactId);
        Assert.Null(next.ClosedAt);
        Assert.Equal(3, await db.UpdateReceipts.CountAsync(r => r.WorkspaceId == workspace));
        Assert.Equal(3, await db.Messages.CountAsync(m => m.WorkspaceId == workspace));
    }

    [Fact]
    public async Task Reply_proof_requires_same_actor_and_text_and_reserves_one_call_before_dispatch()
    {
        using var owner = await factory.UserAsync();
        using var member = await factory.UserAsync();
        var (workspace, root) = await WorkspaceAsync(owner);
        await JoinAsync(owner, member, root);
        var (_, otherRoot) = await WorkspaceAsync(member);
        var bot = factory.Provider.NewBot(7021);
        const long chatId = 982320004202;
        var deal = await CaptureDealAsync(root, workspace, owner, bot, chatId);
        var path = $"{root}/deals/{deal}/replies";
        var preview = await PreviewAsync(member, path, "  Tomorrow?  ");
        var proof = preview.GetProperty("proof").GetString();
        Assert.Equal("Synthetic Visitor", preview.GetProperty("recipient").GetString());
        Assert.Equal(bot.Username, preview.GetProperty("botUsername").GetString());
        Assert.False(preview.TryGetProperty("chatId", out _));
        Assert.Empty(bot.Calls);
        using var edited = await member.PostAsJsonAsync(path, new { text = "Today?", proof, requestId = Guid.NewGuid() });
        await ExpectAsync(edited, HttpStatusCode.Conflict, "invalid_preview");
        using var otherActor = await owner.PostAsJsonAsync(path, new { text = "  Tomorrow?  ", proof, requestId = Guid.NewGuid() });
        await ExpectAsync(otherActor, HttpStatusCode.Conflict, "invalid_preview");
        using var foreign = await member.PostAsJsonAsync($"{otherRoot}/deals/{deal}/replies/preview", new { text = "Example" });
        await ExpectAsync(foreign, HttpStatusCode.NotFound, "deal_not_found");
        Assert.Empty(bot.Calls);

        var began = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource<TelegramSendResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        bot.OnSend = ct => { began.TrySetResult(); return finish.Task.WaitAsync(ct); };
        var requestId = Guid.NewGuid();
        const string text = "  Tomorrow?  ";
        var confirm = member.PostAsJsonAsync(path, new { text, proof, requestId });
        await began.Task.WaitAsync(TimeSpan.FromSeconds(10));
        using var duplicate = await member.PostAsJsonAsync(path, new { text, proof, requestId });
        Assert.Equal(HttpStatusCode.Accepted, duplicate.StatusCode);
        Assert.Equal("pending", (await ReadAsync(duplicate)).GetProperty("state").GetString());
        using var reused = await member.PostAsJsonAsync(path, new { text, proof, requestId = Guid.NewGuid() });
        await ExpectAsync(reused, HttpStatusCode.Conflict, "preview_used");

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var aged = DateTimeOffset.UtcNow.AddSeconds(-61);
        await db.Messages.Where(m => m.WorkspaceId == workspace && m.RequestId == requestId)
            .ExecuteUpdateAsync(m => m.SetProperty(x => x.CreatedAt, aged));
        var abandoned = await member.GetFromJsonAsync<JsonElement>(path + $"/{requestId}");
        Assert.Equal("unknown", abandoned.GetProperty("state").GetString());
        using var ack = await owner.PostAsJsonAsync(path + $"/{requestId}/acknowledge", new { understood = true });
        Assert.Equal(HttpStatusCode.OK, ack.StatusCode);
        var acknowledgedAt = (await ReadAsync(ack)).GetProperty("acknowledgedAt").GetDateTimeOffset();

        finish.SetResult(new(TelegramDelivery.Accepted, 504));
        using var sent = await confirm;
        Assert.Equal(HttpStatusCode.Created, sent.StatusCode);
        var saved = await ReadAsync(sent);
        Assert.Equal("accepted", saved.GetProperty("state").GetString());
        Assert.Equal(acknowledgedAt, saved.GetProperty("acknowledgedAt").GetDateTimeOffset());
        Assert.Equal((chatId, text), Assert.Single(bot.Calls));
        using var replay = await member.PostAsJsonAsync(path, new { text, proof, requestId });
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        var lookup = await member.GetFromJsonAsync<JsonElement>(path + $"/{requestId}");
        Assert.Equal(saved.GetProperty("messageId").GetGuid(), lookup.GetProperty("messageId").GetGuid());
        using var changed = await member.PostAsJsonAsync(path, new { text = "Different", proof, requestId });
        await ExpectAsync(changed, HttpStatusCode.Conflict, "request_conflict");
        Assert.Single(bot.Calls);
    }

    [Fact]
    public async Task Timeout_stays_unknown_until_acknowledged_and_removed_member_cannot_send()
    {
        using var owner = await factory.UserAsync();
        using var member = await factory.UserAsync();
        var (workspace, root) = await WorkspaceAsync(owner);
        await JoinAsync(owner, member, root);
        var bot = factory.Provider.NewBot(7031);
        const long chatId = 982320004203;
        var deal = await CaptureDealAsync(root, workspace, owner, bot, chatId);
        var path = $"{root}/deals/{deal}/replies";
        bot.OnSend = _ => throw new TaskCanceledException();
        const string text = "Reply example";
        var preview = await PreviewAsync(member, path, text);
        var proof = preview.GetProperty("proof").GetString();
        var requestId = Guid.NewGuid();
        using var timedOut = await member.PostAsJsonAsync(path, new { text, proof, requestId });
        Assert.Equal(HttpStatusCode.Created, timedOut.StatusCode);
        Assert.Equal("unknown", (await ReadAsync(timedOut)).GetProperty("state").GetString());
        using var blocked = await owner.PostAsJsonAsync(path + "/preview", new { text });
        await ExpectAsync(blocked, HttpStatusCode.Conflict, "reply_unknown");
        using var refusedAck = await owner.PostAsJsonAsync(path + $"/{requestId}/acknowledge", new { understood = false });
        await ExpectAsync(refusedAck, HttpStatusCode.BadRequest, "acknowledgment_required");
        using var ack = await owner.PostAsJsonAsync(path + $"/{requestId}/acknowledge", new { understood = true });
        Assert.Equal(HttpStatusCode.OK, ack.StatusCode);
        var acknowledged = await ReadAsync(ack);
        Assert.Equal("unknown", acknowledged.GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.String, acknowledged.GetProperty("acknowledgedAt").ValueKind);
        Assert.Single(bot.Calls);

        var fresh = await PreviewAsync(member, path, text);
        var memberId = (await member.GetFromJsonAsync<JsonElement>("/api/auth/me")).GetProperty("userId").GetString();
        using var remove = await owner.DeleteAsync(root + "/members/" + memberId);
        Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);
        using var removedSend = await member.PostAsJsonAsync(path, new { text, proof = fresh.GetProperty("proof").GetString(), requestId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.Forbidden, removedSend.StatusCode);
        Assert.Single(bot.Calls);

        bot.OnSend = _ => Task.FromResult(new TelegramSendResult(TelegramDelivery.Failed));
        var ownerPreview = await PreviewAsync(owner, path, text);
        using var rejected = await owner.PostAsJsonAsync(path, new { text, proof = ownerPreview.GetProperty("proof").GetString(), requestId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.Created, rejected.StatusCode);
        Assert.Equal("failed", (await ReadAsync(rejected)).GetProperty("state").GetString());
        Assert.Equal(2, bot.Calls.Count);
    }

    private async Task<(Guid Workspace, string Root)> WorkspaceAsync(HttpClient owner)
    {
        var workspace = await factory.WorkspaceAsync(owner);
        return (workspace, $"/api/workspaces/{workspace}");
    }

    private async Task<Guid> CaptureDealAsync(string root, Guid workspace, HttpClient owner, FakeBot bot, long chatId)
    {
        await ConnectAsync(owner, root, bot);
        using var browser = factory.Browser();
        using var captured = await DeliverAsync(browser, bot, Update(1, 101, chatId));
        Assert.Equal(HttpStatusCode.OK, captured.StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await db.Deals.SingleAsync(d => d.WorkspaceId == workspace)).Id;
    }

    private static async Task JoinAsync(HttpClient owner, HttpClient member, string root)
    {
        using var invite = await owner.PostAsync(root + "/invites", null);
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        var code = (await ReadAsync(invite)).GetProperty("code").GetString();
        using var joined = await member.PostAsJsonAsync("/api/invites/accept", new { code });
        Assert.Equal(HttpStatusCode.OK, joined.StatusCode);
    }

    private static async Task<JsonElement> ConnectAsync(HttpClient owner, string root, FakeBot bot)
    {
        using var connect = await owner.PostAsJsonAsync(root + "/telegram/connect", new { bot.Token });
        var status = await ReadAsync(connect);
        var problem = status.TryGetProperty("code", out var code) ? code.GetString() : null;
        Assert.True(connect.StatusCode == HttpStatusCode.OK, $"Telegram setup returned {connect.StatusCode} ({problem}).");
        Assert.Equal("active", status.GetProperty("state").GetString());
        return status;
    }

    private static async Task<HttpResponseMessage> DisconnectAsync(HttpClient owner, string root, int version)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, root + "/telegram");
        request.Headers.IfMatch.ParseAdd($"\"{version}\"");
        return await owner.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> DeliverAsync(HttpClient browser, FakeBot bot, object body, string? secret = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, bot.Ingress) { Content = JsonContent.Create(body) };
        request.Headers.Add("X-Telegram-Bot-Api-Secret-Token", secret ?? bot.Secret);
        return await browser.SendAsync(request);
    }

    private static object Update(long updateId, long messageId, long chatId, string? text = "Example inquiry", string type = "private", bool fromBot = false) =>
        new { update_id = updateId, message = new { message_id = messageId, date = 1797508800L,
            from = new { is_bot = fromBot, first_name = "Synthetic", last_name = "Visitor" }, chat = new { id = chatId, type }, text } };

    private static async Task<JsonElement> PreviewAsync(HttpClient member, string path, string text)
    {
        using var response = await member.PostAsJsonAsync(path + "/preview", new { text });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    private static async Task ExpectAsync(HttpResponseMessage response, HttpStatusCode status, string problem)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(problem, (await ReadAsync(response)).GetProperty("code").GetString());
    }

    private static Task<JsonElement> ReadAsync(HttpResponseMessage response) => response.Content.ReadFromJsonAsync<JsonElement>();
}
