using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using MiniCRM.Infrastructure.Data;
using Npgsql;

namespace MiniCRM.Tests;

public class PilotFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    protected Action<IServiceCollection>? ConfigureServicesForTest { get; init; }
    protected IReadOnlyDictionary<string, string?>? ConfigurationForTest { get; init; }
    private readonly string database = $"minicrm_test_{Guid.NewGuid():N}";
    private readonly NpgsqlConnectionStringBuilder admin = new(
        Environment.GetEnvironmentVariable("MINICRM_TEST_DB")
        ?? throw new InvalidOperationException("Set MINICRM_TEST_DB to a disposable PostgreSQL server."));
    private bool created;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var connection = new NpgsqlConnectionStringBuilder(admin.ConnectionString) { Database = database, Pooling = false };
        builder.UseEnvironment("Testing").UseSetting("ConnectionStrings:Default", connection.ConnectionString);
        if (ConfigurationForTest is not null)
            builder.ConfigureAppConfiguration((_, sources) => sources.AddInMemoryCollection(ConfigurationForTest));
        if (ConfigureServicesForTest is not null)
            builder.ConfigureServices(ConfigureServicesForTest);
    }

    public async Task InitializeAsync()
    {
        await ExecuteAdminAsync($"CREATE DATABASE \"{database}\"");
        created = true;
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (db.Database.GetDbConnection().Database != database)
            throw new InvalidOperationException("Database override failed.");
        await db.Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        try
        {
            await DisposeAsync();
        }
        finally
        {
            if (created) await ExecuteAdminAsync($"DROP DATABASE \"{database}\" WITH (FORCE)");
        }
    }

    private async Task ExecuteAdminAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(admin.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    public HttpClient Browser() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false
    });

    public static async Task RefreshCsrfAsync(HttpClient client)
    {
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        var csrf = await client.GetFromJsonAsync<JsonElement>("/api/auth/csrf");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", csrf.GetProperty("token").GetString());
    }

    public async Task<HttpClient> UserAsync()
    {
        var client = Browser();
        await RefreshCsrfAsync(client);
        var email = $"{Guid.NewGuid():N}@example.test";
        var password = $"{Guid.NewGuid():N}!aA1";
        using var register = await client.PostAsJsonAsync("/api/auth/register", new { email, password, displayName = "Operator" });
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        await RefreshCsrfAsync(client);
        return client;
    }

    public async Task<Guid> WorkspaceAsync(HttpClient client, string name = "Atlas")
    {
        using var result = await client.PostAsJsonAsync("/api/workspaces", new { name });
        Assert.Equal(HttpStatusCode.Created, result.StatusCode);
        return (await result.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }
}
