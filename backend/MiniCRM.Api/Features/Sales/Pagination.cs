using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using MiniCRM.Application.Abstractions;

namespace MiniCRM.Api.Features.Sales;

internal sealed record Pagination(IDataProtector Protector, int Offset, int Limit)
{
    public static Pagination Read(IDataProtectionProvider keys, Guid workspaceId, string scope, string? cursor, int? limit)
    {
        if (limit is < 1 or > 100) throw new AppError(400, "invalid_limit", "Limit must be between 1 and 100.");
        var protector = keys.CreateProtector("MiniCRM.Page.v1", workspaceId.ToString(), scope);
        if (cursor is null) return new(protector, 0, limit ?? 25);
        try
        {
            if (cursor.Length <= 1024 &&
                int.TryParse(protector.Unprotect(cursor), NumberStyles.None, CultureInfo.InvariantCulture, out var offset)
                && offset <= int.MaxValue - 100)
                return new(protector, offset, limit ?? 25);
        }
        catch (CryptographicException)
        {
            // Invalid proofs and cursors from another workspace or filter share the same response.
        }
        throw new AppError(400, "invalid_cursor", "Invalid page cursor.");
    }

    public string? Next(bool more) => more
        ? Protector.Protect((Offset + Limit).ToString(CultureInfo.InvariantCulture)) : null;

    public IResult Result<T>(List<T> rows) =>
        Results.Ok(new { items = rows.Take(Limit), nextCursor = Next(rows.Count > Limit) });
}
