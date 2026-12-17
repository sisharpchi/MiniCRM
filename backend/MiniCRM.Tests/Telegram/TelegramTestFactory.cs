using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MiniCRM.Application.Features.Telegram;

namespace MiniCRM.Tests.Telegram;

public sealed class TelegramTestFactory : PilotFactory
{
    public TelegramTestFactory()
    {
        ConfigurationForTest = new Dictionary<string, string?> { ["Telegram:PublicBaseUrl"] = "https://pilot.example.test" };
        ConfigureServicesForTest = services =>
        {
            services.RemoveAll<ITelegramProvider>();
            services.AddSingleton<ITelegramProvider>(Provider);
        };
    }

    internal FakeTelegram Provider { get; } = new();
}

internal sealed class FakeTelegram : ITelegramProvider
{
    internal ConcurrentDictionary<long, FakeBot> Bots { get; } = new();

    internal FakeBot NewBot(long id, string? existingWebhook = null)
    {
        var bot = new FakeBot(id, existingWebhook);
        Assert.True(Bots.TryAdd(id, bot));
        return bot;
    }

    public Task<TelegramBot?> GetBotAsync(string token, CancellationToken ct) =>
        Task.FromResult<TelegramBot?>(Bot(token) is { } bot ? new(bot.Id, bot.Username) : null);

    public Task<string?> GetWebhookAsync(string token, CancellationToken ct) => Task.FromResult(Bot(token)?.Webhook);

    public Task<bool> RegisterWebhookAsync(string token, Uri url, string secret, CancellationToken ct)
    {
        var bot = Bot(token)!;
        bot.Webhook = url.AbsoluteUri;
        bot.Secret = secret;
        Interlocked.Increment(ref bot.Registrations);
        return Task.FromResult(true);
    }

    public Task<bool> DeleteWebhookAsync(string token, CancellationToken ct)
    {
        var bot = Bot(token)!;
        if (bot.CleanupFails) return Task.FromResult(false);
        bot.Webhook = "";
        Interlocked.Increment(ref bot.Deletions);
        return Task.FromResult(true);
    }

    public Task<TelegramSendResult> SendAsync(string token, long chatId, string text, CancellationToken ct)
    {
        var bot = Bot(token)!;
        bot.Calls.Enqueue((chatId, text));
        return bot.OnSend(ct);
    }

    private FakeBot? Bot(string token) => long.TryParse(token.AsSpan(0, token.IndexOf(':')), out var id) && Bots.TryGetValue(id, out var bot)
        ? bot : null;
}

internal sealed class FakeBot(long id, string? existingWebhook)
{
    internal long Id { get; } = id;
    internal string Username => $"synthetic_{Id}_bot";
    internal string Token => $"{Id}:synthetic-test-only";
    internal string Webhook { get; set; } = existingWebhook ?? "";
    internal string Secret { get; set; } = "";
    internal string Ingress => new Uri(Webhook).PathAndQuery;
    internal int Registrations;
    internal int Deletions;
    internal bool CleanupFails { get; set; }
    internal ConcurrentQueue<(long ChatId, string Text)> Calls { get; } = new();
    internal Func<CancellationToken, Task<TelegramSendResult>> OnSend { get; set; } =
        _ => Task.FromResult(new TelegramSendResult(TelegramDelivery.Accepted, 500));
}
