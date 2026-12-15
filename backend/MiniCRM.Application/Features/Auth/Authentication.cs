using System.ComponentModel.DataAnnotations;
using MiniCRM.Application.Abstractions;

namespace MiniCRM.Application.Features.Auth;

public record Register(string Email, string Password, string DisplayName);
public record Login(string Email, string Password);

public sealed class Authentication(IAccounts accounts)
{
    public Task<string> RegisterAsync(Register input)
    {
        if (string.IsNullOrWhiteSpace(input.DisplayName) || input.DisplayName.Trim().Length > 100 ||
            string.IsNullOrWhiteSpace(input.Password) || input.Password.Length is < 12 or > 256)
            throw new AppError(400, "invalid_registration", "Check your display name and password.");
        return accounts.RegisterAsync(Email(input.Email), input.Password, input.DisplayName.Trim());
    }

    public Task<SessionDto> LoginAsync(Login input)
    {
        if (string.IsNullOrEmpty(input.Password) || input.Password.Length > 256)
            throw new AppError(401, "invalid_credentials", "Sign in failed.");
        return accounts.LoginAsync(Email(input.Email), input.Password);
    }

    public Task<SessionDto> ProfileAsync(string id) => accounts.ProfileAsync(id);
    public Task SignOutAsync(string id) => accounts.SignOutAsync(id);

    private static string Email(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > 254 ||
            !new EmailAddressAttribute().IsValid(value.Trim()))
            throw new AppError(400, "invalid_email", "Check your email address.");
        return value.Trim();
    }
}
