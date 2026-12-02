namespace AquaNepal.Web.Models.ViewModels.Customers;

/// <summary>Everything shown on a single customer's profile page.</summary>
public class CustomerProfileViewModel
{
    public int Id { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
    public string? Email { get; init; }
    public string? Address { get; init; }
    public string City { get; init; } = string.Empty;
    public string? Notes { get; init; }
    public bool IsActive { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }
}
