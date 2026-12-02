using System.ComponentModel.DataAnnotations;

namespace AquaNepal.Web.Models.ViewModels.Customers;

/// <summary>
/// Used by both the create and the edit form. <see cref="Id"/> is null while
/// creating a customer and set while editing an existing one.
/// </summary>
public class CustomerFormViewModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Enter the customer's name.")]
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

    [StringLength(250)]
    [Display(Name = "Address")]
    public string? Address { get; set; }

    [Required(ErrorMessage = "Enter a city.")]
    [StringLength(80)]
    [Display(Name = "City")]
    public string City { get; set; } = "Kathmandu";

    [StringLength(1000)]
    [Display(Name = "Notes")]
    public string? Notes { get; set; }

    [Display(Name = "Customer is active")]
    public bool IsActive { get; set; } = true;
}
