namespace AquaNepal.Web.Models;

/// <summary>
/// Public company details shown on the website. Bound from the "SiteInfo"
/// section of appsettings.json so contact details are never duplicated in views.
/// </summary>
public class SiteInfo
{
    public const string SectionName = "SiteInfo";

    public string Name { get; set; } = "AquaNepal";
    public string Tagline { get; set; } = "Aquariums, designed and cared for.";
    public string Phone { get; set; } = string.Empty;
    public string Mobile { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string OpeningHours { get; set; } = string.Empty;
    public string ClosedNote { get; set; } = string.Empty;
    public string ServiceArea { get; set; } = string.Empty;
}
