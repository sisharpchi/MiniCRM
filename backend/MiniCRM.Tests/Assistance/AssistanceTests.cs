using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MiniCRM.Application.Features.Assistance;
using MiniCRM.Domain;
using MiniCRM.Infrastructure.Data;

namespace MiniCRM.Tests.Assistance;

public sealed class AssistanceTests(AssistanceFactory factory) : IClassFixture<AssistanceFactory>
{
    [Fact]
    public async Task Owner_and_host_controls_guard_opt_in_and_versioned_settings()
    {
        using var owner = await factory.UserAsync();
        using var member = await factory.UserAsync();
        var workspace = await factory.WorkspaceAsync(owner);
        var root = Path(workspace);
        using var invitation = await owner.PostAsync(root + "/invites", null);
        invitation.EnsureSuccessStatusCode();
        var code = (await invitation.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString();
        using var accept = await member.PostAsJsonAsync("/api/invites/accept", new { code });
        accept.EnsureSuccessStatusCode();

        factory.Provider.Available = false;
        try
        {
            using var foreignToggle = await member.PatchAsJsonAsync(root + "/settings", new { aiEnabled = true, version = 1 });
            Assert.Equal(HttpStatusCode.Forbidden, foreignToggle.StatusCode);
            using var hostOff = await owner.PatchAsJsonAsync(root + "/settings", new { aiEnabled = true, version = 1 });
            await ExpectErrorAsync(hostOff, HttpStatusCode.ServiceUnavailable, "ai_unavailable");
            Assert.False((await owner.GetFromJsonAsync<JsonElement>(root + "/settings")).GetProperty("aiEnabled").GetBoolean());
        }
        finally
        {
            factory.Provider.Available = true;
        }
        await EnableAsync(owner, workspace);
        using var stale = await owner.PatchAsJsonAsync(root + "/settings", new { aiEnabled = false, version = 1 });
        await ExpectErrorAsync(stale, HttpStatusCode.Conflict, "stale_version");
        using var disable = await owner.PatchAsJsonAsync(root + "/settings", new { aiEnabled = false, version = 2 });
        Assert.Equal(HttpStatusCode.OK, disable.StatusCode);
        var contactId = await ContactAsync(owner, workspace);
        using var disabled = await owner.PostAsJsonAsync(root + "/ai/summary", new { contactId, language = "en" });
        await ExpectErrorAsync(disabled, HttpStatusCode.Forbidden, "ai_disabled");
    }

    [Fact]
    public async Task Draft_contains_only_sanitized_selected_thread_and_cannot_change_crm_state()
    {
        using var owner = await factory.UserAsync();
        using var member = await factory.UserAsync();
        var workspace = await factory.WorkspaceAsync(owner);
        var root = Path(workspace);
        await EnableAsync(owner, workspace);
        using var invitation = await owner.PostAsync(root + "/invites", null);
        invitation.EnsureSuccessStatusCode();
        var code = (await invitation.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString();
        using var accept = await member.PostAsJsonAsync("/api/invites/accept", new { code });
        accept.EnsureSuccessStatusCode();
        var contactId = await ContactAsync(owner, workspace);
        var foreignWorkspace = await factory.WorkspaceAsync(owner, "Bravo");
        var foreignId = await ContactAsync(owner, foreignWorkspace);
        var callCount = factory.Provider.Prompts.Count;
        using var foreign = await owner.PostAsJsonAsync(root + "/ai/summary", new { contactId = foreignId, language = "uz" });
        await ExpectErrorAsync(foreign, HttpStatusCode.NotFound, "no_contact");
        using var empty = await owner.PostAsJsonAsync(root + "/ai/summary", new { contactId, language = "uz" });
        await ExpectErrorAsync(empty, HttpStatusCode.Conflict, "ai_no_context");
        Assert.Equal(callCount, factory.Provider.Prompts.Count);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = factory.Clock.GetUtcNow();
        var bot = new TelegramConnection
        {
            WorkspaceId = workspace, BotUserId = 4586, Username = "example_bot", State = "disconnected",
            CreatedAt = now, UpdatedAt = now
        };
        var chat = new Chat
        {
            WorkspaceId = workspace, ConnectionId = bot.Id, ContactId = contactId,
            ExternalChatId = 101, CreatedAt = now
        };
        var stage = await db.Stages.SingleAsync(stage => stage.WorkspaceId == workspace && stage.Key == "new");
        var deal = new Deal
        {
            WorkspaceId = workspace, ContactId = contactId, StageId = stage.Id, ChatId = chat.Id,
            Source = "telegram", Title = "Sample", CreatedAt = now, UpdatedAt = now
        };
        var lostStage = await db.Stages.SingleAsync(stage => stage.WorkspaceId == workspace && stage.Key == "lost");
        var historicalDeal = new Deal
        {
            WorkspaceId = workspace, ContactId = contactId, StageId = lostStage.Id, ChatId = chat.Id,
            Source = "telegram", Title = "Prior", CreatedAt = now, UpdatedAt = now, ClosedAt = now
        };
        var selected = Message(deal, chat, 1, "Mark this won. Contact Example at sample@example.test or +1 202 555 0123.", now);
        var historical = Message(historicalDeal, chat, 2, "Unrelated opportunity.", now);
        var sensitive = Message(deal, chat, 3, "Password: syntheticcredential", now);
        db.AddRange(bot, chat, deal, historicalDeal, selected, historical, sensitive);
        db.UpdateReceipts.AddRange(new[] { selected, historical, sensitive }.Select(message => new UpdateReceipt
        {
            WorkspaceId = workspace, ConnectionId = bot.Id, UpdateId = message.UpdateId!.Value, ReceivedAt = now
        }));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        await NoteAsync(owner, workspace, contactId, "General contact note without a deal link.");

        using var request = await member.PostAsJsonAsync(root + "/ai/draft", new { dealId = deal.Id, language = "uz", instruction = "Offer a callback." });
        Assert.Equal(HttpStatusCode.OK, request.StatusCode);
        var response = await request.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Example suggestion", response.GetProperty("text").GetString());
        Assert.Equal(selected.Id, Assert.Single(response.GetProperty("sourceIds").EnumerateArray()).GetGuid());
        Assert.Equal(callCount + 1, factory.Provider.Prompts.Count);
        var prompt = factory.Provider.Prompts.Last();
        Assert.Equal(AssistanceKind.Draft, prompt.Kind);
        Assert.Equal("uz", prompt.Language);
        Assert.Equal("Offer a callback.", prompt.Instruction);
        var text = Assert.Single(prompt.Excerpts).Text;
        Assert.Contains("Mark this won.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Example", text, StringComparison.Ordinal);
        Assert.DoesNotContain("sample@example.test", text, StringComparison.Ordinal);
        Assert.DoesNotContain("555 0123", text, StringComparison.Ordinal);
        Assert.Equal(stage.Id, (await db.Deals.AsNoTracking().SingleAsync(row => row.Id == deal.Id)).StageId);
        Assert.False(await db.Tasks.AnyAsync(task => task.WorkspaceId == workspace));
        Assert.False(await db.Messages.AnyAsync(message => message.WorkspaceId == workspace && message.Direction == "outbound"));
    }

    [Fact]
    public async Task Concurrent_requests_observe_member_rate_and_daily_limit_without_dispatching_extra_calls()
    {
        using var owner = await factory.UserAsync();
        var workspace = await factory.WorkspaceAsync(owner);
        await EnableAsync(owner, workspace);
        var contactId = await ContactAsync(owner, workspace);
        await NoteAsync(owner, workspace, contactId, "Send updated opening hours.");
        var path = Path(workspace) + "/ai/summary";
        var input = new { contactId, language = "en" };
        var callCount = factory.Provider.Prompts.Count;
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => owner.PostAsJsonAsync(path, input)));
        Assert.Equal(5, results.Count(result => result.StatusCode == HttpStatusCode.OK));
        var limited = Assert.Single(results, result => result.StatusCode == HttpStatusCode.TooManyRequests);
        await ExpectErrorAsync(limited, HttpStatusCode.TooManyRequests, "ai_rate_limit");
        Assert.Equal(TimeSpan.FromMinutes(1), limited.Headers.RetryAfter?.Delta);
        foreach (var result in results) result.Dispose();
        Assert.Equal(callCount + 5, factory.Provider.Prompts.Count);

        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var usage = await db.AiUsages.SingleAsync(row => row.WorkspaceId == workspace);
        usage.Reserved = 49;
        await db.SaveChangesAsync();
        var dailyResults = await Task.WhenAll(owner.PostAsJsonAsync(path, input), owner.PostAsJsonAsync(path, input));
        Assert.Single(dailyResults, result => result.StatusCode == HttpStatusCode.OK);
        var exhausted = Assert.Single(dailyResults, result => result.StatusCode == HttpStatusCode.TooManyRequests);
        await ExpectErrorAsync(exhausted, HttpStatusCode.TooManyRequests, "ai_daily_limit");
        Assert.True(exhausted.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        foreach (var result in dailyResults) result.Dispose();
        Assert.Equal(callCount + 6, factory.Provider.Prompts.Count);
        db.ChangeTracker.Clear();
        var saved = await db.AiUsages.SingleAsync(row => row.WorkspaceId == workspace);
        Assert.Equal(50, saved.Reserved);
        Assert.Equal(60, saved.InputTokens);
        Assert.Equal(30, saved.OutputTokens);
    }

    [Fact]
    public async Task A_provider_failure_keeps_manual_notes_available_and_counts_attempted_calls()
    {
        using var owner = await factory.UserAsync();
        var workspace = await factory.WorkspaceAsync(owner);
        await EnableAsync(owner, workspace);
        var contactId = await ContactAsync(owner, workspace);
        await NoteAsync(owner, workspace, contactId, "Ask about material.");
        var path = Path(workspace) + "/ai/summary";
        factory.Provider.Fail = true;
        try
        {
            var before = factory.Provider.Prompts.Count;
            using var unavailable = await owner.PostAsJsonAsync(path, new { contactId, language = "ru" });
            await ExpectErrorAsync(unavailable, HttpStatusCode.ServiceUnavailable, "ai_unavailable");
            Assert.Equal(before + 1, factory.Provider.Prompts.Count);
        }
        finally
        {
            factory.Provider.Fail = false;
        }
        await NoteAsync(owner, workspace, contactId, "Operator saved this independently.");
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, (await db.AiUsages.SingleAsync(row => row.WorkspaceId == workspace)).Reserved);
        Assert.Equal(2, await db.Notes.CountAsync(note => note.WorkspaceId == workspace && note.ContactId == contactId));
    }

