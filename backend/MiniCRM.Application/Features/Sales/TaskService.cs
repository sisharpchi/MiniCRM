using System.Globalization;
using Microsoft.EntityFrameworkCore;
using MiniCRM.Application.Abstractions;
using MiniCRM.Domain;

namespace MiniCRM.Application.Features.Sales;

public sealed record TaskDto(Guid Id, Guid? DealId, string? DealTitle, string Title, DateTimeOffset DueAt,
    string? AssigneeId, string State, int Version, DateTimeOffset CreatedAt, DateTimeOffset? CompletedAt,
    DateTimeOffset? CancelledAt, string? Bucket);

public sealed class TaskService(IAppDbContext db, IWorkspaceAccess access, TimeProvider clock)
{
    public async Task<List<TaskDto>> ListAsync(string actor, Guid workspace, Guid? dealId, string? state,
        string? bucket, string? assignee, int offset, int limit, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspace, ct);
        if (dealId.HasValue &&
            !await db.Deals.AnyAsync(d => d.WorkspaceId == workspace && d.Id == dealId, ct))
            throw MissingDeal();

        var window = await WindowAsync(workspace, ct);
        var rows = db.Tasks.AsNoTracking().Where(t => t.WorkspaceId == workspace);
        if (dealId.HasValue) rows = rows.Where(t => t.DealId == dealId);
        if (assignee is not null)
            rows = assignee == "unassigned" ? rows.Where(t => t.AssigneeId == null) : rows.Where(t => t.AssigneeId == assignee);
        rows = state switch
        {
            null => rows,
            "pending" => rows.Where(t => t.CompletedAt == null && t.CancelledAt == null),
            "completed" => rows.Where(t => t.CompletedAt != null),
            "cancelled" => rows.Where(t => t.CancelledAt != null),
            _ => throw new AppError(400, "invalid_task_state", "Invalid task state.")
        };
        if (bucket is not null)
        {
            rows = rows.Where(t => t.CompletedAt == null && t.CancelledAt == null);
            rows = bucket switch
            {
                "overdue" => rows.Where(t => t.DueAt < window.AsOf),
                "today" => rows.Where(t => t.DueAt >= window.AsOf && t.DueAt < window.NextMidnight),
                "upcoming" => rows.Where(t => t.DueAt >= window.NextMidnight && t.DueAt < window.UpcomingEnd),
                "later" => rows.Where(t => t.DueAt >= window.UpcomingEnd),
                _ => throw new AppError(400, "invalid_task_bucket", "Invalid due bucket.")
            };
        }
        var page = await rows.OrderBy(t => t.DueAt).ThenBy(t => t.Id).Skip(offset).Take(limit + 1)
            .Select(t => new
            {
                Task = t,
                DealTitle = db.Deals.Where(d => d.WorkspaceId == workspace && d.Id == t.DealId)
                    .Select(d => d.Title).FirstOrDefault()
            }).ToListAsync(ct);
        return page.Select(row => Map(row.Task, row.DealTitle, window)).ToList();
    }

    public async Task<TaskDto> GetAsync(string actor, Guid workspace, Guid id, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspace, ct);
        var task = await db.Tasks.AsNoTracking().SingleOrDefaultAsync(t => t.WorkspaceId == workspace && t.Id == id, ct)
            ?? throw MissingTask();
        return Map(task, (await ReadDeal(workspace, task.DealId, ct))?.Title, await WindowAsync(workspace, ct));
    }

    public async Task<TaskDto> CreateAsync(string actor, Guid workspace, string? title, string? dueAt, Guid? dealId,
        string? assignee, bool setAssignee, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspace, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockWorkspaceAsync(workspace, ct);
        await access.RequireAsync(actor, workspace, ct);
        var deal = await ReadDeal(workspace, dealId, ct);
        if (deal?.ClosedAt is not null) throw new AppError(409, "deal_closed", "This deal is closed.");
        var assigneeId = setAssignee ? assignee : actor;
        await CheckAssignee(workspace, assigneeId, ct);
        var window = await WindowAsync(workspace, ct);
        var row = new FollowUpTask
        {
            WorkspaceId = workspace, DealId = dealId, Title = Title(title), AssigneeId = assigneeId,
            DueAt = Due(dueAt), CreatedAt = window.AsOf
        };
        db.Tasks.Add(row);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Map(row, deal?.Title, window);
    }

    public async Task<TaskDto> EditAsync(string actor, Guid workspace, Guid id, int? version, string? title,
        string? dueAt, string? assignee, bool setAssignee, string? state, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspace, ct);
        if (version is null or <= 0) throw new AppError(400, "invalid_version", "Supply the saved version.");
        var editing = title is not null || dueAt is not null || setAssignee;
        if (state is not (null or "completed" or "cancelled") || editing == (state is not null))
            throw new AppError(400, "invalid_task_change", "Supply edits or one terminal state.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockWorkspaceAsync(workspace, ct);
        await access.RequireAsync(actor, workspace, ct);
        var row = await db.Tasks.SingleOrDefaultAsync(t => t.WorkspaceId == workspace && t.Id == id, ct)
            ?? throw MissingTask();
        var deal = await ReadDeal(workspace, row.DealId, ct);
        var window = await WindowAsync(workspace, ct);
        if (state == "completed" && row.CompletedAt is not null)
            return Map(row, deal?.Title, window);
        if (row.Version != version) throw new AppError(409, "stale_version", "Task has changed.");
        if (row.CompletedAt is not null || row.CancelledAt is not null || deal?.ClosedAt is not null)
            throw new AppError(409, "task_closed", "This task is closed.");

        if (title is not null) row.Title = Title(title);
        if (dueAt is not null) row.DueAt = Due(dueAt);
        if (setAssignee)
        {
            await CheckAssignee(workspace, assignee, ct);
            row.AssigneeId = assignee;
        }
        if (state == "completed") row.CompletedAt = window.AsOf;
        if (state == "cancelled") row.CancelledAt = window.AsOf;
        row.Version++;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Map(row, deal?.Title, window);
    }

    private async Task<FollowUpWindow> WindowAsync(Guid workspace, CancellationToken ct)
    {
        var zone = await db.Workspaces.Where(w => w.Id == workspace).Select(w => w.Zone).SingleAsync(ct);
        return FollowUpWindow.For(clock.GetUtcNow(), zone);
    }

    private async Task<Deal?> ReadDeal(Guid workspace, Guid? deal, CancellationToken ct) =>
        deal is null ? null : await db.Deals.AsNoTracking().SingleOrDefaultAsync(d => d.WorkspaceId == workspace && d.Id == deal, ct)
            ?? throw MissingDeal();

    private async Task CheckAssignee(Guid workspace, string? id, CancellationToken ct)
    {
        if (id is not null && !await db.Memberships.AnyAsync(m => m.WorkspaceId == workspace && m.UserId == id && m.Active, ct))
            throw new AppError(404, "no_member", "Assignee unavailable.");
    }

    private static string Title(string? value) => value?.Trim() is { Length: >= 1 and <= 200 } title && !title.Contains('\0')
        ? title : throw new AppError(400, "invalid_title", "Title must contain 1–200 characters.");

    private static DateTimeOffset Due(string? value)
    {
        if (value is { Length: >= 20 and <= 35 } && (value.EndsWith('Z') || value[^6] is '+' or '-') &&
            DateTimeOffset.TryParseExact(value, "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var instant))
            return instant.ToUniversalTime();
        throw new AppError(400, "invalid_due", "Supply an ISO 8601 due time with an explicit offset.");
    }

    private static TaskDto Map(FollowUpTask row, string? dealTitle, FollowUpWindow window)
    {
        var state = row.CompletedAt is not null ? "completed" : row.CancelledAt is not null ? "cancelled" : "pending";
        var bucket = state != "pending" ? null : row.DueAt < window.AsOf ? "overdue" :
            row.DueAt < window.NextMidnight ? "today" : row.DueAt < window.UpcomingEnd ? "upcoming" : "later";
        return new(row.Id, row.DealId, dealTitle, row.Title, row.DueAt, row.AssigneeId, state, row.Version, row.CreatedAt,
            row.CompletedAt, row.CancelledAt, bucket);
    }

    private static AppError MissingTask() => new(404, "task_not_found", "Task unavailable.");
    private static AppError MissingDeal() => new(404, "deal_not_found", "Deal unavailable.");
}
