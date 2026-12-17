using System.Net;
using System.Text.Json;
using MiniCRM.Application.Features.Telegram;
using MiniCRM.Infrastructure.Telegram;

namespace MiniCRM.Tests.Telegram;

public sealed class TelegramHttpProviderTests
{
    [Fact]
    public async Task Bot_API_requests_preserve_the_queue_and_send_plain_text_to_the_bound_chat()
    {
        const string token = "123:synthetic-test-only";
        const long chatId = 982320004204;
        const string destination = "https://pilot.example.test/api/telegram/webhook/123";
        using var handler = new TestHandler(
            (HttpStatusCode.OK, """{"ok":true,"result":{"id":123,"is_bot":true,"username":"synthetic_bot"}}"""),
            (HttpStatusCode.OK, """{"ok":true,"result":{"url":""}}"""),
            (HttpStatusCode.OK, """{"ok":true,"result":true}"""),
            (HttpStatusCode.OK, """{"ok":true,"result":{"message_id":17}}"""),
            (HttpStatusCode.BadRequest, """{"ok":false,"description":"synthetic refusal"}"""),
            (HttpStatusCode.BadGateway, """{"ok":false}"""),
            (HttpStatusCode.OK, """{"ok":true,"result":true}"""));
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://api.telegram.org/") };
        var provider = new TelegramHttpProvider(http);

        Assert.Equal(new TelegramBot(123, "synthetic_bot"), await provider.GetBotAsync(token, default));
        Assert.Equal("", await provider.GetWebhookAsync(token, default));
        Assert.True(await provider.RegisterWebhookAsync(token, new Uri(destination), "synthetic-webhook-secret", default));
        Assert.Equal(new(TelegramDelivery.Accepted, 17), await provider.SendAsync(token, chatId, " <hi> ", default));
        Assert.Equal(TelegramDelivery.Failed, (await provider.SendAsync(token, chatId, "Example", default)).State);
        Assert.Equal(TelegramDelivery.Unknown, (await provider.SendAsync(token, chatId, "Example", default)).State);
        Assert.True(await provider.DeleteWebhookAsync(token, default));
        Assert.Equal(new[] { "getMe", "getWebhookInfo", "setWebhook", "sendMessage", "sendMessage", "sendMessage", "deleteWebhook" },
            handler.Requests.Select(r => r.Path));
        var register = handler.Requests[2].Body;
        Assert.Equal(destination, register.GetProperty("url").GetString());
        Assert.Equal("synthetic-webhook-secret", register.GetProperty("secret_token").GetString());
        Assert.Equal("message", Assert.Single(register.GetProperty("allowed_updates").EnumerateArray()).GetString());
        Assert.False(register.GetProperty("drop_pending_updates").GetBoolean());
        var send = handler.Requests[3].Body;
        Assert.Equal(chatId, send.GetProperty("chat_id").GetInt64());
        Assert.Equal(" <hi> ", send.GetProperty("text").GetString());
        Assert.Equal(2, send.EnumerateObject().Count());
        Assert.False(handler.Requests[6].Body.GetProperty("drop_pending_updates").GetBoolean());
    }

    private sealed class TestHandler(params (HttpStatusCode Status, string Content)[] replies) : HttpMessageHandler
    {
        internal List<(string Path, JsonElement Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var reply = replies[Requests.Count];
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            Requests.Add((request.RequestUri!.Segments[^1], body.RootElement.Clone()));
            return new(reply.Status) { Content = new StringContent(reply.Content) };
        }
    }
}
