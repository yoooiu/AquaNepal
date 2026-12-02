namespace AquaNepal.Web.Models.ViewModels.Staff;

/// <summary>One staff login account as shown in the staff table.</summary>
public class StaffUserViewModel
{
    public string Id { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? PhoneNumber { get; init; }
    public string Role { get; init; } = string.Empty;
    public bool IsActive { get; init; }
    public DateTime CreatedAt { get; init; }
}
