using Microsoft.EntityFrameworkCore;
using MiniCRM.Application.Abstractions;
using MiniCRM.Domain;

namespace MiniCRM.Application.Features.Sales;

internal readonly record struct FollowUpWindow(DateTimeOffset AsOf, DateTimeOffset NextMidnight, DateTimeOffset UpcomingEnd)
{
    internal static FollowUpWindow For(DateTimeOffset asOf, string zone)
    {
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(zone);
        var tomorrow = TimeZoneInfo.ConvertTime(asOf, timeZone).Date.AddDays(1);
        return new(asOf, TimeZoneInfo.ConvertTimeToUtc(tomorrow, timeZone),
            TimeZoneInfo.ConvertTimeToUtc(tomorrow.AddDays(7), timeZone));
    }

    internal static IQueryable<FollowUpTask> Pending(IAppDbContext db, Guid workspaceId) =>
        db.Tasks.AsNoTracking().Where(task =>
            task.WorkspaceId == workspaceId && task.CompletedAt == null && task.CancelledAt == null);
}
