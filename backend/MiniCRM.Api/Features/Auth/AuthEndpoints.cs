using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using MiniCRM.Application.Features.Auth;

namespace MiniCRM.Api.Features.Auth;

public static class AuthEndpoints
{
    public static void MapAuth(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth");
        auth.MapGet("/csrf", (HttpContext context, IAntiforgery csrf) =>
            Results.Ok(new { token = csrf.GetAndStoreTokens(context).RequestToken }));
        auth.MapPost("/register", async (Register request, Authentication auth) =>
            Results.Json(new { userId = await auth.RegisterAsync(request) }, statusCode: 201))
            .RequireRateLimiting("access");
        auth.MapPost("/login", (Login request, Authentication auth) =>
            auth.LoginAsync(request)).RequireRateLimiting("access");
        auth.MapGet("/me", (ClaimsPrincipal user, Authentication auth) =>
            auth.ProfileAsync(user.FindFirstValue(ClaimTypes.NameIdentifier)!)).RequireAuthorization();
        auth.MapPost("/logout", async (ClaimsPrincipal user, Authentication auth) =>
        {
            await auth.SignOutAsync(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
            return Results.NoContent();
        }).RequireAuthorization();
    }
}
