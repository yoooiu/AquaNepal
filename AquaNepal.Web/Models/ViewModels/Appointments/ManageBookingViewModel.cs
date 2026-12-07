using System.ComponentModel.DataAnnotations;

namespace AquaNepal.Web.Models.ViewModels.Appointments;

/// <summary>
/// The self-service booking page: the reference and phone number are checked
/// against the booking, so no account is needed to look it up or cancel it.
/// </summary>
public class ManageBookingViewModel
{
    [Required(ErrorMessage = "Enter your booking reference.")]
    [StringLength(30)]
    [Display(Name = "Booking reference")]
    public string Reference { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter the phone number you booked with.")]
    [StringLength(20)]
    [Display(Name = "Phone number")]
    public string PhoneNumber { get; set; } = string.Empty;

    /// <summary>True once the visitor has submitted a lookup.</summary>
    public bool Searched { get; set; }

    public PublicBookingViewModel? Booking { get; set; }
}
