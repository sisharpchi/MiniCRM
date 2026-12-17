using System.Data;
using Microsoft.EntityFrameworkCore;
using MiniCRM.Application.Abstractions;

namespace MiniCRM.Application.Features.Sales;

public sealed record DashboardDto(DateTimeOffset AsOf, string Zone, Dictionary<string, int> StageCounts,
    int OpenCount, string OpenValue, int UnquotedCount, int WonCount, string WonValue, int MissingFollowUpCount,
    int OverdueCount, int TodayCount, int UpcomingCount);

public sealed class DashboardService(IAppDbContext db, IWorkspaceAccess access, TimeProvider clock)
{
    public async Task<DashboardDto> ReadAsync(string actor, Guid workspace, string? assignee, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await access.RequireAsync(actor, workspace, ct);
        var zone = await db.Workspaces.Where(w => w.Id == workspace).Select(w => w.Zone).SingleAsync(ct);
        var window = FollowUpWindow.For(clock.GetUtcNow(), zone);
        var stages = await db.Stages.Where(s => s.WorkspaceId == workspace).OrderBy(s => s.SortOrder)
            .Select(s => new { s.Id, s.Key, s.Outcome }).ToListAsync(ct);
        var pending = FollowUpWindow.Pending(db, workspace);
        var deals = db.Deals.AsNoTracking().Where(d => d.WorkspaceId == workspace);
        var queue = pending;
        if (assignee is not null)
        {
            var id = assignee == "unassigned" ? null : assignee;
            deals = deals.Where(d => d.AssigneeId == id);
            queue = queue.Where(t => t.AssigneeId == id);
        }

        var totals = await deals.GroupBy(d => d.StageId).Select(stage => new
        {
            StageId = stage.Key, Count = stage.Count(), KnownValue = stage.Sum(d => d.Value) ?? 0m,
            Unquoted = stage.Count(d => d.Value == null)
        }).ToDictionaryAsync(row => row.StageId, ct);
        var missing = await deals.CountAsync(d => d.ClosedAt == null && !pending.Any(t => t.DealId == d.Id), ct);
        var due = await queue.GroupBy(_ => 1).Select(group => new
        {
            Overdue = group.Count(t => t.DueAt < window.AsOf),
            Today = group.Count(t => t.DueAt >= window.AsOf && t.DueAt < window.NextMidnight),
            Upcoming = group.Count(t => t.DueAt >= window.NextMidnight && t.DueAt < window.UpcomingEnd)
        }).SingleOrDefaultAsync(ct);
        await tx.CommitAsync(ct);

        var stageCounts = stages.ToDictionary(s => s.Key, s => totals.GetValueOrDefault(s.Id)?.Count ?? 0);
        var open = stages.Where(s => s.Outcome == "open").Select(s => totals.GetValueOrDefault(s.Id)).ToList();
        var won = totals.GetValueOrDefault(stages.Single(s => s.Outcome == "won").Id);
        return new(window.AsOf, zone, stageCounts, open.Sum(t => t?.Count ?? 0),
            DealService.FormatValue(open.Sum(t => t?.KnownValue ?? 0m))!,
            open.Sum(t => t?.Unquoted ?? 0), won?.Count ?? 0, DealService.FormatValue(won?.KnownValue ?? 0m)!,
            missing, due?.Overdue ?? 0, due?.Today ?? 0, due?.Upcoming ?? 0);
    }
}
