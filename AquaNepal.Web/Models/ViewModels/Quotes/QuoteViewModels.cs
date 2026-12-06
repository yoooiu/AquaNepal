using System.ComponentModel.DataAnnotations;
using AquaNepal.Web.Models.Entities;

namespace AquaNepal.Web.Models.ViewModels.Quotes;

public class QuoteFormViewModel
{
    [Required(ErrorMessage = "Enter your name.")]
    [StringLength(150)]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter a phone number.")]
    [Phone(ErrorMessage = "Enter a valid phone number.")]
    [StringLength(20)]
    [Display(Name = "Phone number")]
    public string PhoneNumber { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(256)]
    [Display(Name = "Email address")]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Enter your city.")]
    [StringLength(80)]
    [Display(Name = "City")]
    public string City { get; set; } = "Kathmandu";

    [StringLength(120)]
    [Display(Name = "Project type")]
    public string? ProjectType { get; set; }

    [StringLength(120)]
    [Display(Name = "Tank size")]
    public string? Dimensions { get; set; }

    [StringLength(60)]
    [Display(Name = "Budget range")]
    public string? BudgetRange { get; set; }

    [Display(Name = "I would like a site visit")]
    public bool SiteVisit { get; set; }

    [Required(ErrorMessage = "Tell us about the project.")]
    [StringLength(1500)]
    [Display(Name = "Project details")]
    public string Details { get; set; } = string.Empty;

    /// <summary>Honeypot field. Real visitors never fill it in.</summary>
    [StringLength(200)]
    public string? Website { get; set; }
}

public class QuoteConfirmationViewModel
{
    public string ReferenceNumber { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public string City { get; init; } = string.Empty;
    public bool SiteVisit { get; init; }
}

public class QuoteFilter
{
    public string? Query { get; init; }
    public QuoteStatus? Status { get; init; }
}

public class QuoteListViewModel
{
    public IReadOnlyList<QuoteRequest> Quotes { get; init; } = Array.Empty<QuoteRequest>();
    public QuoteFilter Filter { get; init; } = new();
    public int NewCount { get; init; }
}

public class QuoteDetailsViewModel
{
    public QuoteRequest Quote { get; init; } = new();

    [StringLength(1000)]
    [Display(Name = "Internal notes")]
    public string? AdminNotes { get; set; }

    [Display(Name = "Status")]
    public QuoteStatus Status { get; set; }
}
