using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using MiniCRM.Application.Features.Telegram;

namespace MiniCRM.Infrastructure.Telegram;

public sealed class TelegramProtection(IDataProtectionProvider provider) : ITelegramProtection
{
    private readonly IDataProtector previews = provider.CreateProtector("MiniCRM.Telegram.Preview.v1");

    public string ProtectToken(Guid workspaceId, string token) => TokenProtector(workspaceId).Protect(token);

    public string? ReadToken(Guid workspaceId, string protectedToken)
    {
        try { return TokenProtector(workspaceId).Unprotect(protectedToken); }
        catch (CryptographicException) { return null; }
    }

    public string ProtectPreview(ReplyReview review) => previews.Protect(JsonSerializer.Serialize(review));

    public ReplyReview? ReadPreview(string proof)
    {
        try { return JsonSerializer.Deserialize<ReplyReview>(previews.Unprotect(proof)); }
        catch (Exception ex) when (ex is CryptographicException or JsonException) { return null; }
    }

    private IDataProtector TokenProtector(Guid workspaceId) =>
        provider.CreateProtector("MiniCRM.Telegram.Token.v1", workspaceId.ToString());
}
