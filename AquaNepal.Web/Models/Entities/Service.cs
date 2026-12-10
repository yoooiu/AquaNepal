using System.ComponentModel.DataAnnotations;

namespace AquaNepal.Web.Models.Entities;

/// <summary>
/// A service the business sells and a customer can book (installation,
/// cleaning, maintenance, and so on). Appointments point back at this record,
/// so a price or duration change applies to future bookings only.
/// </summary>
public class Service
{
    public int Id { get; set; }

    [Required]
    [StringLength(120)]
    [Display(Name = "Service name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>Stable, URL-friendly identifier such as "aquarium-cleaning".</summary>
    [Required]
    [StringLength(140)]
    [Display(Name = "Slug")]
    public string Slug { get; set; } = string.Empty;

    [Required]
    [StringLength(600)]
    [Display(Name = "Description")]
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// The hint shown under "Tell us about the tank" on the public booking page once
    /// this service is chosen, so the visitor knows which details help. Empty falls
    /// back to one general sentence.
    /// </summary>
    [StringLength(200)]
    [Display(Name = "Booking page prompt")]
    public string? BookingPrompt { get; set; }

    /// <summary>Starting price in NPR. Zero means "quoted after inspection".</summary>
    [Range(0, 1_000_000)]
    [Display(Name = "Base price (NPR)")]
    public decimal BasePrice { get; set; }

    [Range(15, 480)]
    [Display(Name = "Duration (minutes)")]
    public int DurationMinutes { get; set; } = 60;

    /// <summary>Bootstrap Icons class shown on the public website, e.g. "bi-stars".</summary>
    [StringLength(60)]
    [Display(Name = "Icon")]
    public string Icon { get; set; } = "bi-droplet";

    [Display(Name = "Bookable online")]
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}
