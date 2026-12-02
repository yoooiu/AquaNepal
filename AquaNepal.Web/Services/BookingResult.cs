using AquaNepal.Web.Models.ViewModels.Appointments;

namespace AquaNepal.Web.Services;

/// <summary>
/// Outcome of a public booking request. A failed request carries the validation
/// messages the form should show; a successful one carries the reference number
/// and details for the confirmation page.
/// </summary>
public class BookingResult
{
    private BookingResult(
        bool succeeded,
        IReadOnlyList<string> errors,
        BookingConfirmationViewModel? confirmation)
    {
        Succeeded = succeeded;
        Errors = errors;
        Confirmation = confirmation;
    }

    public bool Succeeded { get; }
    public IReadOnlyList<string> Errors { get; }
    public BookingConfirmationViewModel? Confirmation { get; }

    public static BookingResult Ok(BookingConfirmationViewModel confirmation) =>
        new(true, Array.Empty<string>(), confirmation);

    public static BookingResult Fail(string error) =>
        new(false, new[] { error }, null);

    public static BookingResult Fail(IEnumerable<string> errors) =>
        new(false, errors.ToList(), null);
}
