using AquaNepal.Web.Models.ViewModels.Dashboard;

namespace AquaNepal.Web.Services;

/// <summary>Builds the admin dashboard from live database queries.</summary>
public interface IDashboardService
{
    Task<AdminDashboardViewModel> GetOverviewAsync();
}
