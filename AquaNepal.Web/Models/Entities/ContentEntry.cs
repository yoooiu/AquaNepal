using System.ComponentModel.DataAnnotations;

namespace AquaNepal.Web.Models.Entities;

/// <summary>Which public page a content entry belongs to.</summary>
public enum ContentKind
{
    Gallery = 0,
    Faq = 1,
    Testimonial = 2
}

/// <summary>
/// One admin-managed piece of public content. Gallery images, FAQ answers and
/// customer testimonials share a single table because they only differ in which
/// fields they use; <see cref="Kind"/> keeps the three lists apart.
/// </summary>
public class ContentEntry
{
    public int Id { get; set; }

    public ContentKind Kind { get; set; }

    /// <summary>Gallery title, FAQ question, or the author name for a testimonial.</summary>
    [StringLength(150)]
    public string Title { get; set; } = string.Empty;

    /// <summary>Gallery caption, FAQ answer, or testimonial quote.</summary>
    [Required]
    [StringLength(2000)]
    public string Body { get; set; } = string.Empty;

    [StringLength(300)]
    public string? ImagePath { get; set; }

    [StringLength(120)]
    public string? Author { get; set; }

    [StringLength(120)]
    public string? AuthorRole { get; set; }

    [Range(1, 5)]
    public int Rating { get; set; } = 5;

    public bool IsPublished { get; set; } = true;

    [Range(0, 999)]
    public int SortOrder { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }
}

/// <summary>A customer review of one product. Reviews stay hidden until approved.</summary>
public class ProductReview
{
    public int Id { get; set; }

    public int ProductId { get; set; }

    public Product? Product { get; set; }

    [Required]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Range(1, 5)]
    public int Rating { get; set; } = 5;

    [Required]
    [StringLength(1000)]
    public string Comment { get; set; } = string.Empty;

    public bool IsApproved { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
