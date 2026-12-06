using System.ComponentModel.DataAnnotations;

namespace AquaNepal.Web.Models.ViewModels.Feedback;

/// <summary>The form a visitor fills in on the public Leave Feedback page.</summary>
public class FeedbackFormViewModel
{
    [Required(ErrorMessage = "Enter your name.")]
    [StringLength(150)]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter a phone number.")]
    [Phone(ErrorMessage = "Enter a valid phone number.")]
    [StringLength(20)]
    [Display(Name = "Contact number")]
    public string PhoneNumber { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(256)]
    [Display(Name = "Email address (optional)")]
    public string? Email { get; set; }

    [Range(1, 5, ErrorMessage = "Choose a rating between 1 and 5 stars.")]
    [Display(Name = "Your rating")]
    public int Rating { get; set; } = 5;

    [Required(ErrorMessage = "Tell us about your experience.")]
    [StringLength(1000, MinimumLength = 10, ErrorMessage = "Use between 10 and 1000 characters.")]
    [Display(Name = "Your feedback")]
    public string Message { get; set; } = string.Empty;

    /// <summary>Honeypot field. Real visitors never fill it in.</summary>
    [StringLength(200)]
    public string? Website { get; set; }
}

/// <summary>Options for the back-office feedback list.</summary>
public class FeedbackFilter
{
    public string? Query { get; init; }

    /// <summary>null shows everything, true only published, false only awaiting review.</summary>
    public bool? Published { get; init; }

    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
}

/// <summary>One row of the feedback list.</summary>
public class FeedbackListItemViewModel
{
    public int Id { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
    public string? Email { get; init; }
    public int Rating { get; init; }
    public string Message { get; init; } = string.Empty;
    public bool IsPublished { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? PublishedAt { get; init; }
}

/// <summary>The current page of feedback plus filter state and counts.</summary>
public class FeedbackListViewModel
{
    public IReadOnlyList<FeedbackListItemViewModel> Feedback { get; init; } =
        Array.Empty<FeedbackListItemViewModel>();

    public FeedbackFilter Filter { get; init; } = new();
    public int TotalCount { get; init; }
    public int PublishedCount { get; init; }
    public int PendingCount { get; init; }

    public int TotalPages => Filter.PageSize <= 0
        ? 1
        : Math.Max(1, (int)Math.Ceiling(TotalCount / (double)Filter.PageSize));

    public bool HasPrevious => Filter.Page > 1;
    public bool HasNext => Filter.Page < TotalPages;
}
