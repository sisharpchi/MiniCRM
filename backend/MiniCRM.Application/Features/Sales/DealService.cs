using System.Data;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using MiniCRM.Application.Abstractions;
using MiniCRM.Domain;

namespace MiniCRM.Application.Features.Sales;

public sealed record StageDto(Guid Id, string Key, int SortOrder, string Outcome);
public sealed record DealContactDto(Guid Id, string Name);
public sealed record DealTaskDto(Guid Id, string Title, DateTimeOffset DueAt);
public sealed record DealDto(Guid Id, DealContactDto Contact, string Title, string? Value, string? AssigneeId, Guid StageId,
    string Source, DealTaskDto? NextTask, int PendingTaskCount, DateTimeOffset? ClosedAt, string? LossReason,
    int Version, DateTimeOffset UpdatedAt, bool ReplyEligible);
public sealed record DealStageTotal(Guid StageId, int Count, string KnownValue, int UnquotedCount);
public sealed record DealPage(List<DealDto> Items, List<DealStageTotal> StageCounts);
public sealed record DealTransition(DealDto Deal, int CancelledTaskCount);
public sealed record DealFilters(Guid? StageId, string? Q, Guid? ContactId, string? Source, string? FollowUp, string? AssigneeId);

public sealed class DealService(IAppDbContext db, IWorkspaceAccess access, TimeProvider clock)
{
    public async Task<List<StageDto>> StagesAsync(string actor, Guid workspaceId, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspaceId, ct);
        return await Stages(workspaceId).OrderBy(stage => stage.SortOrder)
            .Select(stage => new StageDto(stage.Id, stage.Key, stage.SortOrder, stage.Outcome)).ToListAsync(ct);
    }

    public async Task<DealPage> ListAsync(string actor, Guid workspaceId, DealFilters filters,
        int offset, int limit, CancellationToken ct)
    {
        await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await access.RequireAsync(actor, workspaceId, ct);
        var stages = await Stages(workspaceId).OrderBy(stage => stage.SortOrder).Select(stage => stage.Id).ToListAsync(ct);
        if (filters.StageId is { } stage && !stages.Contains(stage)) throw NoStage();
        if (filters.ContactId is { } contact) await RequireContactAsync(workspaceId, contact, ct);
        if (filters.Source is not (null or "manual" or "telegram") ||
            filters.FollowUp is not (null or "missing" or "overdue" or "today"))
            throw new AppError(400, "invalid_deal_filter", "Check deal filters.");

        var query = Deals(workspaceId);
        if (filters.StageId is { } stageId) query = query.Where(row => row.Deal.StageId == stageId);
        if (filters.ContactId is { } contactId) query = query.Where(row => row.Deal.ContactId == contactId);
        if (filters.Source is { } source) query = query.Where(row => row.Deal.Source == source);
        if (filters.AssigneeId is { } assignee)
        {
            var id = assignee == "unassigned" ? null : assignee;
            query = query.Where(row => row.Deal.AssigneeId == id);
        }
        if (filters.Q?.Trim() is { Length: > 0 } term)
        {
            if (term.Length > 254 || term.Contains('\0'))
                throw new AppError(400, "invalid_deal_filter", "Check deal filters.");
            var lower = term.ToLowerInvariant();
            query = query.Where(row => row.Deal.Title.ToLower().Contains(lower) ||
                EF.Property<string>(row.Contact, "NormalizedName").Contains(lower));
        }

        var pending = FollowUpWindow.Pending(db, workspaceId);
        if (filters.FollowUp is { } followUp)
        {
            var now = clock.GetUtcNow();
            query = query.Where(row => row.Deal.ClosedAt == null);
            switch (followUp)
            {
                case "missing":
                    query = query.Where(row => !pending.Any(task => task.DealId == row.Deal.Id));
                    break;
                case "overdue":
                    query = query.Where(row => pending.Any(task => task.DealId == row.Deal.Id && task.DueAt < now));
                    break;
                case "today":
                    var zone = await db.Workspaces.Where(workspace => workspace.Id == workspaceId)
                        .Select(workspace => workspace.Zone).SingleAsync(ct);
                    var nextMidnight = FollowUpWindow.For(now, zone).NextMidnight;
                    query = query.Where(row => pending.Any(task => task.DealId == row.Deal.Id &&
                        task.DueAt >= now && task.DueAt < nextMidnight));
                    break;
            }
        }

        var totals = await query.GroupBy(row => row.Deal.StageId).Select(group => new
        {
            StageId = group.Key,
            Count = group.Count(),
            KnownValue = group.Sum(row => row.Deal.Value),
            UnquotedCount = group.Count(row => row.Deal.Value == null)
        }).ToDictionaryAsync(total => total.StageId, ct);
        var stageCounts = stages.Select(id => totals.TryGetValue(id, out var total)
            ? new DealStageTotal(id, total.Count, FormatValue(total.KnownValue ?? 0m)!, total.UnquotedCount)
            : new DealStageTotal(id, 0, "0.00", 0)).ToList();
        var rows = await View(query.OrderByDescending(row => row.Deal.UpdatedAt).ThenBy(row => row.Deal.Id)
            .Skip(offset).Take(limit + 1), workspaceId).ToListAsync(ct);
        await snapshot.CommitAsync(ct);
        return new(rows, stageCounts);
    }

    public async Task<DealDto> GetAsync(string actor, Guid workspaceId, Guid id, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspaceId, ct);
        return await ReadAsync(workspaceId, id, ct);
    }

    public async Task<DealDto> CreateAsync(string actor, Guid workspaceId, Guid? contactId,
        string? title, string? value, string? assigneeId, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspaceId, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockWorkspaceAsync(workspaceId, ct);
        await access.RequireAsync(actor, workspaceId, ct);
        if (contactId is null) throw new AppError(400, "contact_required", "Select a contact.");
        await RequireContactAsync(workspaceId, contactId.Value, ct);
        var stageId = await Stages(workspaceId).Where(stage => stage.Key == "new").Select(stage => stage.Id).SingleAsync(ct);
        var now = clock.GetUtcNow();
        var deal = new Deal
        {
            WorkspaceId = workspaceId, ContactId = contactId.Value, StageId = stageId, Title = CleanTitle(title),
            Value = ParseValue(value), AssigneeId = await AssigneeAsync(workspaceId, assigneeId, ct),
            CreatedAt = now, UpdatedAt = now
        };
        db.Deals.Add(deal);
        await db.SaveChangesAsync(ct);
        var result = await ReadAsync(workspaceId, deal.Id, ct);
        await tx.CommitAsync(ct);
        return result;
    }

    public async Task<DealDto> EditAsync(string actor, Guid workspaceId, Guid id, string? title,
        string? value, string? assigneeId, int? version, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspaceId, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockWorkspaceAsync(workspaceId, ct);
        await access.RequireAsync(actor, workspaceId, ct);
        var deal = await CurrentOpenDealAsync(workspaceId, id, version, ct);
        deal.Title = CleanTitle(title);
        deal.Value = ParseValue(value);
        deal.AssigneeId = await AssigneeAsync(workspaceId, assigneeId, ct);
        deal.UpdatedAt = clock.GetUtcNow();
        deal.Version++;
        await db.SaveChangesAsync(ct);
        var result = await ReadAsync(workspaceId, deal.Id, ct);
        await tx.CommitAsync(ct);
        return result;
    }

    public async Task<DealTransition> MoveAsync(string actor, Guid workspaceId, Guid id, Guid? stageId,
        int? version, bool? confirmClose, string? lossReason, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspaceId, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockWorkspaceAsync(workspaceId, ct);
        await access.RequireAsync(actor, workspaceId, ct);
        var deal = await CurrentOpenDealAsync(workspaceId, id, version, ct);
        if (stageId is null) throw new AppError(400, "stage_required", "Select a stage.");
        var stage = await Stages(workspaceId).SingleOrDefaultAsync(stage => stage.Id == stageId, ct) ?? throw NoStage();
        lossReason = lossReason?.Trim();
        if (string.IsNullOrEmpty(lossReason)) lossReason = null;
        if (lossReason is not null && (stage.Outcome != "lost" || lossReason.Length > 500 || lossReason.Contains('\0')))
            throw new AppError(400, "invalid_loss_reason", "Enter a loss reason of up to 500 characters for a Lost deal.");

        var cancelledCount = 0;
        if (deal.StageId != stage.Id)
        {
            var now = clock.GetUtcNow();
            if (stage.Outcome != "open")
            {
                if (confirmClose != true)
                    throw new AppError(400, "close_confirmation_required", "Confirm the outcome before closing the deal.");
                if (stage.Outcome == "won" && deal.Value is null)
                    throw new AppError(400, "value_required", "Enter a value before marking the deal Won.");
                await RequireResolvedRepliesAsync(workspaceId, id, now, ct);
                var pending = await FollowUpWindow.Pending(db, workspaceId).AsTracking()
                    .Where(task => task.DealId == id).ToListAsync(ct);
                foreach (var task in pending)
                {
                    task.CancelledAt = now;
                    task.Version++;
                }
                cancelledCount = pending.Count;
                deal.ClosedAt = now;
                deal.LossReason = lossReason;
            }
            deal.StageId = stage.Id;
            deal.UpdatedAt = now;
            deal.Version++;
            await db.SaveChangesAsync(ct);
        }
        var result = await ReadAsync(workspaceId, deal.Id, ct);
        await tx.CommitAsync(ct);
        return new(result, cancelledCount);
    }

    private IQueryable<Stage> Stages(Guid workspaceId) =>
        db.Stages.AsNoTracking().Where(stage => stage.WorkspaceId == workspaceId);

    private IQueryable<DealContact> Deals(Guid workspaceId) =>
        from deal in db.Deals.AsNoTracking()
        join contact in db.Contacts.AsNoTracking() on new { deal.WorkspaceId, Id = deal.ContactId }
            equals new { contact.WorkspaceId, contact.Id }
        where deal.WorkspaceId == workspaceId
        select new DealContact { Deal = deal, Contact = contact };

    private IQueryable<DealDto> View(IQueryable<DealContact> query, Guid workspaceId)
    {
        var pending = FollowUpWindow.Pending(db, workspaceId);
        var activeChats = from chat in db.Chats
                          join bot in db.TelegramConnections on new { chat.WorkspaceId, Id = chat.ConnectionId }
                              equals new { bot.WorkspaceId, bot.Id }
                          where chat.WorkspaceId == workspaceId && bot.State == "active"
                          select chat.Id;
        return query.Select(row => new DealDto(row.Deal.Id, new DealContactDto(row.Contact.Id, row.Contact.Name),
            row.Deal.Title, FormatValue(row.Deal.Value), row.Deal.AssigneeId, row.Deal.StageId, row.Deal.Source,
            pending.Where(task => task.DealId == row.Deal.Id).OrderBy(task => task.DueAt).ThenBy(task => task.Id)
                .Select(task => new DealTaskDto(task.Id, task.Title, task.DueAt)).FirstOrDefault(),
            pending.Count(task => task.DealId == row.Deal.Id),
            row.Deal.ClosedAt, row.Deal.LossReason, row.Deal.Version, row.Deal.UpdatedAt,
            row.Deal.Source == "telegram" && row.Deal.ClosedAt == null &&
                activeChats.Any(chatId => chatId == row.Deal.ChatId)));
    }

    private async Task<DealDto> ReadAsync(Guid workspaceId, Guid id, CancellationToken ct) =>
        await View(Deals(workspaceId).Where(row => row.Deal.Id == id), workspaceId).SingleOrDefaultAsync(ct) ?? throw NoDeal();

    private async Task<Deal> CurrentOpenDealAsync(Guid workspaceId, Guid id, int? version, CancellationToken ct)
    {
        if (version is null or < 1) throw new AppError(400, "invalid_version", "Version required.");
        var deal = await db.Deals.SingleOrDefaultAsync(deal => deal.WorkspaceId == workspaceId && deal.Id == id, ct) ?? throw NoDeal();
        if (deal.Version != version) throw new AppError(409, "stale_version", "Deal has changed.");
        if (deal.ClosedAt != null) throw new AppError(409, "deal_closed", "Closed deals are read-only.");
        return deal;
    }

    private async Task RequireContactAsync(Guid workspaceId, Guid id, CancellationToken ct)
    {
        if (!await db.Contacts.AnyAsync(contact => contact.WorkspaceId == workspaceId && contact.Id == id, ct))
            throw new AppError(404, "no_contact", "Contact unavailable.");
    }

    private async Task<string?> AssigneeAsync(Guid workspaceId, string? assigneeId, CancellationToken ct)
    {
        if (assigneeId is not null && !await db.Memberships.AnyAsync(member =>
            member.WorkspaceId == workspaceId && member.UserId == assigneeId && member.Active, ct))
            throw new AppError(404, "no_assignee", "Assignee unavailable.");
        return assigneeId;
    }

    private async Task RequireResolvedRepliesAsync(Guid workspaceId, Guid dealId, DateTimeOffset now, CancellationToken ct)
    {
        var cutoff = now - ReplyDelivery.PendingTimeout;
        var replies = db.Messages.Where(message =>
            message.WorkspaceId == workspaceId && message.DealId == dealId && message.Direction == "outbound");
        if (await replies.AnyAsync(message => message.State == "pending" && message.CreatedAt > cutoff, ct))
            throw new AppError(409, "reply_pending", "A reply is still pending.");
        if (await replies.AnyAsync(message => message.State == "pending" ||
            (message.State == "unknown" && message.AcknowledgedAt == null), ct))
            throw new AppError(409, "reply_unknown", "Acknowledge the reply with unknown delivery before closing the deal.");
    }

    private static string CleanTitle(string? title)
    {
        title = title?.Trim();
        if (string.IsNullOrEmpty(title) || title.Length > 200 || title.Contains('\0'))
            throw new AppError(400, "invalid_title", "Enter a title of 1–200 characters.");
        return title;
    }

    private static decimal? ParseValue(string? value)
    {
        if (value is null) return null;
        if (!Regex.IsMatch(value, @"\A[0-9]+(?:\.[0-9]{1,2})?\z", RegexOptions.NonBacktracking) ||
            !decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var parsed) ||
            parsed > 9999999999999999.99m)
            throw new AppError(400, "invalid_value", "Enter a UZS amount from 0 to 9999999999999999.99 with at most two fractional digits.");
        return parsed;
    }

    internal static string? FormatValue(decimal? value) => value?.ToString("F2", CultureInfo.InvariantCulture);
    private static AppError NoDeal() => new(404, "no_deal", "Deal unavailable.");
    private static AppError NoStage() => new(404, "no_stage", "Stage unavailable.");

    private sealed class DealContact
    {
        public required Deal Deal { get; init; }
        public required Contact Contact { get; init; }
    }
}
