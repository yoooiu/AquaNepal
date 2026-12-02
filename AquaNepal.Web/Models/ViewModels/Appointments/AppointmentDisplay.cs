namespace AquaNepal.Web.Models.ViewModels.Appointments;

/// <summary>
/// Shared display helpers for appointment pages. Views stay simple and every
/// page formats a time or a price the same way.
/// </summary>
public static class AppointmentDisplay
{
    public static string TimeRange(TimeSpan start, TimeSpan end) =>
        $"{start:hh\\:mm} – {end:hh\\:mm}";

    public static string Money(decimal amount) =>
        amount <= 0 ? "Quoted" : "NPR " + amount.ToString("N0");

    public static string Duration(int minutes) => minutes switch
    {
        < 60 => $"{minutes} min",
        60 => "1 hour",
        _ when minutes % 60 == 0 => $"{minutes / 60} hours",
        _ => $"{minutes / 60}h {minutes % 60}m"
    };

    public static string ScopeLabel(string? scope) => scope switch
    {
        "today" => "Today",
        "past" => "Past",
        "all" => "All",
        _ => "Upcoming"
    };
}
