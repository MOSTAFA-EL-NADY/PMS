using Microsoft.Extensions.FileProviders;
using PMS.SharedKernel.Settings;

namespace PMS.Api.Desktop;

/// <summary>
/// The desktop edition serves the Angular app itself, from the same origin as the API (so no CORS and
/// no addresses to configure). Media stays behind <c>MediaController</c>; this serves only the app's
/// own files, with a strict Content-Security-Policy: nothing loads from outside the PC.
/// </summary>
public static class DesktopWeb
{
    /// <summary>Scripts and fonts only from this PC; inline styles are Angular's own component styles.</summary>
    public const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; " +
        "font-src 'self' data:; connect-src 'self'; object-src 'none'; base-uri 'self'; frame-ancestors 'none'; form-action 'self'";

    private static readonly string[] ApiPrefixes = ["/api", "/" + StoredMedia.UrlPrefix, "/health"];

    public static IApplicationBuilder UseDesktopWeb(this WebApplication app, DesktopSettings settings)
    {
        var root = settings.ResolveWebRoot();
        if (!Directory.Exists(root))
        {
            app.Logger.LogWarning("The desktop app's files are missing ({WebRoot}): only the API answers", root);
            return app;
        }

        app.Use(async (context, next) =>
        {
            if (!IsApi(context.Request.Path))
            {
                var headers = context.Response.Headers;
                headers.ContentSecurityPolicy = ContentSecurityPolicy;
                headers.XContentTypeOptions = "nosniff";
                headers.XFrameOptions = "DENY";
                headers["Referrer-Policy"] = "no-referrer";
            }
            await next();
        });
        app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = new PhysicalFileProvider(root) });
        app.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(root) });
        return app;
    }

    /// <summary>Any other path that isn't the API is a screen of the app: answer index.html.</summary>
    public static void MapDesktopFallback(this WebApplication app, DesktopSettings settings)
    {
        var index = Path.Combine(settings.ResolveWebRoot(), "index.html");
        app.MapFallback(async context =>
        {
            if (IsApi(context.Request.Path) || !File.Exists(index))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
            context.Response.ContentType = "text/html; charset=utf-8";
            context.Response.Headers.CacheControl = "no-cache";
            await context.Response.SendFileAsync(index);
        });
    }

    private static bool IsApi(PathString path)
        => ApiPrefixes.Any(prefix => path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase));
}
