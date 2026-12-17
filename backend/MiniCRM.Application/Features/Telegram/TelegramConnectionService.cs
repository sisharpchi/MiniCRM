using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MiniCRM.Application.Abstractions;
using MiniCRM.Application.Features.Sales;
using MiniCRM.Domain;

namespace MiniCRM.Application.Features.Telegram;

public sealed class TelegramConnectionService(IAppDbContext db, IWorkspaceAccess access, ITelegramProvider provider,
    ITelegramProtection protection, TelegramWebhookAddress publicAddress, TimeProvider time,
    ILogger<TelegramConnectionService> logger)
{
    private static readonly TimeSpan SetupLease = TimeSpan.FromMinutes(1);

    public async Task<TelegramConnectionView> GetAsync(string actor, Guid workspaceId, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspaceId, ct);
        var connection = await db.TelegramConnections.AsNoTracking().SingleOrDefaultAsync(c => c.WorkspaceId == workspaceId, ct);
        return connection is null ? new("disconnected", null, 0) : View(connection);
    }

    public async Task<TelegramConnectionView> ConnectAsync(string actor, Guid workspaceId, string? token, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspaceId, ct, owner: true);
        if (token is not { Length: > 0 and <= 256 } || !Regex.IsMatch(token, @"\A[0-9]+:[a-zA-Z0-9_-]+\z"))
            throw new AppError(400, "invalid_telegram_token", "Enter a valid Telegram bot token.");

        var previous = await db.TelegramConnections.AsNoTracking().SingleOrDefaultAsync(c => c.WorkspaceId == workspaceId, ct);
        CheckCanConnect(previous);
        var connectionId = previous?.Id ?? Guid.NewGuid();
        var webhookUrl = publicAddress.ForConnection(connectionId);
        var bot = await provider.GetBotAsync(token, ct)
            ?? throw new AppError(503, "telegram_unavailable", "Could not verify the Telegram bot.");
        CheckBot(previous, bot);
        if (await db.TelegramConnections.AnyAsync(c => c.WorkspaceId != workspaceId && c.BotUserId == bot.Id, ct))
            throw BotInUse();

        var currentWebhook = await provider.GetWebhookAsync(token, ct)
            ?? throw new AppError(503, "telegram_unavailable", "Could not verify the Telegram webhook.");
        if (currentWebhook.Length > 0 && currentWebhook != webhookUrl.AbsoluteUri)
            throw new AppError(409, "telegram_webhook_in_use", "The bot already has a different webhook.");

        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        TelegramConnection connection;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            await db.LockWorkspaceAsync(workspaceId, ct);
            await access.RequireAsync(actor, workspaceId, ct, owner: true);
            var saved = await db.TelegramConnections.SingleOrDefaultAsync(c => c.WorkspaceId == workspaceId, ct);
            CheckCanConnect(saved);
            CheckBot(saved, bot);
            if (saved?.Version != previous?.Version)
                throw new AppError(409, "stale_version", "Telegram connection changed.");

            var now = time.GetUtcNow();
            connection = saved ?? new TelegramConnection
            {
                Id = connectionId, WorkspaceId = workspaceId, BotUserId = bot.Id, Username = bot.Username, CreatedAt = now
            };
            if (saved is null) db.TelegramConnections.Add(connection);
            else connection.Version++;
            connection.Username = bot.Username;
            connection.ProtectedToken = protection.ProtectToken(workspaceId, token);
            connection.SecretDigest = DigestSecret(secret);
            connection.State = "connecting";
            connection.UpdatedAt = now;
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException ex) when (ex.InnerException is DbException { SqlState: "23505" })
            {
                throw BotInUse();
            }
            await tx.CommitAsync(ct);
        }

        using var finish = new CancellationTokenSource(TimeSpan.FromSeconds(35));
        var registered = await provider.RegisterWebhookAsync(token, webhookUrl, secret, finish.Token) &&
            await provider.GetWebhookAsync(token, finish.Token) == webhookUrl.AbsoluteUri;
        await SetStateAsync(connection, registered ? "active" : "failed", clearSecrets: !registered, finish.Token);
        logger.LogInformation("Telegram setup completed with outcome {Outcome}", registered ? "active" : "failed");
        if (!registered) throw new AppError(503, "telegram_unavailable", "Could not register the Telegram webhook.");
        return View(connection);
    }

    public async Task DisconnectAsync(string actor, Guid workspaceId, int version, CancellationToken ct)
    {
        TelegramConnection connection;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            await access.RequireAsync(actor, workspaceId, ct, owner: true);
            await db.LockWorkspaceAsync(workspaceId, ct);
            await access.RequireAsync(actor, workspaceId, ct, owner: true);
            connection = await db.TelegramConnections.SingleOrDefaultAsync(c => c.WorkspaceId == workspaceId, ct)
                ?? throw new AppError(404, "telegram_not_found", "Telegram connection was not found.");
            if (connection.Version != version)
                throw new AppError(409, "stale_version", "Telegram connection changed.");
            if (connection.State == "disconnected") return;
            CheckBusy(connection);
            var cutoff = time.GetUtcNow() - ReplyDelivery.PendingTimeout;
            if (await db.Messages.AnyAsync(m => m.WorkspaceId == workspaceId && m.ConnectionId == connection.Id &&
                m.State == "pending" && m.CreatedAt > cutoff, ct))
                throw new AppError(409, "reply_pending", "A Telegram reply is pending.");
            await SetStateAsync(connection, "disconnecting", clearSecrets: false, ct);
            await tx.CommitAsync(ct);
        }

        using var finish = new CancellationTokenSource(TimeSpan.FromSeconds(35));
        var token = connection.ProtectedToken is { } saved ? protection.ReadToken(workspaceId, saved) : null;
        var removed = false;
        if (token is not null)
        {
            var webhook = await provider.GetWebhookAsync(token, finish.Token);
            var ownAddress = publicAddress.PublicBaseUrl is null ? null : publicAddress.ForConnection(connection.Id).AbsoluteUri;
            removed = webhook == "" || (webhook is not null && webhook == ownAddress &&
                await provider.DeleteWebhookAsync(token, finish.Token));
        }
        await SetStateAsync(connection, "disconnected", clearSecrets: true, finish.Token);
        logger.LogInformation("Telegram disconnect completed with provider cleanup {Verified}", removed);
        if (!removed) throw new AppError(503, "telegram_cleanup_failed", "Telegram was paused. Webhook cleanup could not be verified.");
    }

    internal static byte[] DigestSecret(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));

    private async Task SetStateAsync(TelegramConnection connection, string state, bool clearSecrets, CancellationToken ct)
    {
        connection.State = state;
        connection.Version++;
        connection.UpdatedAt = time.GetUtcNow();
        if (clearSecrets)
        {
            connection.ProtectedToken = null;
            connection.SecretDigest = null;
        }
        await db.SaveChangesAsync(ct);
    }

    private void CheckCanConnect(TelegramConnection? connection)
    {
        if (connection is null) return;
        CheckBusy(connection);
        if (connection.State == "active")
            throw new AppError(409, "telegram_already_connected", "Disconnect the active connection first.");
    }

    private void CheckBusy(TelegramConnection connection)
    {
        if (Transitional(connection) && !CanRetry(connection))
            throw new AppError(409, "telegram_busy", "Telegram setup is in progress.");
    }

    private bool CanRetry(TelegramConnection connection) =>
        Transitional(connection) && connection.UpdatedAt <= time.GetUtcNow() - SetupLease;

    private static bool Transitional(TelegramConnection connection) =>
        connection.State is "connecting" or "disconnecting";

    private static void CheckBot(TelegramConnection? connection, TelegramBot bot)
    {
        if (connection is not null && connection.BotUserId != bot.Id)
            throw new AppError(409, "telegram_bot_mismatch", "Reconnect the same Telegram bot.");
    }

    private static AppError BotInUse() => new(409, "telegram_bot_in_use", "The Telegram bot is already connected.");
    private TelegramConnectionView View(TelegramConnection c) => new(c.State, c.Username, c.Version, CanRetry(c));
}
