namespace AquaNepal.Web.Models;

/// <summary>
/// Public company details shown on the website. Bound from the "SiteInfo"
/// section of appsettings.json so contact details are never duplicated in views.
/// </summary>
public class SiteInfo
{
    public const string SectionName = "SiteInfo";

    public string Name { get; set; } = "AquariaNepal";
    public string Tagline { get; set; } = "Aquariums, designed and cared for.";
    public string Phone { get; set; } = string.Empty;
    public string Mobile { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string MapQuery { get; set; } = string.Empty;

    /// <summary>
    /// Embeddable Maps URL for the showroom (Google Maps → Share → Embed a map).
    /// A share link such as maps.app.goo.gl cannot be shown in a frame, so the
    /// inline map needs the embeddable pin URL of the same place.
    /// </summary>
    public string MapEmbedUrl { get; set; } = string.Empty;
    public string OpeningHours { get; set; } = string.Empty;
    public string ClosedNote { get; set; } = string.Empty;
    public string ServiceArea { get; set; } = string.Empty;

    /// <summary>WhatsApp number in any readable format; the link uses its digits only.</summary>
    public string WhatsApp { get; set; } = string.Empty;

    public string Facebook { get; set; } = string.Empty;
    public string Instagram { get; set; } = string.Empty;
    public string TikTok { get; set; } = string.Empty;
    public string YouTube { get; set; } = string.Empty;

    /// <summary>Digits-only WhatsApp number, the form wa.me links expect.</summary>
    public string WhatsAppNumber() => new(WhatsApp.Where(char.IsDigit).ToArray());

    public bool HasWhatsApp() => WhatsAppNumber().Length > 0;

    /// <summary>
    /// Click-to-chat link that opens WhatsApp with the optional message
    /// already typed, so visitors can start a conversation in one tap.
    /// </summary>
    public string WhatsAppUrl(string? message = null)
    {
        if (!HasWhatsApp())
        {
            return string.Empty;
        }

        var number = WhatsAppNumber();

        return string.IsNullOrWhiteSpace(message)
            ? $"https://wa.me/{number}"
            : $"https://wa.me/{number}?text={Uri.EscapeDataString(message)}";
    }

    /// <summary>
    /// Google Maps link for the showroom, so the footer can open the real
    /// business location in a new tab instead of printing an unlinked address.
    /// A MapQuery that is already a URL (a share link) is used as it stands;
    /// otherwise it, or the address, becomes the search query.
    /// </summary>
    public string MapUrl()
    {
        if (MapQuery.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            return MapQuery.Trim();
        }

        var query = string.IsNullOrWhiteSpace(MapQuery) ? Address : MapQuery;

        return string.IsNullOrWhiteSpace(query)
            ? string.Empty
            : $"https://www.google.com/maps/search/?api=1&query={Uri.EscapeDataString(query)}";
    }

    /// <summary>Source for the Contact page map frame; empty when not configured.</summary>
    public string MapFrameUrl() => MapEmbedUrl.Trim();

    public bool HasMap() => MapFrameUrl().Length > 0;
    
   
    /// <summary>Social profiles that are configured, in display order.</summary>
    public IReadOnlyList<SocialLink> SocialLinks() => new[]
    {
        new SocialLink("Facebook", Facebook, "bi-facebook"),
        new SocialLink("Instagram", Instagram, "bi-instagram"),
        new SocialLink("TikTok", TikTok, "bi-tiktok"),
        new SocialLink("YouTube", YouTube, "bi-youtube")
    }.Where(link => !string.IsNullOrWhiteSpace(link.Url)).ToArray();
}

/// <summary>A social profile shown in the footer and on the contact page.</summary>
public record SocialLink(string Label, string Url, string Icon);
