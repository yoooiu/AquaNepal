using System.ComponentModel.DataAnnotations;

namespace AquaNepal.Web.Models.Entities;

public enum QuoteStatus
{
    New = 0,
    Contacted = 1,
    Quoted = 2,
    Won = 3,
    Lost = 4
}

public static class QuoteStatusRules
{
    public static string Label(QuoteStatus status) => status switch
    {
        QuoteStatus.New => "New",
        QuoteStatus.Contacted => "Contacted",
        QuoteStatus.Quoted => "Quoted",
        QuoteStatus.Won => "Won",
        QuoteStatus.Lost => "Lost",
        _ => status.ToString()
    };

    public static string CssClass(QuoteStatus status) => status switch
    {
        QuoteStatus.New => "is-pending",
        QuoteStatus.Contacted => "is-confirmed",
        QuoteStatus.Quoted => "is-processing",
        QuoteStatus.Won => "is-delivered",
        QuoteStatus.Lost => "is-cancelled",
        _ => "is-pending"
    };

    public static IReadOnlyList<QuoteStatus> All { get; } = Enum.GetValues<QuoteStatus>();
}

/// <summary>
/// A larger, made-to-measure project enquiry. Unlike an order this has no stock
/// or price attached yet; staff qualify it, visit, and quote.
/// </summary>
public class QuoteRequest
{
    public int Id { get; set; }

    [Required]
    [StringLength(30)]
    public string ReferenceNumber { get; set; } = string.Empty;

    [Required]
    [StringLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [StringLength(20)]
    public string PhoneNumber { get; set; } = string.Empty;

    [StringLength(256)]
    public string? Email { get; set; }

    [Required]
    [StringLength(80)]
    public string City { get; set; } = string.Empty;

    /// <summary>What kind of space this is for, such as a home, office or restaurant.</summary>
    [StringLength(120)]
    public string? ProjectType { get; set; }

    /// <summary>Free text such as "180 × 60 × 70 cm" or "about 4 ft".</summary>
    [StringLength(120)]
    public string? Dimensions { get; set; }

    [StringLength(60)]
    public string? BudgetRange { get; set; }

    public bool SiteVisit { get; set; }

    [Required]
    [StringLength(1500)]
    public string Details { get; set; } = string.Empty;

    public QuoteStatus Status { get; set; } = QuoteStatus.New;

    [StringLength(1000)]
    public string? AdminNotes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }
}

/// <summary>A visitor asking to hear when an out-of-stock product returns.</summary>
public class StockAlert
{
    public int Id { get; set; }

    public int ProductId { get; set; }

    public Product? Product { get; set; }

    [StringLength(256)]
    public string? Email { get; set; }

    [StringLength(20)]
    public string? Phone { get; set; }

    public DateTime? NotifiedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public enum LedgerAction
{
    Create,
    Update,
    Delete
}

/// <summary>
/// One change made by a signed-in staff member. The summary lists what changed,
/// not the old and new values, so customer details stay out of the log.
/// </summary>
public class AdminAuditEntry
{
    public int Id { get; set; }

    [StringLength(450)]
    public string? UserId { get; set; }

    [StringLength(150)]
    public string? UserName { get; set; }

    public LedgerAction Action { get; set; }

    [StringLength(100)]
    public string EntityType { get; set; } = string.Empty;

    public int? EntityId { get; set; }

    [StringLength(1000)]
    public string Summary { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
