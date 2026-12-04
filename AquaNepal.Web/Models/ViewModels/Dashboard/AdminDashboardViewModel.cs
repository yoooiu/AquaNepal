namespace AquaNepal.Web.Models.ViewModels.Dashboard;

/// <summary>
/// Everything the dashboard shows. Every value is queried from SQL Server —
/// nothing on this page is hard-coded.
/// </summary>
public class AdminDashboardViewModel
{
    public int TotalStaff { get; init; }
    public int ActiveStaff { get; init; }

    // Shop metrics
    public int TotalProducts { get; init; }
    public int TotalAvailableStock { get; init; }
    public int LowStockProducts { get; init; }
    public int OutOfStockProducts { get; init; }
    public int TotalOrders { get; init; }
    public int PendingOrders { get; init; }
    public int AdministratorCount { get; init; }
    public int NewStaffThisMonth { get; init; }
    public int UnassignedRoles { get; init; }

    public IReadOnlyList<RoleCountViewModel> RoleBreakdown { get; init; } = Array.Empty<RoleCountViewModel>();
    public IReadOnlyList<MonthlyCountViewModel> MonthlyRegistrations { get; init; } = Array.Empty<MonthlyCountViewModel>();
    public IReadOnlyList<RecentAccountViewModel> RecentAccounts { get; init; } = Array.Empty<RecentAccountViewModel>();

    public DateTime GeneratedAt { get; init; } = DateTime.Now;
}

public record RoleCountViewModel(string Role, int Count);

public record MonthlyCountViewModel(string Month, int Count);

public record RecentAccountViewModel(string FullName, string Email, string Role, bool IsActive, DateTime CreatedAt);

