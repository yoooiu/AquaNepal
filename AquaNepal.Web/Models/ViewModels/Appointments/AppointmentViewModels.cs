using System.ComponentModel.DataAnnotations;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Services;

namespace AquaNepal.Web.Models.ViewModels.Appointments;

/// <summary>Options for the back-office appointment list.</summary>
public class AppointmentFilter
{
    public string? Query { get; init; }
    public AppointmentStatus? Status { get; init; }
    public DateOnly? Date { get; init; }

    /// <summary>"upcoming" (default), "today", "past" or "all".</summary>
    public string Scope { get; init; } = "upcoming";

    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
}

/// <summary>One row of the appointment list.</summary>
public class AppointmentListItemViewModel
{
    public int Id { get; init; }
    public string ReferenceNumber { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public string CustomerPhone { get; init; } = string.Empty;
    public string ServiceName { get; init; } = string.Empty;
    public string? TechnicianName { get; init; }
    public DateOnly? AppointmentDate { get; init; }
    public TimeSpan? StartTime { get; init; }
    public TimeSpan? EndTime { get; init; }
    public AppointmentStatus Status { get; init; }
    public decimal EstimatedCost { get; init; }

    public string When => AppointmentDate is null || StartTime is null || EndTime is null
        ? "To be scheduled"
        : $"{AppointmentDate:ddd d MMM} · {StartTime:hh\\:mm}–{EndTime:hh\\:mm}";
}

/// <summary>The current page of appointments plus pager and filter state.</summary>
public class AppointmentListViewModel
{
    public IReadOnlyList<AppointmentListItemViewModel> Appointments { get; init; } =
        Array.Empty<AppointmentListItemViewModel>();

    public AppointmentFilter Filter { get; init; } = new();
    public int TotalCount { get; init; }
    public int TotalPages => Filter.PageSize <= 0
        ? 1
        : Math.Max(1, (int)Math.Ceiling(TotalCount / (double)Filter.PageSize));

    public bool HasPrevious => Filter.Page > 1;
    public bool HasNext => Filter.Page < TotalPages;
}

/// <summary>Everything shown on a single appointment page.</summary>
public class AppointmentDetailsViewModel
{
    public int Id { get; init; }
    public string ReferenceNumber { get; init; } = string.Empty;
    public int CustomerId { get; init; }
    public string CustomerName { get; init; } = string.Empty;
    public string CustomerPhone { get; init; } = string.Empty;
    public string? CustomerEmail { get; init; }
    public string CustomerCity { get; init; } = string.Empty;
    public int ServiceId { get; init; }
    public string ServiceName { get; init; } = string.Empty;
    public string ServiceDescription { get; init; } = string.Empty;
    public int DurationMinutes { get; init; }
    public decimal ServiceBasePrice { get; init; }
    public int? MaintenancePlanId { get; init; }
    public string? MaintenancePlanTitle { get; init; }
    public string? TechnicianId { get; init; }
    public string? TechnicianName { get; init; }
    public DateOnly? AppointmentDate { get; init; }
    public TimeSpan? StartTime { get; init; }
    public TimeSpan? EndTime { get; init; }
    public AppointmentStatus Status { get; init; }
    public string? AquariumType { get; init; }
    public string? Requirements { get; init; }
    public string? AdminNotes { get; init; }
    public decimal EstimatedCost { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }

    public IReadOnlyList<AppointmentStatus> NextStatuses =>
        AppointmentStatusRules.NextStatuses(Status);
}

/// <summary>Used by both the create and the edit appointment form.</summary>
public class AppointmentFormViewModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Choose a customer.")]
    [Display(Name = "Customer")]
    public int? CustomerId { get; set; }

    [Required(ErrorMessage = "Choose a service.")]
    [Display(Name = "Service")]
    public int? ServiceId { get; set; }

    [Display(Name = "Maintenance plan")]
    public int? MaintenancePlanId { get; set; }

    [Display(Name = "Technician")]
    public string? TechnicianId { get; set; }

    [Required(ErrorMessage = "Choose the appointment date.")]
    [DataType(DataType.Date)]
    [Display(Name = "Appointment date")]
    public DateOnly? AppointmentDate { get; set; }

    [Required(ErrorMessage = "Choose a start time.")]
    [DataType(DataType.Time)]
    [Display(Name = "Start time")]
    public TimeSpan? StartTime { get; set; }

    [StringLength(120)]
    [Display(Name = "Aquarium type")]
    public string? AquariumType { get; set; }

    [StringLength(1000)]
    [Display(Name = "Customer requirements")]
    public string? Requirements { get; set; }

    [StringLength(1000)]
    [Display(Name = "Internal notes")]
    public string? AdminNotes { get; set; }

    [Range(0, 1_000_000, ErrorMessage = "Enter an amount between 0 and 1,000,000 NPR.")]
    [Display(Name = "Estimated cost (NPR)")]
    public decimal EstimatedCost { get; set; }

    [Display(Name = "Status")]
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Pending;

    /// <summary>Dropdown options, filled by the service before the view renders.</summary>
    public IReadOnlyList<CustomerOptionViewModel> Customers { get; set; } =
        Array.Empty<CustomerOptionViewModel>();

    public IReadOnlyList<ServiceOptionViewModel> Services { get; set; } =
        Array.Empty<ServiceOptionViewModel>();

    public IReadOnlyList<TechnicianOptionViewModel> Technicians { get; set; } =
        Array.Empty<TechnicianOptionViewModel>();
}

public sealed record CustomerOptionViewModel(int Id, string FullName, string PhoneNumber, string City)
{
    public string Label => $"{FullName} · {PhoneNumber} · {City}";
}

public sealed record TechnicianOptionViewModel(string Id, string FullName, string RoleName);

/// <summary>The form a visitor fills in on the public booking page.</summary>
public class PublicBookingFormViewModel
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

    [Required(ErrorMessage = "Choose the service you need.")]
    [Display(Name = "Service")]
    public int? ServiceId { get; set; }

    [StringLength(120)]
    [Display(Name = "Aquarium type")]
    public string? AquariumType { get; set; }

    [StringLength(1000)]
    [Display(Name = "Tell us about the tank")]
    public string? Requirements { get; set; }

    /// <summary>Set when the visitor arrived from a maintenance plan card.</summary>
    public int? MaintenancePlanId { get; set; }

    public string? MaintenancePlanTitle { get; set; }

    /// <summary>Honeypot field. Real visitors never fill it in.</summary>
    [StringLength(200)]
    public string? Website { get; set; }

    public IReadOnlyList<ServiceOptionViewModel> Services { get; set; } =
        Array.Empty<ServiceOptionViewModel>();
}

/// <summary>Shown after a public booking request is stored.</summary>
public class BookingConfirmationViewModel
{
    public string ReferenceNumber { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public string ServiceName { get; init; } = string.Empty;
    public string? MaintenancePlanTitle { get; init; }
    public decimal EstimatedCost { get; init; }
}
