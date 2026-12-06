using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AquaNepal.Web.Models.Entities;

/// <summary>
/// A booked visit. The date and times stay empty while a web request is waiting
/// to be scheduled; staff set them when they confirm the visit. The end time is
/// stored rather than recalculated so a later change to a service's duration
/// never rewrites the history of a booking.
/// </summary>
public class Appointment
{
    public int Id { get; set; }

    /// <summary>Human-friendly reference the customer can quote, for example AN-20261201-7K4QP.</summary>
    [Required]
    [StringLength(30)]
    [Display(Name = "Reference")]
    public string ReferenceNumber { get; set; } = string.Empty;

    public int CustomerId { get; set; }

    public Customer? Customer { get; set; }

    public int ServiceId { get; set; }

    public Service? Service { get; set; }

    /// <summary>Set when the request came from a maintenance plan card.</summary>
    public int? MaintenancePlanId { get; set; }

    public MaintenancePlan? MaintenancePlan { get; set; }

    /// <summary>The staff account that will carry out the visit. Null while unassigned.</summary>
    public string? TechnicianId { get; set; }

    public ApplicationUser? Technician { get; set; }

    [Display(Name = "Appointment date")]
    public DateOnly? AppointmentDate { get; set; }

    [Display(Name = "Start time")]
    public TimeSpan? StartTime { get; set; }

    [Display(Name = "End time")]
    public TimeSpan? EndTime { get; set; }

    public AppointmentStatus Status { get; set; } = AppointmentStatus.Pending;

    [StringLength(120)]
    [Display(Name = "Aquarium type")]
    public string? AquariumType { get; set; }

    [StringLength(1000)]
    [Display(Name = "Customer requirements")]
    public string? Requirements { get; set; }

    [StringLength(1000)]
    [Display(Name = "Internal notes")]
    public string? AdminNotes { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    [Display(Name = "Estimated cost (NPR)")]
    public decimal EstimatedCost { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }
}
