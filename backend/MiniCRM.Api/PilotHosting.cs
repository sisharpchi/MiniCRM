using System.Data.Common;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using MiniCRM.Application.Abstractions;

namespace MiniCRM.Api;

internal static class PilotHosting
{
    private const string ContentPolicy =
        "default-src 'self'; object-src 'none'; base-uri 'none'; frame-ancestors 'none'; form-action 'self'";

    internal static void ConfigurePilotFiles(this WebApplicationBuilder builder)
    {
        builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 128 * 1024);
        var configDirectory = builder.Configuration["MINI_CRM_CONFIG_DIRECTORY"];
        if (!string.IsNullOrWhiteSpace(configDirectory))
            builder.Configuration.AddKeyPerFile(configDirectory, optional: false);

        var keyDirectory = builder.Configuration["DataProtection:KeyDirectory"];
        if (string.IsNullOrWhiteSpace(keyDirectory))
        {
            if (!string.IsNullOrWhiteSpace(configDirectory))
                throw new InvalidOperationException("Configure persistent Data Protection keys.");
            return;
        }

        var certificatePath = builder.Configuration["DataProtection:CertificatePath"];
        var certificatePassword = builder.Configuration["DataProtection:CertificatePassword"];
        if (string.IsNullOrWhiteSpace(certificatePath) || string.IsNullOrEmpty(certificatePassword))
            throw new InvalidOperationException("Configure the Data Protection wrapping certificate and password.");
        var certificate = X509CertificateLoader.LoadPkcs12FromFile(certificatePath, certificatePassword,
            X509KeyStorageFlags.EphemeralKeySet);
        var protection = builder.Services.AddDataProtection()
            .SetApplicationName("MiniCRM")
            .PersistKeysToFileSystem(new DirectoryInfo(keyDirectory))
            .ProtectKeysWithCertificate(certificate);

        var previousPath = builder.Configuration["DataProtection:PreviousCertificatePath"];
        if (!string.IsNullOrWhiteSpace(previousPath))
        {
            var previous = X509CertificateLoader.LoadPkcs12FromFile(previousPath,
                builder.Configuration["DataProtection:PreviousCertificatePassword"],
                X509KeyStorageFlags.EphemeralKeySet);
            protection.UnprotectKeysWithAnyCertificate(certificate, previous);
        }
    }

    internal static void UsePilotHosting(this WebApplication app)
    {
        if (app.Environment.IsProduction()) app.UseHsts();
        app.Use(async (context, next) =>
        {
            context.Response.Headers.ContentSecurityPolicy = ContentPolicy;
            context.Response.Headers.XContentTypeOptions = "nosniff";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";
            await next();
        });
        var index = app.Environment.WebRootFileProvider.GetFileInfo("index.html");
        if (index.Exists)
        {
            using var reader = new StreamReader(index.CreateReadStream());
            var template = reader.ReadToEnd();
            app.UseWhen(context => context.Request.Path.StartsWithSegments("/assets"), assets => assets.UseStaticFiles());
            app.MapMethods("/index.html", ["GET", "HEAD"], WriteIndex);
            app.MapFallback(WriteIndex);

            async Task WriteIndex(HttpContext context)
            {
                if (context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/health") ||
                    (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method)))
                {
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                    return;
                }
                var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(18));
                context.Response.Headers.ContentSecurityPolicy = $"{ContentPolicy}; style-src 'self' 'nonce-{nonce}'";
                context.Response.ContentType = "text/html; charset=utf-8";
                context.Response.Headers.CacheControl = "no-store";
                if (HttpMethods.IsGet(context.Request.Method))
                    await context.Response.WriteAsync(template.Replace("__MINICRM_STYLE_NONCE__", nonce, StringComparison.Ordinal),
                        context.RequestAborted);
            }
        }
    }

    internal static bool HasForeignOrigin(HttpRequest request)
    {
        var origin = request.Headers.Origin;
        if (origin.Count == 0) return false;
        return origin.Count != 1 ||
            !Uri.TryCreate(origin[0], UriKind.Absolute, out var parsed) ||
            !Uri.TryCreate($"{request.Scheme}://{request.Host}", UriKind.Absolute, out var target) ||
            parsed.Scheme != target.Scheme || parsed.Port != target.Port || parsed.IdnHost != target.IdnHost ||
            parsed.AbsolutePath != "/" || parsed.Query.Length != 0 || parsed.Fragment.Length != 0 ||
            parsed.UserInfo.Length != 0;
    }

    internal static void MapHealth(this WebApplication app)
    {
        app.MapGet("/health/live", () => Results.Ok());
        app.MapGet("/health/ready", async (IAppDbContext db, CancellationToken requestAborted) =>
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(requestAborted);
            timeout.CancelAfter(TimeSpan.FromSeconds(2));
            try
            {
                return await db.Database.CanConnectAsync(timeout.Token) &&
                    !(await db.Database.GetPendingMigrationsAsync(timeout.Token)).Any()
                    ? Results.Ok() : Results.StatusCode(503);
            }
            catch (DbException) { return Results.StatusCode(503); }
            catch (OperationCanceledException) when (!requestAborted.IsCancellationRequested) { return Results.StatusCode(503); }
        });
    }
}
