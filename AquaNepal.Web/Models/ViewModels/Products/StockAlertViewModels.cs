using System.ComponentModel.DataAnnotations;

namespace AquaNepal.Web.Models.ViewModels.Products;

public class StockAlertFormViewModel
{
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(256)]
    [Display(Name = "Email address")]
    public string? Email { get; set; }

    [Phone(ErrorMessage = "Enter a valid phone number.")]
    [StringLength(20)]
    [Display(Name = "Phone number (optional)")]
    public string? Phone { get; set; }

    public int ProductId { get; set; }

    /// <summary>Honeypot field. Real visitors never fill it in.</summary>
    [StringLength(200)]
    public string? Website { get; set; }
}

public class AdminStockAlertViewModel
{
    public int Id { get; init; }
    public string ProductName { get; init; } = string.Empty;
    public string ProductSlug { get; init; } = string.Empty;
    public string? Email { get; init; }
    public string? Phone { get; init; }
    public bool IsNotified { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? NotifiedAt { get; init; }
}
