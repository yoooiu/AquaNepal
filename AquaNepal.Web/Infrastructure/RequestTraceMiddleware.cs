using System.Diagnostics;

namespace AquaNepal.Web.Infrastructure;

/// <summary>
/// Puts a request id on every response and logs the exception behind every 500,
/// with the same id the error page shows. Without this, a failed order in
/// production leaves no trace a person can search for.
/// </summary>
public class RequestTraceMiddleware
{
    public const string RequestIdHeader = "X-Request-Id";

    private readonly RequestDelegate _next;
    private readonly ILogger<RequestTraceMiddleware> _logger;

    public RequestTraceMiddleware(RequestDelegate next, ILogger<RequestTraceMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // TraceIdentifier is what the error page shows as the request id, so
        // echoing it here makes that number useful to support.
        context.Response.Headers[RequestIdHeader] = context.TraceIdentifier;

        var stopwatch = Stopwatch.StartNew();

        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Unhandled exception for {Method} {Path} (request {RequestId}, user {User}).",
                context.Request.Method,
                context.Request.Path,
                context.TraceIdentifier,
                context.User?.Identity?.Name ?? "anonymous");

            throw;
        }
        finally
        {
            stopwatch.Stop();

            if (context.Response.StatusCode >= 500 || stopwatch.ElapsedMilliseconds > 2000)
            {
                _logger.LogWarning(
                    "{Method} {Path} finished with {StatusCode} in {Elapsed} ms (request {RequestId}).",
                    context.Request.Method,
                    context.Request.Path,
                    context.Response.StatusCode,
                    stopwatch.ElapsedMilliseconds,
                    context.TraceIdentifier);
            }
        }
    }
}
