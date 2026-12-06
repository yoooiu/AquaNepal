using System.ComponentModel.DataAnnotations;
using AquaNepal.Web.Models.Entities;

namespace AquaNepal.Web.Models.ViewModels.Content;

public class ContentEntryListItemViewModel
{
    public int Id { get; init; }
    public ContentKind Kind { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Body { get; init; } = string.Empty;
    public string? ImagePath { get; init; }
    public string? Author { get; init; }
    public string? AuthorRole { get; init; }
    public int Rating { get; init; }
    public bool IsPublished { get; init; }
    public int SortOrder { get; init; }
    public DateTime UpdatedAt { get; init; }
}

public class ContentEntryFormViewModel
{
    public int? Id { get; set; }

    public ContentKind Kind { get; set; }

    [Required(ErrorMessage = "Enter a title or question.")]
    [StringLength(150)]
    [Display(Name = "Title / question")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter the text shown on the website.")]
    [StringLength(2000)]
    [Display(Name = "Body")]
    public string Body { get; set; } = string.Empty;

    [StringLength(300)]
    [Display(Name = "Image path")]
    public string? ImagePath { get; set; }

    [StringLength(120)]
    [Display(Name = "Author")]
    public string? Author { get; set; }

    [StringLength(120)]
    [Display(Name = "Author role / location")]
    public string? AuthorRole { get; set; }

    [Range(1, 5)]
    [Display(Name = "Rating")]
    public int Rating { get; set; } = 5;

    [Display(Name = "Published")]
    public bool IsPublished { get; set; } = true;

    [Range(0, 999)]
    [Display(Name = "Sort order")]
    public int SortOrder { get; set; }
}

public class ContentKindPageViewModel
{
    public ContentKind Kind { get; init; }
    public IReadOnlyList<ContentEntryListItemViewModel> Entries { get; init; } =
        Array.Empty<ContentEntryListItemViewModel>();
}

public class ProductReviewFormViewModel
{
    [Required(ErrorMessage = "Enter your name.")]
    [StringLength(100)]
    [Display(Name = "Your name")]
    public string Name { get; set; } = string.Empty;

    [Range(1, 5, ErrorMessage = "Choose between 1 and 5 stars.")]
    [Display(Name = "Rating")]
    public int Rating { get; set; } = 5;

    [Required(ErrorMessage = "Write a short review.")]
    [StringLength(1000)]
    [Display(Name = "Your review")]
    public string Comment { get; set; } = string.Empty;

    /// <summary>Honeypot field. Real visitors never fill it in.</summary>
    [StringLength(200)]
    public string? Website { get; set; }
}

public class ProductReviewViewModel
{
    public string Name { get; init; } = string.Empty;
    public int Rating { get; init; }
    public string Comment { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
}

public class ProductReviewsViewModel
{
    public IReadOnlyList<ProductReviewViewModel> Reviews { get; init; } =
        Array.Empty<ProductReviewViewModel>();

    public int Count => Reviews.Count;
    public double AverageRating => Reviews.Count == 0 ? 0 : Math.Round(Reviews.Average(review => review.Rating), 1);
}

public class AdminProductReviewViewModel
{
    public int Id { get; init; }
    public string ProductName { get; init; } = string.Empty;
    public string ProductSlug { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public int Rating { get; init; }
    public string Comment { get; init; } = string.Empty;
    public bool IsApproved { get; init; }
    public DateTime CreatedAt { get; init; }
}
