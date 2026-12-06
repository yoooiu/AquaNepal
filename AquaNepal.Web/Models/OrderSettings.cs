namespace AquaNepal.Web.Models;

public class OrderSettings
{
    public const string SectionName = "Orders";

    /// <summary>Flat delivery charge added to delivery orders, in NPR.</summary>
    public decimal DeliveryFee { get; set; } = 200m;
}

public class EmailSettings
{
    public const string SectionName = "Email";

    public bool Enabled { get; set; }

    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public string? UserName { get; set; }
    public string? Password { get; set; }
    public bool EnableSsl { get; set; } = true;
    public string? FromAddress { get; set; }

    /// <summary>Where low-stock digests are sent. Falls back to SiteInfo.Email.</summary>
    public string? AdminAddress { get; set; }
}
