using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MiniCRM.Infrastructure.Data;

namespace MiniCRM.Tests;

public class AccessTests(PilotFactory factory) : IClassFixture<PilotFactory>
{
    [Fact]
    public async Task Registration_login_and_workspace_writes_require_current_csrf()
    {
        using var browser = factory.Browser();
        var email = $"{Guid.NewGuid():N}@example.test";
        var password = $"{Guid.NewGuid():N}!aA1";
        var account = new { email, password, displayName = "Operator" };
        using var denied = await browser.PostAsJsonAsync("/api/auth/register", account);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        await PilotFactory.RefreshCsrfAsync(browser);
        using var register = await browser.PostAsJsonAsync("/api/auth/register", account);
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/auth/me")).StatusCode);

        browser.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        var credentials = new { email, password };
        using var noToken = await browser.PostAsJsonAsync("/api/auth/login", credentials);
        Assert.Equal(HttpStatusCode.Forbidden, noToken.StatusCode);

        await PilotFactory.RefreshCsrfAsync(browser);
        using var login = await browser.PostAsJsonAsync("/api/auth/login", credentials);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var session = await browser.GetFromJsonAsync<JsonElement>("/api/auth/me");
        Assert.Equal(email, session.GetProperty("email").GetString());

        using var stale = await browser.PostAsJsonAsync("/api/workspaces", new { name = "Unexpected" });
        Assert.Equal(HttpStatusCode.Forbidden, stale.StatusCode);
        await PilotFactory.RefreshCsrfAsync(browser);
        var list = await browser.GetFromJsonAsync<JsonElement>("/api/workspaces");
        Assert.Empty(list.GetProperty("items").EnumerateArray());
        using var logout = await browser.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/workspaces")).StatusCode);
    }

    [Fact]
    public async Task Workspace_creation_seeds_one_owner_five_stages_and_isolates_settings()
    {
        using var owner = await factory.UserAsync();
        using var outsider = await factory.UserAsync();
        var atlas = await factory.WorkspaceAsync(owner);
        var bravo = await factory.WorkspaceAsync(outsider, "Bravo");

        var current = await owner.GetFromJsonAsync<JsonElement>("/api/auth/me");
        var list = await owner.GetFromJsonAsync<JsonElement>("/api/workspaces");
        var visible = Assert.Single(list.GetProperty("items").EnumerateArray());
        Assert.Equal(atlas, visible.GetProperty("id").GetGuid());
        Assert.Equal("owner", visible.GetProperty("role").GetString());
        using var result = await owner.GetAsync($"/api/workspaces/{atlas}/settings");
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.True(result.Headers.CacheControl?.NoStore);
        var settings = await result.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Atlas", settings.GetProperty("name").GetString());
        Assert.Equal("UZS", settings.GetProperty("currency").GetString());
        Assert.Equal("Asia/Tashkent", settings.GetProperty("zone").GetString());
        Assert.False(settings.GetProperty("aiEnabled").GetBoolean());
        Assert.Equal(1, settings.GetProperty("version").GetInt32());

        using var foreign = await owner.GetAsync($"/api/workspaces/{bravo}/settings");
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
        Assert.Equal("application/problem+json", foreign.Content.Headers.ContentType?.MediaType);
        Assert.False((await foreign.Content.ReadFromJsonAsync<JsonElement>()).TryGetProperty("name", out _));

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var member = await db.Memberships.SingleAsync(m => m.WorkspaceId == atlas);
        Assert.True(member.Active);
        Assert.Equal("owner", member.Role);
        Assert.Equal(current.GetProperty("userId").GetString(), member.UserId);
        var stages = await db.Stages.Where(s => s.WorkspaceId == atlas).OrderBy(s => s.SortOrder).ToListAsync();
        Assert.Equal(["new", "contacted", "negotiation", "won", "lost"], stages.Select(s => s.Key));
        Assert.Equal(["open", "open", "open", "won", "lost"], stages.Select(s => s.Outcome));
    }
}
