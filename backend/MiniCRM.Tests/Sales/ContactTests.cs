using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace MiniCRM.Tests.Sales;

public class ContactTests(PilotFactory factory) : IClassFixture<PilotFactory>
{
    [Fact]
    public async Task Foreign_workspace_and_foreign_children_cannot_be_read_or_written()
    {
        using var client = await factory.UserAsync();
        using var other = await factory.UserAsync();
        var here = Contacts(await factory.WorkspaceAsync(client));
        var there = Contacts(await factory.WorkspaceAsync(other));

        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(there, new { name = "Lola" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(there)).StatusCode);
        Assert.Empty(await Items(other, there));

        var contact = await Created(other, there, new { name = "Lola", phone = "123" });
        var id = contact.GetProperty("id").GetGuid();
        await Created(other, $"{there}/{id}/notes", new { text = "Internal" });

        Assert.Empty(await Items(client, here + "?q=lola"));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{here}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{here}/{id}/notes")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync($"{here}/{id}/notes", new { text = "Blocked" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync($"{here}/{id}", new { name = "Blocked", version = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Delete(client, $"{here}/{id}", 1)).StatusCode);
        Assert.Single(await Items(other, $"{there}/{id}/notes"));
        var local = await Created(client, here, new { name = "Lola", phone = "123" });
        Assert.False(local.GetProperty("matchWarning").GetBoolean());
    }

