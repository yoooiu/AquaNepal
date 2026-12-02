namespace AquaNepal.Web.Models.Entities;

/// <summary>
/// The life cycle of a booking: a request arrives as Pending, a receptionist
/// confirms it, the technician starts and finishes the visit. Cancelled and
/// Rejected bookings stay on record so the history is never lost.
/// </summary>
public enum AppointmentStatus
{
    Pending = 0,
    Confirmed = 1,
    InProgress = 2,
    Completed = 3,
    Cancelled = 4,
    Rejected = 5
}

/// <summary>
/// The single place that decides which status changes are allowed and how a
/// status is displayed. Keeping it here means the service, the controllers and
/// the views can never disagree.
/// </summary>
public static class AppointmentStatusRules
{
    private static readonly IReadOnlyDictionary<AppointmentStatus, AppointmentStatus[]> AllowedTransitions =
        new Dictionary<AppointmentStatus, AppointmentStatus[]>
        {
            [AppointmentStatus.Pending] = new[]
            {
                AppointmentStatus.Confirmed,
                AppointmentStatus.Cancelled,
                AppointmentStatus.Rejected
            },
            [AppointmentStatus.Confirmed] = new[]
            {
                AppointmentStatus.InProgress,
                AppointmentStatus.Completed,
                AppointmentStatus.Cancelled
            },
            [AppointmentStatus.InProgress] = new[] { AppointmentStatus.Completed },
            [AppointmentStatus.Completed] = Array.Empty<AppointmentStatus>(),
            [AppointmentStatus.Cancelled] = Array.Empty<AppointmentStatus>(),
            [AppointmentStatus.Rejected] = Array.Empty<AppointmentStatus>()
        };

    public static bool CanTransition(AppointmentStatus from, AppointmentStatus to) =>
        AllowedTransitions.TryGetValue(from, out var targets) && targets.Contains(to);

    public static IReadOnlyList<AppointmentStatus> NextStatuses(AppointmentStatus from) =>
        AllowedTransitions.TryGetValue(from, out var targets)
            ? targets
            : Array.Empty<AppointmentStatus>();

    public static string Label(AppointmentStatus status) => status switch
    {
        AppointmentStatus.Pending => "Pending",
        AppointmentStatus.Confirmed => "Confirmed",
        AppointmentStatus.InProgress => "In progress",
        AppointmentStatus.Completed => "Completed",
        AppointmentStatus.Cancelled => "Cancelled",
        AppointmentStatus.Rejected => "Rejected",
        _ => status.ToString()
    };

    public static string CssClass(AppointmentStatus status) => status switch
    {
        AppointmentStatus.Pending => "is-pending",
        AppointmentStatus.Confirmed => "is-confirmed",
        AppointmentStatus.InProgress => "is-inprogress",
        AppointmentStatus.Completed => "is-completed",
        AppointmentStatus.Cancelled => "is-cancelled",
        AppointmentStatus.Rejected => "is-rejected",
        _ => "is-pending"
    };
}
