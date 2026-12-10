using System.ComponentModel.DataAnnotations;

namespace AquaNepal.Web.Models.ViewModels.Services;

/// <summary>One row of the service catalogue.</summary>
public class ServiceListItemViewModel
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Slug { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public decimal BasePrice { get; init; }
    public int DurationMinutes { get; init; }
    public string Icon { get; init; } = "bi-droplet";
    public bool IsActive { get; init; }
    public int AppointmentCount { get; init; }
}

/// <summary>The whole catalogue plus what the list page needs to render.</summary>
public class ServiceListViewModel
{
    public IReadOnlyList<ServiceListItemViewModel> Services { get; init; } =
        Array.Empty<ServiceListItemViewModel>();

    public string? Query { get; init; }
    public bool IncludeInactive { get; init; }
    public int ActiveCount { get; init; }
}

/// <summary>Used by both the create and the edit form.</summary>
public class ServiceFormViewModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Enter the service name.")]
    [StringLength(120)]
    [Display(Name = "Service name")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter a slug.")]
    [StringLength(140)]
    [RegularExpression("^[a-z0-9]+(?:-[a-z0-9]+)*$",
        ErrorMessage = "Use lowercase letters, numbers and single dashes only, for example aquarium-cleaning.")]
    [Display(Name = "Slug")]
    public string Slug { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter a description.")]
    [StringLength(600)]
    [Display(Name = "Description")]
    public string Description { get; set; } = string.Empty;

    [StringLength(200)]
    [Display(Name = "Booking page prompt")]
    public string? BookingPrompt { get; set; }

    [Range(0, 1_000_000, ErrorMessage = "Enter a price between 0 and 1,000,000 NPR.")]
    [Display(Name = "Base price (NPR)")]
    public decimal BasePrice { get; set; }

    [Range(15, 480, ErrorMessage = "A visit lasts between 15 and 480 minutes.")]
    [Display(Name = "Duration (minutes)")]
    public int DurationMinutes { get; set; } = 60;

    [StringLength(60)]
    [Display(Name = "Icon")]
    public string Icon { get; set; } = "bi-droplet";

    [Display(Name = "Bookable online")]
    public bool IsActive { get; set; } = true;
}

/// <summary>A service in a dropdown, used by appointment and public booking forms.</summary>
/// <remarks><paramref name="BookingPrompt"/> is only used by the public booking page.</remarks>
public sealed record ServiceOptionViewModel(
    int Id,
    string Name,
    int DurationMinutes,
    decimal BasePrice,
    string? BookingPrompt = null);
