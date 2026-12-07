using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Appointments;

namespace AquaNepal.Web.Services;

/// <summary>
/// Booking rules for the back office and the public website. Slot conflicts,
/// status changes and customer matching all live here so controllers stay thin.
/// </summary>
public interface IAppointmentService
{
    Task<AppointmentListViewModel> SearchAsync(AppointmentFilter filter);

    Task<AppointmentDetailsViewModel?> GetDetailsAsync(int id);

    Task<AppointmentFormViewModel> NewFormAsync();

    Task<AppointmentFormViewModel?> GetForEditAsync(int id);

    Task<ServiceResult> CreateAsync(AppointmentFormViewModel model);

    Task<ServiceResult> UpdateAsync(AppointmentFormViewModel model);

    Task<ServiceResult> ChangeStatusAsync(int id, AppointmentStatus status);

    Task<BookingResult> CreatePublicBookingAsync(PublicBookingFormViewModel model);

    Task<BookingConfirmationViewModel?> GetConfirmationAsync(string referenceNumber);

    /// <summary>
    /// A booking looked up by the reference and the phone number on it, so a
    /// visitor can check or cancel their own visit without an account.
    /// </summary>
    Task<PublicBookingViewModel?> GetPublicBookingAsync(string referenceNumber, string phoneNumber);

    /// <summary>Cancels a booking the customer owns, while it can still be cancelled.</summary>
    Task<ServiceResult> CancelPublicBookingAsync(string referenceNumber, string phoneNumber);

    /// <summary>
    /// An empty public booking form. Passing a catalogue slug preselects that
    /// service, which is how a services page card pre-fills the booking page.
    /// </summary>
    Task<PublicBookingFormViewModel> NewPublicFormAsync(string? serviceSlug = null, int? planId = null);

    /// <summary>
    /// The slugs of the services that currently accept public bookings. Paused
    /// services are hidden from the public site and the booking dropdown.
    /// </summary>
    Task<IReadOnlyList<string>> GetActiveServiceSlugsAsync();
}
