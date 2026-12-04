using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AquaNepal.Web.Models.Entities;

/// <summary>
/// A physical item sold at the showroom. Stock is never typed in directly: every
/// change is recorded as a <see cref="StockMovement"/> so purchases, sales and
/// corrections can be audited.
/// </summary>
public class Product
{
    public int Id { get; set; }

    [Required]
    [StringLength(150)]
    [Display(Name = "Product name")]
    public string Name { get; set; } = string.Empty;

    [Required]
    [StringLength(160)]
    [Display(Name = "Slug")]
    public string Slug { get; set; } = string.Empty;

    public int CategoryId { get; set; }

    public ProductCategory? Category { get; set; }

    [Required]
    [StringLength(2000)]
    [Display(Name = "Description")]
    public string Description { get; set; } = string.Empty;

    [Column(TypeName = "decimal(18,2)")]
    [Range(0, 1_000_000, ErrorMessage = "Enter a price between 0 and 1,000,000 NPR.")]
    [Display(Name = "Price (NPR)")]
    public decimal Price { get; set; }

    [StringLength(60)]
    [Display(Name = "SKU")]
    public string? Sku { get; set; }

    /// <summary>Path under wwwroot, for example /images/products/lighting.jpg.</summary>
    [StringLength(300)]
    [Display(Name = "Photo path")]
    public string? ImagePath { get; set; }

    /// <summary>Current units on the shelf; maintained through stock movements.</summary>
    [Display(Name = "In stock")]
    public int StockQuantity { get; set; }

    /// <summary>The admin list highlights products at or below this level.</summary>
    [Range(0, 10_000)]
    [Display(Name = "Low-stock level")]
    public int LowStockThreshold { get; set; } = 5;

    [Display(Name = "Sell online")]
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public ICollection<StockMovement> StockMovements { get; set; } = new List<StockMovement>();

    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
}
