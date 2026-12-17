using MiniCRM.Api;
using MiniCRM.Api.Features.Assistance;
using MiniCRM.Api.Features.Auth;
using MiniCRM.Api.Features.Sales;
using MiniCRM.Api.Features.Telegram;
using MiniCRM.Application.Features.Sales;
using MiniCRM.Api.Features.Workspaces;
using MiniCRM.Application.Features.Workspaces;
using Microsoft.EntityFrameworkCore;
using MiniCRM.Application.Abstractions;
using MiniCRM.Infrastructure.Data;
using MiniCRM.Infrastructure.Assistance;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.None);
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Default")
        ?? throw new InvalidOperationException("Set ConnectionStrings__Default.")));
builder.Services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddAccess();
builder.Services.AddWorkspaces();
builder.Services.AddSales();
builder.Services.AddTelegram(builder.Configuration);
builder.Services.AddOpenAiAssistance(builder.Configuration);
var app = builder.Build();
app.UseAccess();
app.MapAuth();
app.MapWorkspaces();
app.MapSales();
app.MapTelegram();
app.MapAssistance();
app.MapGet("/health/live", () => Results.Ok());
app.MapGet("/health/ready", async (IAppDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) && !(await db.Database.GetPendingMigrationsAsync(ct)).Any()
        ? Results.Ok() : Results.StatusCode(503));
app.Run();

public partial class Program;
