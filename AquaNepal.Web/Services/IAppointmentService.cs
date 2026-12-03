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
    /// An empty public booking form. Passing a catalogue slug preselects that
    /// service, which is how a services page card pre-fills the booking page.
    /// </summary>
    Task<PublicBookingFormViewModel> NewPublicFormAsync(string? serviceSlug = null);
}
