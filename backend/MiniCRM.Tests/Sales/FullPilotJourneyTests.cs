using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MiniCRM.Application.Features.Assistance;
using MiniCRM.Application.Features.Telegram;
using MiniCRM.Tests.Assistance;
using MiniCRM.Tests.Telegram;

namespace MiniCRM.Tests.Sales;

public sealed class FullPilotFactory : PilotFactory
{
    internal FakeTelegram Telegram { get; } = new();
    internal AssistanceFactory.FakeProvider AI { get; } = new();

    public FullPilotFactory()
    {
        ConfigurationForTest = new Dictionary<string, string?> { ["Telegram:PublicBaseUrl"] = "https://pilot.example.test" };
        ConfigureServicesForTest = services =>
        {
            services.RemoveAll<ITelegramProvider>();
            services.AddSingleton<ITelegramProvider>(Telegram);
            services.RemoveAll<IAssistanceProvider>();
            services.AddSingleton<IAssistanceProvider>(AI);
        };
    }
}

public sealed class FullPilotJourneyTests(FullPilotFactory factory) : IClassFixture<FullPilotFactory>
{
    [Fact]
    public async Task Inquiry_to_reviewed_reply_and_follow_up_to_won_preserves_tenant_boundaries()
    {
        using var owner = await factory.UserAsync();
        using var operatorClient = await factory.UserAsync();
        using var outsider = await factory.UserAsync();
        using var webhook = factory.Browser();
        var workspace = await factory.WorkspaceAsync(owner, "Synthetic sales desk");
        var other = await factory.WorkspaceAsync(outsider, "Other synthetic business");
        var root = $"/api/workspaces/{workspace}";
        var invitation = await Json(await owner.PostAsync(root + "/invites", null), HttpStatusCode.Created);
        await Json(await operatorClient.PostAsJsonAsync("/api/invites/accept", new { code = invitation.GetProperty("code").GetString() }),
            HttpStatusCode.OK);

        var bot = factory.Telegram.NewBot(7201);
        await Json(await owner.PostAsJsonAsync(root + "/telegram/connect", new { bot.Token }), HttpStatusCode.OK);
        await Json(await owner.PatchAsJsonAsync(root + "/settings", new { aiEnabled = true, version = 1 }), HttpStatusCode.OK);
        const long chatId = 71982;
        using var delivery = new HttpRequestMessage(HttpMethod.Post, bot.Ingress)
        {
            Content = JsonContent.Create(new
            {
                update_id = 1,
                message = new
                {
                    message_id = 1, date = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), text = "I need an estimate.",
                    chat = new { id = chatId, type = "private" },
                    from = new { is_bot = false, first_name = "Synthetic buyer" }
                }
            })
        };
        delivery.Headers.Add("X-Telegram-Bot-Api-Secret-Token", bot.Secret);
        using var captured = await webhook.SendAsync(delivery);
        Assert.Equal(HttpStatusCode.OK, captured.StatusCode);
        var board = await operatorClient.GetFromJsonAsync<JsonElement>(root + "/deals");
        var deal = Assert.Single(board.GetProperty("items").EnumerateArray());
        var dealId = deal.GetProperty("id").GetGuid();
        var contactId = deal.GetProperty("contact").GetProperty("id").GetGuid();
        var path = root + $"/deals/{dealId}";
        using var inaccessible = await outsider.GetAsync(path + "/messages");
        Assert.Equal(HttpStatusCode.Forbidden, inaccessible.StatusCode);
        using var foreign = await outsider.PostAsJsonAsync($"/api/workspaces/{other}/ai/summary", new
        {
            contactId, language = "uz"
        });
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
        Assert.Empty(factory.AI.Prompts);

        var suggested = await Json(await operatorClient.PostAsJsonAsync(root + "/ai/draft", new { dealId, language = "uz" }),
            HttpStatusCode.OK);
        Assert.Single(suggested.GetProperty("sourceIds").EnumerateArray());
        Assert.Empty(bot.Calls);
        var afterDraft = await operatorClient.GetFromJsonAsync<JsonElement>(path);
        Assert.Equal(deal.GetProperty("version").GetInt32(), afterDraft.GetProperty("version").GetInt32());
        var text = suggested.GetProperty("text").GetString() + " on Tuesday.";
        var preview = await Json(await operatorClient.PostAsJsonAsync(path + "/replies/preview", new { text }), HttpStatusCode.OK);
        Assert.Equal("Synthetic buyer", preview.GetProperty("recipient").GetString());
        Assert.Empty(bot.Calls);
        var attempt = new { text, proof = preview.GetProperty("proof").GetString(), requestId = Guid.NewGuid() };
        var accepted = await Json(await operatorClient.PostAsJsonAsync(path + "/replies", attempt), HttpStatusCode.Created);
        var repeated = await Json(await operatorClient.PostAsJsonAsync(path + "/replies", attempt), HttpStatusCode.OK);
        Assert.Equal("accepted", accepted.GetProperty("state").GetString());
        Assert.Equal(accepted.GetProperty("messageId").GetGuid(), repeated.GetProperty("messageId").GetGuid());
        Assert.Equal((chatId, text), Assert.Single(bot.Calls));

        var followUp = await Json(await operatorClient.PostAsJsonAsync(root + "/tasks", new
        {
            title = "Discuss the quote", dealId, dueAt = DateTimeOffset.UtcNow.AddHours(1)
        }), HttpStatusCode.Created);
        var followUpId = followUp.GetProperty("id").GetGuid();
        var completed = await Json(await operatorClient.PatchAsJsonAsync(root + $"/tasks/{followUpId}",
            new { state = "completed", version = 1 }), HttpStatusCode.OK);
        Assert.Equal("completed", completed.GetProperty("state").GetString());
        var quoted = await Json(await operatorClient.PutAsJsonAsync(path, new
        {
            title = "Synthetic quote", value = "1200000.05", version = deal.GetProperty("version").GetInt32()
        }), HttpStatusCode.OK);
        var stages = await operatorClient.GetFromJsonAsync<JsonElement>(root + "/stages");
        var won = Assert.Single(stages.EnumerateArray(), stage => stage.GetProperty("key").GetString() == "won");
        var closed = await Json(await operatorClient.PatchAsJsonAsync(path + "/stage", new
        {
            stageId = won.GetProperty("id").GetGuid(), version = quoted.GetProperty("version").GetInt32(), confirmClose = true
        }), HttpStatusCode.OK);
        Assert.Equal(0, closed.GetProperty("cancelledTaskCount").GetInt32());
        var dashboard = await operatorClient.GetFromJsonAsync<JsonElement>(root + "/dashboard");
        Assert.Equal(0, dashboard.GetProperty("openCount").GetInt32());
        Assert.Equal(1, dashboard.GetProperty("wonCount").GetInt32());
        Assert.Equal("1200000.05", dashboard.GetProperty("wonValue").GetString());
        Assert.Single(bot.Calls);
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response, HttpStatusCode expected)
    {
        using (response)
        {
            Assert.Equal(expected, response.StatusCode);
            return await response.Content.ReadFromJsonAsync<JsonElement>();
        }
    }
}
