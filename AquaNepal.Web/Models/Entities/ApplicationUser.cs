using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace AquaNepal.Web.Models.Entities;

/// <summary>
/// A login account for AquaNepal staff. Role membership is assigned through
/// ASP.NET Core Identity (Admin, Manager, Staff, Technician, Receptionist).
/// </summary>
public class ApplicationUser : IdentityUser
{
    [Required]
    [StringLength(150)]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    [Display(Name = "Account active")]
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
