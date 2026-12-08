namespace AquaNepal.Web.Models;

/// <summary>
/// Settings for the timing guard that every public write form carries. A real
/// visitor needs more than a couple of seconds to fill in an order or booking;
/// a script posts the moment it has the page. The guard is a hint, not a
/// boundary: it slows bulk submissions alongside the honeypot and the per-IP
/// rate limit, and never rejects a slow, genuine visitor.
/// </summary>
public class AntiSpamSettings
{
    public const string SectionName = "AntiSpam";

    /// <summary>Turn the timing guard off if a form ever needs to be posted by a trusted integration.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>How long a form must have been open before it may be submitted.</summary>
    public int MinSubmitSeconds { get; set; } = 3;

    /// <summary>How long a rendered form stays valid, so a stale tab is refused.</summary>
    public int MaxAgeMinutes { get; set; } = 120;
}
