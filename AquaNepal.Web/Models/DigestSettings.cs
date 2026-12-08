namespace AquaNepal.Web.Models;

/// <summary>
/// The morning email that tells staff what needs attention today. It is sent by
/// a background service inside the web process, so it only needs the process to
/// be running at the configured hour.
/// </summary>
public class DigestSettings
{
    public const string SectionName = "Digest";

    public bool Enabled { get; set; } = true;

    /// <summary>Hour of the day, in <see cref="TimeZoneId"/>, when the digest is sent.</summary>
    public int Hour { get; set; } = 7;

    /// <summary>Minutes past the hour; usually left at zero.</summary>
    public int Minute { get; set; }

    /// <summary>IANA/Windows time zone id the shop works in.</summary>
    public string TimeZoneId { get; set; } = "Asia/Kathmandu";
}