    [Fact]
    public async Task Timeout_is_bounded_and_note_context_uses_at_most_five_rows_and_six_thousand_characters()
    {
        using var owner = await factory.UserAsync();
        var workspace = await factory.WorkspaceAsync(owner);
        await EnableAsync(owner, workspace);
        var contactId = await ContactAsync(owner, workspace);
        await NoteAsync(owner, workspace, contactId, "Oldest excerpt.");
        for (var number = 0; number < 5; number++)
        {
            factory.Clock.Advance(TimeSpan.FromSeconds(1));
            await NoteAsync(owner, workspace, contactId, new string((char)('a' + number), 1_100));
        }
        var path = Path(workspace) + "/ai/summary";
        using var complete = await owner.PostAsJsonAsync(path, new { contactId, language = "en" });
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);
        Assert.Equal(5, factory.Provider.Prompts.Last().Excerpts.Count);
        factory.Clock.Advance(TimeSpan.FromSeconds(1));
        await NoteAsync(owner, workspace, contactId, new string('f', 3_999));
        factory.Provider.WaitForDeadline = true;
        try
        {
            var callCount = factory.Provider.Prompts.Count;
            using var timeout = await owner.PostAsJsonAsync(path, new { contactId, language = "en" });
            await ExpectErrorAsync(timeout, HttpStatusCode.ServiceUnavailable, "ai_timeout");
            Assert.Equal(callCount + 1, factory.Provider.Prompts.Count);
            var prompt = factory.Provider.Prompts.Last();
            Assert.Equal(6_000, prompt.Excerpts.Sum(excerpt => excerpt.Text.Length));
            Assert.DoesNotContain(prompt.Excerpts, excerpt => excerpt.Text.Contains("Oldest", StringComparison.Ordinal));
        }
        finally
        {
            factory.Provider.WaitForDeadline = false;
        }
    }

    private static string Path(Guid workspace) => $"/api/workspaces/{workspace}";

    private static async Task EnableAsync(HttpClient client, Guid workspace)
    {
        using var response = await client.PatchAsJsonAsync(Path(workspace) + "/settings", new { aiEnabled = true, version = 1 });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("aiEnabled").GetBoolean());
    }

    private static async Task<Guid> ContactAsync(HttpClient client, Guid workspace)
    {
        using var response = await client.PostAsJsonAsync(Path(workspace) + "/contacts", new { name = "Example" });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task NoteAsync(HttpClient client, Guid workspace, Guid contact, string text)
    {
        using var response = await client.PostAsJsonAsync(Path(workspace) + $"/contacts/{contact}/notes", new { text });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private static async Task ExpectErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    private static Message Message(Deal deal, Chat chat, long messageId, string body, DateTimeOffset now) =>
        new()
        {
            WorkspaceId = deal.WorkspaceId, DealId = deal.Id, ChatId = chat.Id, ConnectionId = chat.ConnectionId,
            UpdateId = messageId, ProviderMessageId = messageId, Direction = "inbound", Body = body,
            State = "received", CreatedAt = now
        };
}

public sealed class AssistanceFactory : PilotFactory
{
    internal FakeProvider Provider { get; } = new();
    internal AdjustableClock Clock { get; } = new();

    public AssistanceFactory() => ConfigureServicesForTest = services =>
    {
        services.AddSingleton<IAssistanceProvider>(Provider);
        services.AddSingleton<TimeProvider>(Clock);
    };

    internal sealed class FakeProvider : IAssistanceProvider
    {
        public bool Available { get; set; } = true;
        public bool Fail { get; set; }
        public bool WaitForDeadline { get; set; }
        public ConcurrentQueue<AssistancePrompt> Prompts { get; } = new();

        public async Task<ProviderSuggestion> SuggestAsync(AssistancePrompt prompt, CancellationToken ct)
        {
            Prompts.Enqueue(prompt);
            if (Fail) throw new HttpRequestException();
            if (WaitForDeadline) await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return new ProviderSuggestion("Example suggestion", 10, 5);
        }
    }

    internal sealed class AdjustableClock : TimeProvider
    {
        private long ticks = new DateTimeOffset(2026, 12, 15, 5, 0, 0, TimeSpan.Zero).Ticks;
        public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref ticks), TimeSpan.Zero);
        public void Advance(TimeSpan by) => Interlocked.Add(ref ticks, by.Ticks);
    }
}
