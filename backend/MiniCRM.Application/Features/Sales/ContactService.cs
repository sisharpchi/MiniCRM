using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using MiniCRM.Application.Abstractions;
using MiniCRM.Domain;

namespace MiniCRM.Application.Features.Sales;

public sealed record ContactDto(Guid Id, string Name, string? Phone, string? Email, int Version, bool MatchWarning);
public sealed record NoteDto(Guid Id, string Text, string AuthorId, DateTimeOffset CreatedAt);

public sealed class ContactService(IAppDbContext db, IWorkspaceAccess access, TimeProvider clock)
{
    public async Task<List<ContactDto>> ListAsync(string actor, Guid workspaceId, string? q,
        int offset, int limit, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspaceId, ct);
        var query = db.Contacts.AsNoTracking().Where(c => c.WorkspaceId == workspaceId);
        if (Optional(q, 254) is { } term)
        {
            var lower = term.ToLowerInvariant();
            var digits = Digits(term);
            query = query.Where(c => EF.Property<string>(c, "NormalizedName").Contains(lower)
                || (c.Email != null && c.Email.ToLower().Contains(lower))
                || (digits != null && c.PhoneDigits != null && c.PhoneDigits.Contains(digits)));
        }
        return await query.OrderBy(c => EF.Property<string>(c, "NormalizedName")).ThenBy(c => c.Id)
            .Skip(offset).Take(limit + 1)
            .Select(c => new ContactDto(c.Id, c.Name, c.Phone, c.Email, c.Version, false)).ToListAsync(ct);
    }

    public async Task<ContactDto> GetAsync(string actor, Guid workspaceId, Guid id, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspaceId, ct);
        return await db.Contacts.AsNoTracking().Where(c => c.WorkspaceId == workspaceId && c.Id == id)
            .Select(c => new ContactDto(c.Id, c.Name, c.Phone, c.Email, c.Version, false))
            .SingleOrDefaultAsync(ct) ?? throw Missing();
    }

    public async Task<ContactDto> SaveAsync(string actor, Guid workspaceId, Guid? id,
        string? name, string? phone, string? email, int? version, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockWorkspaceAsync(workspaceId, ct);
        await access.RequireAsync(actor, workspaceId, ct);
        var label = Optional(name, 200) ?? throw Invalid();
        phone = Optional(phone, 50);
        email = Optional(email, 254);
        if (email != null && (!MailAddress.TryCreate(email, out var address) || address.Address != email))
            throw Invalid();

        var now = clock.GetUtcNow();
        Contact contact;
        if (id.HasValue)
        {
            contact = await CurrentAsync(workspaceId, id.Value, version, ct);
            contact.Name = label;
            contact.Version++;
        }
        else
        {
            contact = new Contact { WorkspaceId = workspaceId, Name = label, CreatedAt = now };
            db.Contacts.Add(contact);
        }
        contact.Phone = phone;
        contact.PhoneDigits = Digits(phone);
        contact.Email = email;
        contact.UpdatedAt = now;
        var lower = email?.ToLowerInvariant();
        var warning = (contact.PhoneDigits != null || email != null) && await db.Contacts.AnyAsync(c =>
            c.WorkspaceId == workspaceId && c.Id != contact.Id &&
            ((contact.PhoneDigits != null && c.PhoneDigits == contact.PhoneDigits) ||
             (lower != null && c.Email != null && c.Email.ToLower() == lower)), ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(contact.Id, contact.Name, contact.Phone, contact.Email, contact.Version, warning);
    }

    public async Task DeleteAsync(string actor, Guid workspaceId, Guid id, int version, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockWorkspaceAsync(workspaceId, ct);
        await access.RequireAsync(actor, workspaceId, ct);
        var contact = await CurrentAsync(workspaceId, id, version, ct);
        if (await db.Deals.AnyAsync(d => d.WorkspaceId == workspaceId && d.ContactId == id, ct) ||
            await db.Notes.AnyAsync(n => n.WorkspaceId == workspaceId && n.ContactId == id, ct) ||
            await db.Chats.AnyAsync(c => c.WorkspaceId == workspaceId && c.ContactId == id, ct))
            throw new AppError(409, "contact_in_use", "Contact has linked history.");
        db.Contacts.Remove(contact);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<List<NoteDto>> NotesAsync(string actor, Guid workspaceId, Guid id,
        int offset, int limit, CancellationToken ct)
    {
        await RequireContactAsync(actor, workspaceId, id, ct);
        return await db.Notes.AsNoTracking().Where(n => n.WorkspaceId == workspaceId && n.ContactId == id)
            .OrderByDescending(n => n.CreatedAt).ThenBy(n => n.Id).Skip(offset).Take(limit + 1)
            .Select(n => new NoteDto(n.Id, n.Text, n.AuthorId, n.CreatedAt)).ToListAsync(ct);
    }

    public async Task<NoteDto> AddNoteAsync(string actor, Guid workspaceId, Guid id, string? text, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockWorkspaceAsync(workspaceId, ct);
        await RequireContactAsync(actor, workspaceId, id, ct);
        var note = new Note
        {
            WorkspaceId = workspaceId, ContactId = id, AuthorId = actor,
            Text = Optional(text, 4000) ?? throw Invalid(), CreatedAt = clock.GetUtcNow()
        };
        db.Notes.Add(note);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(note.Id, note.Text, note.AuthorId, note.CreatedAt);
    }

    private async Task RequireContactAsync(string actor, Guid workspaceId, Guid id, CancellationToken ct)
    {
        await access.RequireAsync(actor, workspaceId, ct);
        if (!await db.Contacts.AnyAsync(c => c.WorkspaceId == workspaceId && c.Id == id, ct)) throw Missing();
    }

    private async Task<Contact> CurrentAsync(Guid workspaceId, Guid id, int? version, CancellationToken ct)
    {
        if (version is null or < 1) throw new AppError(400, "invalid_version", "Version required.");
        var contact = await db.Contacts.SingleOrDefaultAsync(c => c.WorkspaceId == workspaceId && c.Id == id, ct)
            ?? throw Missing();
        if (contact.Version != version) throw new AppError(409, "stale_version", "Contact has changed.");
        return contact;
    }

    private static string? Digits(string? phone) =>
        phone is null ? null : Optional(new string(phone.Where(char.IsAsciiDigit).ToArray()), 254);

    private static string? Optional(string? value, int limit)
    {
        value = value?.Trim();
        if (string.IsNullOrEmpty(value)) return null;
        if (value.Length > limit || value.Contains('\0')) throw Invalid();
        return value;
    }

    private static AppError Invalid() => new(400, "invalid_contact", "Check contact or note fields.");
    private static AppError Missing() => new(404, "no_contact", "Contact unavailable.");
}
