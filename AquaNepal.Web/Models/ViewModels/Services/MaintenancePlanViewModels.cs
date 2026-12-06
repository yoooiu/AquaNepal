using System.ComponentModel.DataAnnotations;

namespace AquaNepal.Web.Models.ViewModels.Services;

/// <summary>One maintenance plan card, on the public page and in the admin list.</summary>
public class MaintenancePlanItemViewModel
{
    public int Id { get; init; }
    public string Frequency { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string PriceText { get; init; } = string.Empty;
    public int SortOrder { get; init; }
}

/// <summary>Used by both the create and the edit form.</summary>
public class MaintenancePlanFormViewModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Enter the frequency label.")]
    [StringLength(40)]
    [Display(Name = "Frequency label")]
    public string Frequency { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter the plan title.")]
    [StringLength(100)]
    [Display(Name = "Plan title")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter a description.")]
    [StringLength(300)]
    [Display(Name = "Description")]
    public string Description { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter the price text.")]
    [StringLength(60)]
    [Display(Name = "Price text")]
    public string PriceText { get; set; } = string.Empty;

    [Range(0, 999)]
    [Display(Name = "Sort order")]
    public int SortOrder { get; set; }
}
