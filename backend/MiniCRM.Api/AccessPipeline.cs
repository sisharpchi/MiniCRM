using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MiniCRM.Application.Abstractions;
using MiniCRM.Application.Features.Auth;
using MiniCRM.Infrastructure.Data;
using MiniCRM.Infrastructure.Identity;

namespace MiniCRM.Api;

public static class AccessPipeline
{
    public static void AddAccess(this IServiceCollection services)
    {
        services.AddIdentity<Account, IdentityRole>(options =>
        {
            options.Password.RequiredLength = 12;
            options.Password.RequireDigit = options.Password.RequireLowercase =
                options.Password.RequireUppercase = options.Password.RequireNonAlphanumeric = false;
            options.User.RequireUniqueEmail = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        }).AddEntityFrameworkStores<AppDbContext>();
        services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);
        services.ConfigureApplicationCookie(o =>
        {
            o.Cookie.Name = "__Host-minicrm";
            o.Cookie.Path = "/";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Lax;
            o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            o.ExpireTimeSpan = TimeSpan.FromMinutes(30);
            o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
            o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
        });
        services.AddAuthorization();
        services.AddAntiforgery(o =>
        {
            o.HeaderName = "X-CSRF-TOKEN";
            o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        });
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = 429;
            o.AddPolicy("access", ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.Connection.RemoteIpAddress?.ToString() ?? "local",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) }));
            o.OnRejected = (c, _) =>
            {
                c.HttpContext.Response.Headers.RetryAfter = "60";
                return ValueTask.CompletedTask;
            };
        });
        services.ConfigureHttpJsonOptions(o => o.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow);
        services.AddScoped<IAccounts, Accounts>();
        services.AddScoped<Authentication>();
        services.AddScoped<IWorkspaceAccess, WorkspaceAccess>();
        services.AddScoped<IMemberDirectory, WorkspaceAccess>();
    }

    public static void UseAccess(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
                context.Response.Headers.CacheControl = "no-store";
            try { await next(); }
            catch (AppError ex) { await Problem(context, ex.Status, ex.Code, ex.Message); }
            catch (DbUpdateConcurrencyException) { await Problem(context, 409, "stale_version", "Record changed."); }
            catch (BadHttpRequestException ex) { await Problem(context, ex.StatusCode, "bad_request", "Invalid request."); }
            catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested) { throw; }
            catch (Exception ex) when (!context.Response.HasStarted)
            {
                app.Logger.LogError("Request {Trace} failed with {Type}", context.TraceIdentifier, ex.GetType().Name);
                await Problem(context, 500, "internal_error", "Request failed.");
            }
        });
        app.UseStatusCodePages(c => Problem(c.HttpContext, c.HttpContext.Response.StatusCode, "request_failed", "Request failed."));
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();
        app.Use(async (ctx, next) =>
        {
            var req = ctx.Request;
            if (req.Path.StartsWithSegments("/api") && !HttpMethods.IsGet(req.Method) &&
                !HttpMethods.IsHead(req.Method) && !HttpMethods.IsOptions(req.Method) &&
                !req.Path.StartsWithSegments("/api/telegram/webhook"))
            {
                if (app.Environment.IsProduction() && PilotHosting.HasForeignOrigin(req))
                    throw new AppError(403, "invalid_origin", "Submit this request from the pilot site.");
                if (!req.Headers.ContainsKey("X-CSRF-TOKEN") ||
                    !await ctx.RequestServices.GetRequiredService<IAntiforgery>().IsRequestValidAsync(ctx))
                    throw new AppError(403, "invalid_csrf", "Refresh your session.");
            }
            await next();
        });
    }

    private static Task Problem(HttpContext ctx, int status, string code, string title) =>
        Results.Problem(statusCode: status, title: title, extensions: new Dictionary<string, object?>
            { ["code"] = code, ["traceId"] = ctx.TraceIdentifier }).ExecuteAsync(ctx);
}
