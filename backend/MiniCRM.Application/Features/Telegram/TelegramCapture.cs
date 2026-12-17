using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using MiniCRM.Application.Abstractions;
using MiniCRM.Domain;

namespace MiniCRM.Application.Features.Telegram;

public sealed class TelegramCapture(IAppDbContext db, TimeProvider time)
{
    public async Task<Guid> VerifyAsync(Guid connectionId, string? secret, CancellationToken ct)
    {
        if (secret is not { Length: > 0 and <= 256 }) throw Forbidden();
        var connection = await db.TelegramConnections.AsNoTracking().SingleOrDefaultAsync(c => c.Id == connectionId, ct);
        return Verify(connection, TelegramConnectionService.DigestSecret(secret)).WorkspaceId;
    }

    public async Task CaptureAsync(Guid workspaceId, Guid connectionId, string secret, IncomingTelegramText update, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockWorkspaceAsync(workspaceId, ct);
        var row = await db.TelegramConnections.AsNoTracking()
            .SingleOrDefaultAsync(c => c.WorkspaceId == workspaceId && c.Id == connectionId, ct);
        Verify(row, TelegramConnectionService.DigestSecret(secret));
        if (await db.UpdateReceipts.AnyAsync(r => r.WorkspaceId == workspaceId && r.ConnectionId == connectionId &&
            r.UpdateId == update.UpdateId, ct)) return;

        var now = time.GetUtcNow();
        db.UpdateReceipts.Add(new UpdateReceipt
        {
            WorkspaceId = workspaceId, ConnectionId = connectionId, UpdateId = update.UpdateId, ReceivedAt = now
        });
        await db.SaveChangesAsync(ct);

        var chat = await db.Chats.SingleOrDefaultAsync(c => c.WorkspaceId == workspaceId && c.ConnectionId == connectionId &&
            c.ExternalChatId == update.ChatId, ct);
        if (chat is null)
        {
            var contact = new Contact { WorkspaceId = workspaceId, Name = ContactName(update), CreatedAt = now, UpdatedAt = now };
            chat = new Chat
            {
                WorkspaceId = workspaceId, ConnectionId = connectionId, ContactId = contact.Id,
                ExternalChatId = update.ChatId, CreatedAt = now
            };
            db.Contacts.Add(contact);
            db.Chats.Add(chat);
        }
        else if (await db.Messages.AnyAsync(m => m.WorkspaceId == workspaceId && m.ChatId == chat.Id &&
            m.ProviderMessageId == update.MessageId, ct))
        {
            await tx.CommitAsync(ct);
            return;
        }

        var deal = await db.Deals.SingleOrDefaultAsync(d => d.WorkspaceId == workspaceId && d.ChatId == chat.Id && d.ClosedAt == null, ct);
        if (deal is null)
        {
            var stage = await db.Stages.SingleAsync(s => s.WorkspaceId == workspaceId && s.Key == "new", ct);
            deal = new Deal
            {
                WorkspaceId = workspaceId, ContactId = chat.ContactId, ChatId = chat.Id, Source = "telegram",
                StageId = stage.Id, Title = "Telegram inquiry", CreatedAt = now, UpdatedAt = now
            };
            db.Deals.Add(deal);
        }

        db.Messages.Add(new Message
        {
            WorkspaceId = workspaceId, DealId = deal.Id, ChatId = chat.Id, ConnectionId = connectionId,
            UpdateId = update.UpdateId, ProviderMessageId = update.MessageId, Direction = "inbound", State = "received",
            Body = update.Text, CreatedAt = update.SentAt
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private static TelegramConnection Verify(TelegramConnection? row, byte[] suppliedDigest)
    {
        if (row?.SecretDigest is not { } storedDigest || !CryptographicOperations.FixedTimeEquals(storedDigest, suppliedDigest))
            throw Forbidden();
        if (row.State is "connecting" or "disconnecting")
            throw new AppError(503, "telegram_unavailable", "Telegram intake is temporarily paused.");
        if (row.State != "active") throw Forbidden();
        return row;
    }

    private static string ContactName(IncomingTelegramText update)
    {
        var name = $"{update.FirstName?.Trim()} {update.LastName?.Trim()}".Replace("\0", "").Trim();
        if (name.Length == 0) return "Telegram visitor";
        if (name.Length <= 200) return name;
        return name[..(char.IsHighSurrogate(name[199]) ? 199 : 200)].TrimEnd();
    }

    internal static AppError Forbidden() => new(403, "invalid_webhook", "Telegram webhook credentials are invalid.");
}
