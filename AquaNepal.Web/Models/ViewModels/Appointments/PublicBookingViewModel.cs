using AquaNepal.Web.Models.Entities;

namespace AquaNepal.Web.Models.ViewModels.Appointments;

/// <summary>
/// A booking as its customer sees it on the manage page: enough to recognise
/// the visit, with a cancel option only while the status still allows it.
/// </summary>
public class PublicBookingViewModel
{
    public string ReferenceNumber { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public string ServiceName { get; init; } = string.Empty;
    public string? MaintenancePlanTitle { get; init; }
    public AppointmentStatus Status { get; init; }
    public DateOnly? AppointmentDate { get; init; }
    public TimeSpan? StartTime { get; init; }
    public TimeSpan? EndTime { get; init; }
    public decimal EstimatedCost { get; init; }
    public string PhoneNumber { get; init; } = string.Empty;

    public bool IsScheduled => AppointmentDate is not null && StartTime is not null;

    public bool CanCancel => AppointmentStatusRules.CanTransition(Status, AppointmentStatus.Cancelled);

    public string When => IsScheduled
        ? $"{AppointmentDate:dddd d MMMM yyyy} · {StartTime:hh\\:mm}{(EndTime is null ? string.Empty : $"–{EndTime:hh\\:mm}")}"
        : "To be scheduled — we will call you";
}
