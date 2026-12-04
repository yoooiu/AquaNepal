using AquaNepal.Web.Data;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Dashboard;
using AquaNepal.Web.Security;
using Microsoft.EntityFrameworkCore;

namespace AquaNepal.Web.Services;

public class DashboardService : IDashboardService
{
    private readonly ApplicationDbContext _db;

    public DashboardService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<AdminDashboardViewModel> GetOverviewAsync()
    {
        var today = DateTime.UtcNow;
        var startOfMonth = new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var sixMonthsAgo = startOfMonth.AddMonths(-5);

        var users = await _db.Users
            .AsNoTracking()
            .OrderByDescending(user => user.CreatedAt)
            .ToListAsync();

        var roleLookup = await (
            from userRole in _db.UserRoles.AsNoTracking()
            join role in _db.Roles.AsNoTracking() on userRole.RoleId equals role.Id
            select new { userRole.UserId, RoleName = role.Name ?? string.Empty })
            .ToListAsync();

        var roleNamesByUser = roleLookup
            .GroupBy(entry => entry.UserId)
            .ToDictionary(
                group => group.Key,
                group => group.Select(entry => entry.RoleName).OrderBy(name => name).ToList());

        var roleBreakdown = AppRoles.All
            .Select(role => new RoleCountViewModel(
                role,
                roleNamesByUser.Count(entry => entry.Value.Contains(role))))
            .ToList();

        var monthly = new List<MonthlyCountViewModel>();

        for (var month = sixMonthsAgo; month <= startOfMonth; month = month.AddMonths(1))
        {
            var next = month.AddMonths(1);
            var count = users.Count(user => user.CreatedAt >= month && user.CreatedAt < next);
            monthly.Add(new MonthlyCountViewModel(month.ToString("MMM yyyy"), count));
        }

        var recent = users
            .Take(6)
            .Select(user => new RecentAccountViewModel(
                user.FullName,
                user.Email ?? string.Empty,
                roleNamesByUser.TryGetValue(user.Id, out var roles) && roles.Count > 0
                    ? string.Join(", ", roles)
                    : "No role",
                user.IsActive,
                user.CreatedAt))
            .ToList();

        // Shop metrics — queried live from SQL Server, never hard-coded.
        var products = await _db.Products.AsNoTracking().ToListAsync();
        var totalProducts = products.Count;
        var totalAvailableStock = products.Sum(product => product.StockQuantity);
        var lowStockProducts = products.Count(product => product.IsActive && product.StockQuantity <= product.LowStockThreshold && product.StockQuantity > 0);
        var outOfStockProducts = products.Count(product => product.IsActive && product.StockQuantity == 0);

        var totalOrders = await _db.Orders.CountAsync();
        var pendingOrders = await _db.Orders.CountAsync(order => order.Status == OrderStatus.Pending);

        return new AdminDashboardViewModel
        {
            TotalStaff = users.Count,
            ActiveStaff = users.Count(user => user.IsActive),
            AdministratorCount = roleNamesByUser.Count(entry => entry.Value.Contains(AppRoles.Admin)),
            NewStaffThisMonth = users.Count(user => user.CreatedAt >= startOfMonth),
            UnassignedRoles = users.Count(user => !roleNamesByUser.ContainsKey(user.Id) ||
                                                   roleNamesByUser[user.Id].Count == 0),
            RoleBreakdown = roleBreakdown,
            MonthlyRegistrations = monthly,
            RecentAccounts = recent,
            TotalProducts = totalProducts,
            TotalAvailableStock = totalAvailableStock,
            LowStockProducts = lowStockProducts,
            OutOfStockProducts = outOfStockProducts,
            TotalOrders = totalOrders,
            PendingOrders = pendingOrders
        };
    }
}
