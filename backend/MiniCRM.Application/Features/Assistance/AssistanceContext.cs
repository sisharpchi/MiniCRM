using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using MiniCRM.Application.Abstractions;

namespace MiniCRM.Application.Features.Assistance;

internal static partial class AssistanceContext
{
    private const int ContextLimit = 6_000;
    private sealed record Source(Guid Id, string Category, string Text, DateTimeOffset CreatedAt);
    internal sealed record Selection(AssistancePrompt Prompt, IReadOnlyList<Guid> SourceIds);

    internal static async Task<Selection> SelectAsync(IAppDbContext db, Guid workspaceId, Guid id,
        AssistanceKind kind, string language, string? instruction, CancellationToken ct)
    {
        var deals = db.Deals.AsNoTracking().Where(deal => deal.WorkspaceId == workspaceId);
        var contactId = id;
        if (kind == AssistanceKind.Draft)
        {
            contactId = await deals.Where(deal => deal.Id == id).Select(deal => (Guid?)deal.ContactId).SingleOrDefaultAsync(ct)
                ?? throw new AppError(404, "no_deal", "Deal unavailable.");
            deals = deals.Where(deal => deal.Id == id);
        }
        else
        {
            deals = deals.Where(deal => deal.ContactId == id);
        }

        var contactName = await db.Contacts.AsNoTracking()
            .Where(contact => contact.WorkspaceId == workspaceId && contact.Id == contactId)
            .Select(contact => contact.Name).SingleOrDefaultAsync(ct)
            ?? throw new AppError(404, "no_contact", "Contact unavailable.");
        var messages = await db.Messages.AsNoTracking()
            .Where(message => message.WorkspaceId == workspaceId &&
                (message.State == "received" || message.State == "accepted") &&
                deals.Any(deal => deal.Id == message.DealId))
            .OrderByDescending(message => message.CreatedAt).ThenBy(message => message.Id).Take(10)
            .Select(message => new Source(message.Id, message.Direction == "inbound" ? "customer message" : "sent reply",
                message.Body, message.CreatedAt)).ToListAsync(ct);
        // Contact notes have no deal link and may describe another opportunity.
        if (kind == AssistanceKind.Summary)
        {
            var notes = await db.Notes.AsNoTracking().Where(note => note.WorkspaceId == workspaceId && note.ContactId == contactId)
                .OrderByDescending(note => note.CreatedAt).ThenBy(note => note.Id).Take(5)
                .Select(note => new Source(note.Id, "internal note", note.Text, note.CreatedAt)).ToListAsync(ct);
            messages.AddRange(notes);
        }

        var excerpts = new List<AssistanceExcerpt>();
        var sourceIds = new List<Guid>();
        var remaining = ContextLimit;
        foreach (var source in messages.OrderByDescending(source => source.CreatedAt).ThenBy(source => source.Id))
        {
            if (remaining == 0) break;
            var safe = Clean(source.Text, contactName);
            if (string.IsNullOrEmpty(safe)) continue;
            var length = Math.Min(safe.Length, remaining);
            if (char.IsHighSurrogate(safe[length - 1])) length--;
            if (length == 0) break;
            excerpts.Add(new(source.Category, safe[..length]));
            sourceIds.Add(source.Id);
            remaining -= length;
        }
        if (excerpts.Count == 0)
            throw new AppError(409, "ai_no_context", "There is no suitable context for assistance.");
        excerpts.Reverse();
        sourceIds.Reverse();
        return new(new(kind, language, instruction is null ? null : Clean(instruction, contactName), excerpts), sourceIds);
    }

    private static string? Clean(string text, string contactName)
    {
        if (SensitiveMaterial().IsMatch(text)) return null;
        text = ElectronicIdentifiers().Replace(text, "[removed]");
        text = PhoneNumbers().Replace(text, "[removed]");
        text = ContactName(text, contactName).Trim();
        return text.Length == 0 || text == "[removed]" ? null : text;
    }

    private static string ContactName(string text, string name) => Regex.Replace(text,
        @"(?<![\p{L}\p{N}])" + Regex.Escape(name) + @"(?![\p{L}\p{N}])", "[name]",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    [GeneratedRegex(@"\b(?:password|passcode|api[ -]?key|card number|passport|parol|pasport|karta raqami|пароль|паспорт|номер карты)\b\s*(?:[:=]|№)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SensitiveMaterial();

    [GeneratedRegex(@"\b(?:https?://|www\.)\S+|\b[\w.%+\-]+@[\w.\-]+\.\p{L}{2,}\b|(?<!\w)@[\w_]{3,}|\b[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ElectronicIdentifiers();

    [GeneratedRegex(@"(?<![\p{L}\d])(?:\+?[\d(])[\d ().\-]{5,}\d(?![\p{L}\d])", RegexOptions.CultureInvariant)]
    private static partial Regex PhoneNumbers();
}
