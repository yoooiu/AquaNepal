using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AquaNepal.Web.Models.Entities;

/// <summary>Why a product's stock changed.</summary>
public enum StockMovementType
{
    /// <summary>Bought from a supplier.</summary>
    Purchase = 0,

    /// <summary>Sold to a customer when an order was confirmed.</summary>
    Sale = 1,

    /// <summary>Manual correction after a count, damage or loss.</summary>
    Adjustment = 2,

    /// <summary>Returned to the supplier or written off.</summary>
    Return = 3
}

public static class StockMovementRules
{
    public static string Label(StockMovementType type) => type switch
    {
        StockMovementType.Purchase => "Purchase",
        StockMovementType.Sale => "Sale",
        StockMovementType.Adjustment => "Adjustment",
        StockMovementType.Return => "Return",
        _ => type.ToString()
    };

    /// <summary>True when the movement adds units to the shelf.</summary>
    public static bool IsIncoming(StockMovementType type) =>
        type is StockMovementType.Purchase;

    /// <summary>
    /// The movements staff may record from the stock screen. Sales are not one of
    /// them: they are written automatically when an order is confirmed.
    /// </summary>
    public static IReadOnlyList<StockMovementType> ManualTypes { get; } = new[]
    {
        StockMovementType.Purchase,
        StockMovementType.Adjustment,
        StockMovementType.Return
    };

    public static bool IsManual(StockMovementType type) => ManualTypes.Contains(type);
}

/// <summary>
/// One entry in a product's stock ledger. Quantities are always positive; the
/// type decides whether the units were added or removed.
/// </summary>
public class StockMovement
{
    public int Id { get; set; }

    public int ProductId { get; set; }

    public Product? Product { get; set; }

    public StockMovementType Type { get; set; }

    [Range(1, 100_000)]
    public int Quantity { get; set; }

    /// <summary>What one unit cost, when the movement is a purchase.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal? UnitCost { get; set; }

    [StringLength(300)]
    public string? Note { get; set; }

    /// <summary>Order reference when the movement came from a sale.</summary>
    [StringLength(40)]
    public string? Reference { get; set; }

    public string? CreatedByUserId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
