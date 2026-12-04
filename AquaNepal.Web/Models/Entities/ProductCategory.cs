using System.ComponentModel.DataAnnotations;

namespace AquaNepal.Web.Models.Entities;

/// <summary>
/// A group of products, for example lighting or livestock. Categories are
/// reference data: staff pick one per product, visitors filter the shop by them.
/// </summary>
public class ProductCategory
{
    public int Id { get; set; }

    [Required]
    [StringLength(80)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [StringLength(90)]
    public string Slug { get; set; } = string.Empty;

    [StringLength(400)]
    public string Description { get; set; } = string.Empty;

    [StringLength(60)]
    public string Icon { get; set; } = "bi-box-seam";

    [StringLength(160)]
    public string Examples { get; set; } = string.Empty;

    [StringLength(300)]
    public string? ImagePath { get; set; }

    /// <summary>Display order on the shop page; lower numbers come first.</summary>
    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Product> Products { get; set; } = new List<Product>();
}
