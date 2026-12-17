using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MiniCRM.Application.Abstractions;
using MiniCRM.Application.Features.Workspaces;
using MiniCRM.Domain;

namespace MiniCRM.Application.Features.Assistance;

public sealed record AssistanceSuggestion(string Text, IReadOnlyList<Guid> SourceIds);

public sealed class AssistanceLimit(string code, string title, TimeSpan retryAfter) : Exception(title)
{
    public string Code { get; } = code;
    public int RetryAfterSeconds { get; } = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
}

public sealed class AssistanceService(IAppDbContext db, IWorkspaceAccess access, IAssistanceProvider provider,
    TimeProvider clock, ILogger<AssistanceService> logger)
{
    public async Task<SettingsDto> SetEnabledAsync(string actor, Guid workspaceId, bool? enabled, int? version, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspaceId, ct, owner: true);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.LockWorkspaceAsync(workspaceId, ct);
        await access.RequireAsync(actor, workspaceId, ct, owner: true);
        if (version is null or < 1) throw new AppError(400, "invalid_version", "Version required.");
        if (enabled is null) throw new AppError(400, "invalid_ai_input", "Select whether assistance is enabled.");
        var workspace = await db.Workspaces.SingleAsync(workspace => workspace.Id == workspaceId, ct);
        if (workspace.Version != version) throw new AppError(409, "stale_version", "Settings have changed.");
        if (enabled.Value && !provider.Available) throw Unavailable();
        if (workspace.AiEnabled != enabled.Value)
        {
            workspace.AiEnabled = enabled.Value;
            workspace.Version++;
            await db.SaveChangesAsync(ct);
        }
        await transaction.CommitAsync(ct);
        return new(workspace.Name, workspace.Zone, workspace.Currency, workspace.AiEnabled, workspace.Version);
    }

    public async Task<AssistanceSuggestion> SuggestAsync(string actor, Guid workspaceId, Guid? id,
        AssistanceKind kind, string? language, string? instruction, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspaceId, ct);
        var selection = await ReserveAsync(actor, workspaceId, id, kind, language, instruction, ct);
        await access.RequireAsync(actor, workspaceId, ct);
        await RequireEnabledAsync(workspaceId, ct);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(12));
        var start = clock.GetTimestamp();
        ProviderSuggestion answer;
        try
        {
            answer = await provider.SuggestAsync(selection.Context.Prompt, deadline.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            LogOutcome("timeout", start);
            throw new AppError(503, "ai_timeout", "Assistance timed out. You can continue manually.");
        }
        catch (HttpRequestException)
        {
            LogOutcome("unavailable", start);
            throw Unavailable();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            LogOutcome("cancelled", start);
            throw;
        }

        var latency = clock.GetElapsedTime(start).TotalMilliseconds;
        await RecordUsageAsync(workspaceId, selection.Day, answer);
        if (answer.Refused)
        {
            logger.LogInformation("Assistance {Outcome} after {Milliseconds} ms", "refused", latency);
            throw new AppError(503, "ai_refused", "Assistance did not return a suggestion. You can continue manually.");
        }
        var text = answer.Text?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > 4_096 || text.Contains('\0'))
        {
            logger.LogInformation("Assistance {Outcome} after {Milliseconds} ms", "invalid_output", latency);
            throw Unavailable();
        }

        await access.RequireAsync(actor, workspaceId, ct);
        await RequireEnabledAsync(workspaceId, ct);
        logger.LogInformation("Assistance {Outcome} after {Milliseconds} ms", "completed", latency);
        return new(text, selection.Context.SourceIds);
    }

    private async Task<(AssistanceContext.Selection Context, DateOnly Day)> ReserveAsync(string actor, Guid workspaceId,
        Guid? id, AssistanceKind kind, string? language, string? instruction, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.LockWorkspaceAsync(workspaceId, ct);
        await access.RequireAsync(actor, workspaceId, ct);
        await RequireEnabledAsync(workspaceId, ct);
        instruction = instruction?.Trim();
        if (id is null || language is not ("uz" or "ru" or "en") ||
            instruction is { Length: > 500 } || instruction?.Contains('\0') == true)
            throw new AppError(400, "invalid_ai_input", "Choose a record and a supported language. Instructions may contain up to 500 characters.");

        var context = await AssistanceContext.SelectAsync(db, workspaceId, id.Value, kind, language, instruction, ct);
        var now = clock.GetUtcNow();
        var day = DateOnly.FromDateTime(now.UtcDateTime);
        var cutoff = now.AddMinutes(-1);
        var usage = await db.AiUsages.SingleOrDefaultAsync(row => row.WorkspaceId == workspaceId && row.Day == day, ct);
        if (usage?.Reserved >= 50)
        {
            var midnight = new DateTimeOffset(day.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
            throw new AssistanceLimit("ai_daily_limit", "The workspace has reached its daily assistance limit.", midnight - now);
        }
        var calls = db.AiCallReservations.Where(row => row.WorkspaceId == workspaceId);
        var recent = await calls.Where(row => row.UserId == actor && row.ReservedAt > cutoff)
            .OrderBy(row => row.ReservedAt).Select(row => row.ReservedAt).Take(5).ToListAsync(ct);
        if (recent.Count == 5)
            throw new AssistanceLimit("ai_rate_limit", "Too many assistance requests. Try again shortly.", recent[0] - cutoff);

        await calls.Where(row => row.ReservedAt <= cutoff).ExecuteDeleteAsync(ct);
        db.AiCallReservations.Add(new AiCallReservation { WorkspaceId = workspaceId, UserId = actor, ReservedAt = now });
        if (usage is null)
        {
            usage = new AiUsage { WorkspaceId = workspaceId, Day = day, CreatedAt = now };
            db.AiUsages.Add(usage);
        }
        usage.Reserved++;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return (context, day);
    }

    private async Task RequireEnabledAsync(Guid workspaceId, CancellationToken ct)
    {
        if (!await db.Workspaces.AnyAsync(workspace => workspace.Id == workspaceId && workspace.AiEnabled, ct))
            throw new AppError(403, "ai_disabled", "Assistance is disabled in this workspace.");
        if (!provider.Available) throw Unavailable();
    }

    private async Task RecordUsageAsync(Guid workspaceId, DateOnly day, ProviderSuggestion answer)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        try
        {
            var input = Math.Max(0, answer.InputTokens);
            var output = Math.Max(0, answer.OutputTokens);
            await db.AiUsages.Where(row => row.WorkspaceId == workspaceId && row.Day == day)
                .ExecuteUpdateAsync(update => update.SetProperty(row => row.InputTokens, row => row.InputTokens + input)
                    .SetProperty(row => row.OutputTokens, row => row.OutputTokens + output), deadline.Token);
        }
        catch (Exception error) when (error is DbException or OperationCanceledException)
        {
            logger.LogWarning("Assistance token counts could not be updated");
        }
    }

    private void LogOutcome(string outcome, long start) =>
        logger.LogInformation("Assistance {Outcome} after {Milliseconds} ms", outcome, clock.GetElapsedTime(start).TotalMilliseconds);

    private static AppError Unavailable() => new(503, "ai_unavailable", "Assistance is unavailable. You can continue manually.");
}
