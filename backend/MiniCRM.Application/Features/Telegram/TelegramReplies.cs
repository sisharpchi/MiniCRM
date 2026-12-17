using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MiniCRM.Application.Abstractions;
using MiniCRM.Application.Features.Sales;
using MiniCRM.Domain;

namespace MiniCRM.Application.Features.Telegram;

public sealed class TelegramReplies(IAppDbContext db, IWorkspaceAccess access, ITelegramProvider provider,
    ITelegramProtection protection, TimeProvider time, ILogger<TelegramReplies> logger)
{
    public async Task<List<TelegramMessage>> ThreadAsync(string actor, Guid workspaceId, Guid dealId, int offset,
        int limit, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspaceId, ct);
        if (!await db.Deals.AnyAsync(d => d.WorkspaceId == workspaceId && d.Id == dealId, ct)) throw DealNotFound();
        var messages = await db.Messages.AsNoTracking().Where(m => m.WorkspaceId == workspaceId && m.DealId == dealId)
            .OrderBy(m => m.CreatedAt).ThenBy(m => m.ProviderMessageId == null)
            .ThenBy(m => m.ProviderMessageId).ThenBy(m => m.Id)
            .Skip(offset).Take(limit + 1).ToListAsync(ct);
        var now = time.GetUtcNow();
        return messages.Select(m => new TelegramMessage(m.Id, m.Direction, m.Body, StateAt(m, now), m.CreatedAt,
            m.RequestId, m.ActorId, m.AcknowledgedAt, m.AcknowledgedBy)).ToList();
    }

    public async Task<TelegramReplyPreview> PreviewAsync(string actor, Guid workspaceId, Guid dealId, string? text, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspaceId, ct);
        var body = ValidateText(text);
        var target = await ReadDestinationAsync(workspaceId, dealId, ct);
        var now = time.GetUtcNow();
        await RequireResolvedAsync(workspaceId, dealId, now, ct);

        var review = new ReplyReview(actor, workspaceId, dealId, target.ChatId, target.ConnectionId, target.ConnectionVersion,
            target.Recipient, TextDigest(body), now.AddMinutes(5), Guid.NewGuid());
        return new(target.Recipient, target.BotUsername, body, protection.ProtectPreview(review), review.ExpiresAt);
    }

    public async Task<TelegramAttemptResult> SendAsync(string actor, Guid workspaceId, Guid dealId, string? text,
        string? proof, Guid requestId, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspaceId, ct);
        var body = ValidateText(text);
        if (requestId == Guid.Empty) throw new AppError(400, "invalid_request_id", "Supply a request ID.");
        if (proof is not { Length: > 0 and <= 4096 }) throw InvalidPreview();
        var requestDigest = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new[] { body, proof }));

        Message attempt;
        ReplyDestination target;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            await db.LockWorkspaceAsync(workspaceId, ct);
            await access.RequireAsync(actor, workspaceId, ct);
            var saved = await db.Messages.AsNoTracking().SingleOrDefaultAsync(m => m.WorkspaceId == workspaceId && m.RequestId == requestId, ct);
            if (saved is not null)
            {
                if (saved.DealId != dealId || saved.ActorId != actor || saved.PayloadDigest is not { } digest ||
                    !CryptographicOperations.FixedTimeEquals(digest, requestDigest))
                    throw new AppError(409, "request_conflict", "This request ID is already in use.");
                return new(Attempt(saved, time.GetUtcNow()), false);
            }

            target = await ReadDestinationAsync(workspaceId, dealId, ct);
            var now = time.GetUtcNow();
            var review = protection.ReadPreview(proof);
            if (review is null || review.ExpiresAt <= now || review.Actor != actor || review.WorkspaceId != workspaceId ||
                review.DealId != dealId || review.ChatId != target.ChatId || review.ConnectionId != target.ConnectionId ||
                review.ConnectionVersion != target.ConnectionVersion || review.Recipient != target.Recipient ||
                review.TextDigest != TextDigest(body)) throw InvalidPreview();
            if (await db.Messages.AnyAsync(m => m.WorkspaceId == workspaceId && m.PreviewNonce == review.Nonce, ct))
                throw new AppError(409, "preview_used", "Review this reply again before sending.");
            await RequireResolvedAsync(workspaceId, dealId, now, ct);
            attempt = new Message
            {
                WorkspaceId = workspaceId, DealId = dealId, ChatId = target.ChatId, ConnectionId = target.ConnectionId,
                Direction = "outbound", State = "pending", Body = body, ActorId = actor, RequestId = requestId,
                PreviewNonce = review.Nonce, PayloadDigest = requestDigest, CreatedAt = now
            };
            db.Messages.Add(attempt);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        using var dispatch = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        TelegramSendResult delivery;
        try
        {
            await access.RequireAsync(actor, workspaceId, dispatch.Token);
            var token = protection.ReadToken(workspaceId, target.ProtectedToken);
            delivery = token is null ? new(TelegramDelivery.Failed)
                : await provider.SendAsync(token, target.ExternalChatId, body, dispatch.Token);
        }
        catch (AppError)
        {
            await CompleteAsync(attempt, new(TelegramDelivery.Failed));
            throw;
        }
        catch (OperationCanceledException)
        {
            delivery = new(TelegramDelivery.Unknown);
        }
        var completed = await CompleteAsync(attempt, delivery);
        logger.LogInformation("Telegram reply finalized with state {State}", completed.State);
        return new(Attempt(completed, time.GetUtcNow()), true);
    }

    public async Task<TelegramAttempt> GetAsync(string actor, Guid workspaceId, Guid dealId, Guid requestId, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspaceId, ct);
        return Attempt(await FindAttemptAsync(workspaceId, dealId, requestId, ct), time.GetUtcNow());
    }

    public async Task<TelegramAttempt> AcknowledgeAsync(string actor, Guid workspaceId, Guid dealId, Guid requestId,
        bool? understood, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspaceId, ct);
        if (understood != true) throw new AppError(400, "acknowledgment_required", "Confirm that delivery may have occurred.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockWorkspaceAsync(workspaceId, ct);
        await access.RequireAsync(actor, workspaceId, ct);
        var row = await FindAttemptAsync(workspaceId, dealId, requestId, ct);
        var now = time.GetUtcNow();
        if (StateAt(row, now) != "unknown") throw new AppError(409, "reply_not_unknown", "Only unknown delivery can be acknowledged.");
        if (row.AcknowledgedAt is null)
        {
            row.State = "unknown";
            row.AcknowledgedAt = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
            row.AcknowledgedBy = actor;
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return Attempt(row, now);
    }

    private async Task<Message> CompleteAsync(Message attempt, TelegramSendResult delivery)
    {
        using var finish = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await using var tx = await db.Database.BeginTransactionAsync(finish.Token);
        await db.LockWorkspaceAsync(attempt.WorkspaceId, finish.Token);
        // Update only provider-owned fields to preserve an acknowledgment made after a delayed response.
        var accepted = delivery.State == TelegramDelivery.Accepted && delivery.ProviderMessageId is > 0;
        var state = accepted ? "accepted" : delivery.State == TelegramDelivery.Failed ? "failed" : "unknown";
        var messageId = accepted ? delivery.ProviderMessageId : null;
        var record = db.Messages.Where(m => m.WorkspaceId == attempt.WorkspaceId && m.DealId == attempt.DealId && m.Id == attempt.Id);
        await record.ExecuteUpdateAsync(m => m.SetProperty(x => x.State, state).SetProperty(x => x.ProviderMessageId, messageId), finish.Token);
        var completed = await record.AsNoTracking().SingleAsync(finish.Token);
        await tx.CommitAsync(finish.Token);
        return completed;
    }

    private async Task<ReplyDestination> ReadDestinationAsync(Guid workspaceId, Guid dealId, CancellationToken ct)
    {
        var deal = await db.Deals.AsNoTracking().SingleOrDefaultAsync(d => d.WorkspaceId == workspaceId && d.Id == dealId, ct)
            ?? throw DealNotFound();
        if (deal.Source == "telegram" && deal.ChatId is { } chatId && deal.ClosedAt is null)
        {
            var destination = await (
                from chat in db.Chats.AsNoTracking()
                join contact in db.Contacts.AsNoTracking() on new { chat.WorkspaceId, Id = chat.ContactId } equals new { contact.WorkspaceId, contact.Id }
                join connection in db.TelegramConnections.AsNoTracking() on new { chat.WorkspaceId, Id = chat.ConnectionId } equals new { connection.WorkspaceId, connection.Id }
                where chat.WorkspaceId == workspaceId && chat.Id == chatId && chat.ContactId == deal.ContactId &&
                    connection.State == "active" && connection.ProtectedToken != null
                select new ReplyDestination(chat.Id, chat.ExternalChatId, connection.Id, connection.Version,
                    connection.Username, connection.ProtectedToken!, contact.Name)).SingleOrDefaultAsync(ct);
            if (destination is not null) return destination;
        }
        throw new AppError(409, "reply_unavailable", "Replies require an open Telegram deal and an active bot.");
    }

    private async Task RequireResolvedAsync(Guid workspaceId, Guid dealId, DateTimeOffset now, CancellationToken ct)
    {
        var cutoff = now - ReplyDelivery.PendingTimeout;
        var attempts = db.Messages.Where(m => m.WorkspaceId == workspaceId && m.DealId == dealId);
        if (await attempts.AnyAsync(m => m.State == "pending" && m.CreatedAt > cutoff, ct))
            throw new AppError(409, "reply_pending", "A Telegram reply is pending.");
        if (await attempts.AnyAsync(m => (m.State == "unknown" || (m.State == "pending" && m.CreatedAt <= cutoff)) &&
            m.AcknowledgedAt == null, ct))
            throw new AppError(409, "reply_unknown", "Acknowledge the unknown delivery before continuing.");
    }

    private async Task<Message> FindAttemptAsync(Guid workspaceId, Guid dealId, Guid requestId, CancellationToken ct) =>
        await db.Messages.SingleOrDefaultAsync(m => m.WorkspaceId == workspaceId && m.DealId == dealId && m.RequestId == requestId, ct)
        ?? throw new AppError(404, "reply_not_found", "Reply attempt was not found.");

    private static string StateAt(Message m, DateTimeOffset now) =>
        m.State == "pending" && m.CreatedAt <= now - ReplyDelivery.PendingTimeout ? "unknown" : m.State;
    private static TelegramAttempt Attempt(Message m, DateTimeOffset now) =>
        new(m.RequestId!.Value, StateAt(m, now), m.Id, m.AcknowledgedAt, m.AcknowledgedBy);
    private static string TextDigest(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    private static string ValidateText(string? text) => text is null || string.IsNullOrWhiteSpace(text) ||
        text.Contains('\0') || text.EnumerateRunes().Take(4097).Count() > 4096
        ? throw new AppError(400, "invalid_reply_text", "Enter 1–4,096 characters of plain text.") : text;
    private static AppError InvalidPreview() => new(409, "invalid_preview", "Review the current text and recipient again before sending.");
    private static AppError DealNotFound() => new(404, "deal_not_found", "Deal was not found.");

    private sealed record ReplyDestination(Guid ChatId, long ExternalChatId, Guid ConnectionId, int ConnectionVersion,
        string BotUsername, string ProtectedToken, string Recipient);
}