    [Fact]
    public async Task Contact_edits_are_versioned_and_only_unused_contacts_can_be_deleted()
    {
        using var client = await factory.UserAsync();
        var path = Contacts(await factory.WorkspaceAsync(client));
        var saved = await Created(client, path, new { name = "  Lola  ", phone = "  ", email = " " });
        var id = saved.GetProperty("id").GetGuid();
        var url = $"{path}/{id}";
        var read = await client.GetFromJsonAsync<JsonElement>(url);
        Assert.Equal("Lola", read.GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, read.GetProperty("phone").ValueKind);
        Assert.Equal(JsonValueKind.Null, read.GetProperty("email").ValueKind);
        Assert.Equal(1, read.GetProperty("version").GetInt32());

        var edit = new { name = " Lola Ali ", version = 1 };
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync(url, edit)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync(url, new { name = "Stale", version = 1 })).StatusCode);
        var found = Assert.Single(await Items(client, path + "?q=LOLA"));
        Assert.Equal(id, found.GetProperty("id").GetGuid());
        Assert.Equal("Lola Ali", found.GetProperty("name").GetString());
        Assert.Equal(2, found.GetProperty("version").GetInt32());

        Assert.Equal(HttpStatusCode.BadRequest, (await client.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Delete(client, url, 1)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Delete(client, url, 2)).StatusCode);
        Assert.Empty(await Items(client, path + "?q=LOLA"));
    }

    [Fact]
    public async Task Shared_phone_or_email_warns_without_merging_and_search_uses_normalized_values()
    {
        using var client = await factory.UserAsync();
        var path = Contacts(await factory.WorkspaceAsync(client));
        var first = await Created(client, path, new { name = "A", phone = "+1 (202) 555-0123", email = "Demo@example.test" });
        var second = await Created(client, path, new { name = "B", phone = "12025550123" });
        var third = await Created(client, path, new { name = "C", email = " demo@EXAMPLE.test " });
        var fourth = await Created(client, path, new { name = "A" });
        Assert.False(first.GetProperty("matchWarning").GetBoolean());
        Assert.True(second.GetProperty("matchWarning").GetBoolean());
        Assert.True(third.GetProperty("matchWarning").GetBoolean());
        Assert.False(fourth.GetProperty("matchWarning").GetBoolean());
        Assert.Equal(4, (await Items(client, path + "?q=")).Select(c => c.GetProperty("id").GetGuid()).Distinct().Count());
        Assert.Equal(["A", "B"], (await Items(client, path + "?q=25550")).Select(c => c.GetProperty("name").GetString()));
        Assert.Equal(["A", "C"], (await Items(client, path + "?q=DEMO%40")).Select(c => c.GetProperty("name").GetString()));
    }

    [Fact]
    public async Task Invalid_fields_and_client_supplied_workspace_cannot_create_a_contact()
    {
        using var client = await factory.UserAsync();
        var workspaceId = await factory.WorkspaceAsync(client);
        var path = Contacts(workspaceId);
        object[] invalid = [
            new { name = " " }, new { name = new string('x', 201) },
            new { name = "A", phone = new string('1', 51) }, new { name = "A", email = "invalid" },
            new { name = "A", email = new string('x', 245) + "@example.test" }, new { name = "A", workspaceId }
        ];
        foreach (var input in invalid)
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, input)).StatusCode);
        Assert.Empty(await Items(client, path));
    }

    [Fact]
    public async Task Notes_keep_server_authorship_and_block_contact_deletion()
    {
        using var client = await factory.UserAsync();
        var me = await client.GetFromJsonAsync<JsonElement>("/api/auth/me");
        var path = Contacts(await factory.WorkspaceAsync(client));
        var contact = await Created(client, path, new { name = "Lola" });
        var url = $"{path}/{contact.GetProperty("id").GetGuid()}";
        var notes = url + "/notes";
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(notes, new { text = " " })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(notes, new { text = new string('x', 4001) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(notes, new { text = "Note", authorId = "spoof" })).StatusCode);
        var note = await Created(client, notes, new { text = "  Internal  " });
        Assert.Equal("Internal", note.GetProperty("text").GetString());
        Assert.Equal(me.GetProperty("userId").GetString(), note.GetProperty("authorId").GetString());
        Assert.Equal(TimeSpan.Zero, note.GetProperty("createdAt").GetDateTimeOffset().Offset);
        var denied = await Delete(client, url, 1);
        Assert.Equal(HttpStatusCode.Conflict, denied.StatusCode);
        var error = await denied.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("contact_in_use", error.GetProperty("code").GetString());
        var saved = Assert.Single(await Items(client, notes));
        Assert.Equal(note.GetProperty("id").GetGuid(), saved.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Cursor_is_bound_to_workspace_and_filters_and_rechecks_access()
    {
        using var client = await factory.UserAsync();
        using var outsider = await factory.UserAsync();
        var path = Contacts(await factory.WorkspaceAsync(client));
        var other = Contacts(await factory.WorkspaceAsync(client, "Second"));
        await Created(client, path, new { name = "AB" });
        await Created(client, path, new { name = "AA" });
        var page = await client.GetFromJsonAsync<JsonElement>(path + "?limit=1&q=A");
        Assert.Equal("AA", Assert.Single(page.GetProperty("items").EnumerateArray()).GetProperty("name").GetString());
        var query = "?limit=1&q=A&cursor=" + Uri.EscapeDataString(page.GetProperty("nextCursor").GetString()!);
        var last = await client.GetFromJsonAsync<JsonElement>(path + query);
        Assert.Equal("AB", Assert.Single(last.GetProperty("items").EnumerateArray()).GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, last.GetProperty("nextCursor").ValueKind);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(other + query)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(path + query.Replace("q=A", "q=B"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await outsider.GetAsync(path + query)).StatusCode);
    }

    private static string Contacts(Guid workspaceId) => $"/api/workspaces/{workspaceId}/contacts";

    private static async Task<JsonElement[]> Items(HttpClient client, string path)
    {
        var page = await client.GetFromJsonAsync<JsonElement>(path);
        return page.GetProperty("items").EnumerateArray().ToArray();
    }

    private static async Task<JsonElement> Created(HttpClient client, string path, object input)
    {
        using var response = await client.PostAsJsonAsync(path, input);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        if (path.EndsWith("/contacts", StringComparison.Ordinal))
            Assert.Equal($"{path}/{body.GetProperty("id").GetGuid()}", response.Headers.Location?.ToString());
        return body;
    }

    private static async Task<HttpResponseMessage> Delete(HttpClient client, string url, int version)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, url);
        request.Headers.IfMatch.ParseAdd($"\"{version}\"");
        return await client.SendAsync(request);
    }
}
