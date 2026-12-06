using System.ComponentModel.DataAnnotations;

namespace AquaNepal.Web.Models.Entities;

/// <summary>
/// A recurring-visit plan advertised on the public Services page. Every part of
/// the card is free text, so the business can describe its own billing rhythm
/// (per month, per visit, per quarter...) without a code change.
/// </summary>
public class MaintenancePlan
{
    public int Id { get; set; }

    /// <summary>Short label on the card, for example "Weekly" or "Fortnightly".</summary>
    [Required]
    [StringLength(40)]
    [Display(Name = "Frequency label")]
    public string Frequency { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    [Display(Name = "Plan title")]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(300)]
    [Display(Name = "Description")]
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// The whole price line as written on the card, such as
    /// "From NPR 6,500 / month" or "NPR 2,000 / every visit".
    /// </summary>
    [Required]
    [StringLength(60)]
    [Display(Name = "Price text")]
    public string PriceText { get; set; } = string.Empty;

    [Range(0, 999)]
    [Display(Name = "Sort order")]
    public int SortOrder { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }
}
