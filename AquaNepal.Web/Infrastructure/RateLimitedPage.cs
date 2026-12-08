using System.Net.Mime;
using AquaNepal.Web.Models;

namespace AquaNepal.Web.Infrastructure;

/// <summary>
/// The page a throttled visitor sees instead of a bare 429. It is written as
/// plain HTML because the rate limiter short-circuits the pipeline before MVC
/// can render a view, and because it must never depend on the database.
/// </summary>
public static class RateLimitedPage
{
    public static string Html(SiteInfo site, TimeSpan retryAfter)
    {
        var seconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
        var wait = seconds < 90
            ? $"{seconds} seconds"
            : $"{Math.Ceiling(seconds / 60.0):F0} minutes";

        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
              <meta charset="utf-8" />
              <meta name="viewport" content="width=device-width, initial-scale=1" />
              <meta name="robots" content="noindex" />
              <title>Too many requests — {{site.Name}}</title>
              <style>
                body { margin: 0; min-height: 100vh; display: grid; place-items: center;
                       background: linear-gradient(130deg, #0d2b33, #14464f 60%, #127a83);
                       color: #fff; font: 16px/1.6 system-ui, -apple-system, "Segoe UI", sans-serif; }
                main { max-width: 34rem; padding: 2.5rem 1.5rem; text-align: center; }
                h1 { margin: 0 0 .75rem; font-size: clamp(1.6rem, 4vw, 2.2rem); letter-spacing: -.02em; }
                p { margin: 0 0 1.25rem; color: rgba(255,255,255,.8); }
                a { display: inline-block; padding: .7rem 1.4rem; border-radius: 999px;
                    background: #ffd166; color: #0d2b33; font-weight: 600; text-decoration: none; }
                a:focus-visible { outline: 3px solid #fff; outline-offset: 3px; }
                small { display: block; margin-top: 1.5rem; color: rgba(255,255,255,.6); }
              </style>
            </head>
            <body>
              <main>
                <h1>That was a few too many requests</h1>
                <p>We have paused new requests from your connection for about {{wait}}.
                   Nothing you sent was lost — please try again shortly.</p>
                <a href="/">Back to the home page</a>
                <small>Need us now? Call {{site.Mobile}}.</small>
              </main>
            </body>
            </html>
            """;
    }

    public static Task WriteAsync(HttpContext context, SiteInfo site, TimeSpan retryAfter, CancellationToken token)
    {
        var seconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));

        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.Response.ContentType = MediaTypeNames.Text.Html + "; charset=utf-8";
        context.Response.Headers.RetryAfter = seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        context.Response.Headers.CacheControl = "no-store";

        return context.Response.WriteAsync(Html(site, retryAfter), token);
    }
}
