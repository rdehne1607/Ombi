using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace Ombi;

internal static class BrowserPolicy
{
    // Only the compiled application shell contains this marker. Never rewrite API bodies.
    private const string Marker = "__OMBI_CSP_NONCE__";
    internal static async Task Serve(HttpContext context)
    {
        var response = context.Response;
        if (!(HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method)))
        {
            response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        var template = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "ClientApp", "dist", "browser", "index.html"),
            context.RequestAborted);
        if (!template.Contains(Marker)) throw new InvalidDataException("Ombi UI requires a CSP-aware build");
        var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));
        response.ContentType = "text/html; charset=utf-8";
        response.Headers.CacheControl = "no-store";
        var zone = Environment.GetEnvironmentVariable("OMBI_CSP_ZONE");
        var connect = "connect-src 'self'";
        if (!string.IsNullOrEmpty(zone))
        {
            if (Uri.CheckHostName(zone) != UriHostNameType.Dns)
                throw new InvalidDataException("Invalid OMBI_CSP_ZONE");
            var listener = ListenerAccess.Private(context) ? "ombi-admin" : "ombi";
            connect += $" wss://{listener}.{zone} https://id.{zone}";
        }
        response.Headers.ContentSecurityPolicy =
            "default-src 'self'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'; object-src 'none'; " +
            "script-src 'self'; style-src 'self' 'nonce-" + nonce + "' https://fonts.googleapis.com; " +
            "font-src 'self' data: https://fonts.gstatic.com; " +
            "img-src 'self' data: blob: https://assets.fanart.tv https://image.tmdb.org https://images.thefanart.tv https://artworks.thetvdb.com https://coverartarchive.org https://covers.openlibrary.org https://www.plex.tv/wp-content/themes/plex/assets/img/plex-logo.svg https://emby.media/resources/logowhite_1881.png https://jellyfin.org/images/banner-dark.svg; " +
            connect;
        if (HttpMethods.IsGet(context.Request.Method))
            await response.WriteAsync(template.Replace(Marker, nonce), context.RequestAborted);
    }
}
