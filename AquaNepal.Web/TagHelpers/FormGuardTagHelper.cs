using AquaNepal.Web.Models;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Options;

namespace AquaNepal.Web.TagHelpers;

/// <summary>
/// Adds the hidden timing token to every form that posts. Because it attaches to
/// the element rather than to individual views, a new public form cannot forget
/// it, and the admin forms that never validate it are unaffected.
/// </summary>
[HtmlTargetElement("form")]
public class FormGuardTagHelper : TagHelper
{
    private readonly IFormGuard _guard;
    private readonly AntiSpamSettings _settings;

    public FormGuardTagHelper(IFormGuard guard, IOptions<AntiSpamSettings> settings)
    {
        _guard = guard;
        _settings = settings.Value;
    }

    /// <summary>Bound from the form's method attribute.</summary>
    [HtmlAttributeName("method")]
    public string? Method { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (!_settings.Enabled || !IsPosting())
        {
            return;
        }

        output.PostContent.AppendHtml(
            $"<input type=\"hidden\" name=\"__formGuard\" value=\"{_guard.CreateToken()}\" />");
    }

    private bool IsPosting() =>
        string.Equals(Method, "post", StringComparison.OrdinalIgnoreCase);
}
