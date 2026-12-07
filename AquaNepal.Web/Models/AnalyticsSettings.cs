namespace AquaNepal.Web.Models;

/// <summary>
/// Optional site analytics. Both values are empty by default, and the layout
/// only renders a snippet when one of them is filled in, so the site ships
/// without third-party tracking unless the business opts in.
/// </summary>
public class AnalyticsSettings
{
    public const string SectionName = "Analytics";

    /// <summary>A Google Analytics 4 measurement id, for example G-XXXXXXXXXX.</summary>
    public string? GoogleTagId { get; set; }

    /// <summary>A Plausible domain, for example aquanepal.com.</summary>
    public string? PlausibleDomain { get; set; }

    public bool HasGoogleTag() => !string.IsNullOrWhiteSpace(GoogleTagId);

    public bool HasPlausible() => !string.IsNullOrWhiteSpace(PlausibleDomain);
}
