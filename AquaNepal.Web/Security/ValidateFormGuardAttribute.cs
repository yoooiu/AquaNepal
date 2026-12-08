using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace AquaNepal.Web.Security;

/// <summary>
/// Rejects a public form post that arrives without a valid timing token. The
/// visitor gets the page back with a plain explanation, while a bot that skipped
/// the page is dropped before the order, booking or quote is written.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ValidateFormGuardAttribute : ActionFilterAttribute
{
    public const string FieldName = "__formGuard";

    public override async Task OnActionExecutionAsync(
        ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        var guard = context.HttpContext.RequestServices.GetRequiredService<IFormGuard>();
        var logger = context.HttpContext.RequestServices
            .GetRequiredService<ILogger<ValidateFormGuardAttribute>>();

        if (!context.HttpContext.Request.HasFormContentType)
        {
            await next();
            return;
        }

        var form = await context.HttpContext.Request.ReadFormAsync();
        var result = guard.Validate(form[FieldName]);

        if (result.IsValid)
        {
            await next();
            return;
        }

        logger.LogInformation(
            "Rejected a form post to {Path}: {Reason}",
            context.HttpContext.Request.Path, result.Reason);

        if (context.Controller is Controller controller)
        {
            controller.TempData["Error"] =
                "That form was submitted too quickly, so we did not send it. Please try again.";
        }

        context.Result = new RedirectResult(ReturnUrl(context.HttpContext));
    }

    /// <summary>
    /// Goes back to the page the form came from, but only when that page is this
    /// site, so the redirect can never be pointed at another host.
    /// </summary>
    private static string ReturnUrl(HttpContext http)
    {
        var referer = http.Request.Headers.Referer.ToString();

        if (Uri.TryCreate(referer, UriKind.Absolute, out var uri) &&
            string.Equals(uri.Host, http.Request.Host.Host, StringComparison.OrdinalIgnoreCase))
        {
            return uri.PathAndQuery;
        }

        return "/";
    }
}
