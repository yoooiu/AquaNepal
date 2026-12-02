using System.ComponentModel.DataAnnotations;

namespace AquaNepal.Web.Models.Entities;

/// <summary>
/// A customer of the business. Appointments, aquariums and invoices added in
/// later phases will point back at this record.
/// </summary>
public class Customer
{
    public int Id { get; set; }

    [Required]
    [StringLength(150)]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    /// <summary>
    /// The main way we reach a customer in Nepal, so it is required. Stored in
    /// a readable, normalised form (for example 9800000001).
    /// </summary>
    [Required]
    [StringLength(20)]
    [Display(Name = "Phone number")]
    public string PhoneNumber { get; set; } = string.Empty;

    /// <summary>
    /// The comparison key for the same number (for example 9779800000001), so
    /// "+977 98-0000-0001" and "980000000 1" are recognised as one customer.
    /// </summary>
    [StringLength(20)]
    public string PhoneNormalized { get; set; } = string.Empty;

    [StringLength(256)]
    [Display(Name = "Email address")]
    public string? Email { get; set; }

    [StringLength(250)]
    [Display(Name = "Address")]
    public string? Address { get; set; }

    [StringLength(80)]
    [Display(Name = "City")]
    public string City { get; set; } = "Kathmandu";

    [StringLength(1000)]
    [Display(Name = "Notes")]
    public string? Notes { get; set; }

    [Display(Name = "Customer is active")]
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }
}
