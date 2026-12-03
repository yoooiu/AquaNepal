using System.ComponentModel.DataAnnotations;

namespace AquaNepal.Web.Models.Entities;

/// <summary>
/// A review left by a visitor on the public feedback page. Nothing is shown on
/// the website until a member of staff publishes it, so the home page never
/// carries unread or abusive submissions.
/// </summary>
public class Feedback
{
    public int Id { get; set; }

    [Required]
    [StringLength(150)]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    /// <summary>The main way to reach the customer in Nepal, so it is required.</summary>
    [Required]
    [StringLength(20)]
    [Display(Name = "Contact number")]
    public string PhoneNumber { get; set; } = string.Empty;

    [StringLength(256)]
    [Display(Name = "Email address")]
    public string? Email { get; set; }

    /// <summary>One to five stars.</summary>
    [Range(1, 5)]
    [Display(Name = "Rating")]
    public int Rating { get; set; } = 5;

    [Required]
    [StringLength(1000)]
    [Display(Name = "Your feedback")]
    public string Message { get; set; } = string.Empty;

    /// <summary>True once staff have approved the entry for the home page.</summary>
    [Display(Name = "Published")]
    public bool IsPublished { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>When the feedback was last published; null while it is unpublished.</summary>
    public DateTime? PublishedAt { get; set; }
}
