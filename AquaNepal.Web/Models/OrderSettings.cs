namespace AquaNepal.Web.Models;

public class OrderSettings
{
    public const string SectionName = "Orders";

    /// <summary>Flat delivery charge added to delivery orders, in NPR.</summary>
    public decimal DeliveryFee { get; set; } = 200m;

    /// <summary>
    /// Order value from which delivery is free, in NPR. Configured as
    /// Orders:FreeDeliveryThreshold; 0 turns the offer off, so the flat fee
    /// always applies.
    /// </summary>
    public decimal FreeDeliveryThreshold { get; set; } = 0m;

    /// <summary>
    /// Opt-in delivery area, as comma-separated city names in
    /// Orders:DeliveryCities. Empty (the default) means delivery is offered to
    /// every address, so leaving it unset never refuses an order. Delivery is
    /// restricted only when the business fills this in.
    /// </summary>
    public string DeliveryCities { get; set; } = string.Empty;

    public decimal DeliveryFeeFor(decimal subtotal) =>
        FreeDeliveryThreshold > 0m && subtotal >= FreeDeliveryThreshold ? 0m : DeliveryFee;

    public IReadOnlyList<string> DeliveryCityList() =>
        DeliveryCities
            .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

    /// <summary>True when the address is inside the configured delivery area (or none is configured).</summary>
    public bool DeliversTo(string? city)
    {
        var allowed = DeliveryCityList();

        if (allowed.Count == 0)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(city))
        {
            return false;
        }

        return allowed.Any(entry =>
            string.Equals(entry, city.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}

public class EmailSettings
{
    public const string SectionName = "Email";

    public bool Enabled { get; set; }

    /// <summary>
    /// "smtp" (default), "resend" or "brevo". The HTTP providers are there for
    /// hosts that block outbound SMTP ports, which many do.
    /// </summary>
    public string Provider { get; set; } = "smtp";

    /// <summary>API key for the HTTP providers; unused by SMTP.</summary>
    public string? ApiKey { get; set; }

    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public string? UserName { get; set; }
    public string? Password { get; set; }
    public bool EnableSsl { get; set; } = true;

    /// <summary>
    /// How long the SMTP client waits before it gives up, in seconds. The send runs
    /// after the visitor's response, so this only bounds how long one queued message
    /// can block the next; a hung server must never hold the queue open for long.
    /// </summary>
    public int TimeoutSeconds { get; set; } = 10;

    public string? FromAddress { get; set; }

    /// <summary>Display name the HTTP providers put beside the sender address.</summary>
    public string? FromName { get; set; } = "AquariaNepal";

    /// <summary>Where low-stock digests are sent. Falls back to SiteInfo.Email.</summary>
    public string? AdminAddress { get; set; }
}
