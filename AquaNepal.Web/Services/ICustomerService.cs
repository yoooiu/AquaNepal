using AquaNepal.Web.Models.ViewModels.Customers;

namespace AquaNepal.Web.Services;

/// <summary>
/// Customer records for the back office: searching, creating, editing and
/// reading a customer's profile. Controllers never query the database directly.
/// </summary>
public interface ICustomerService
{
    Task<CustomerListViewModel> SearchAsync(string? query, int page, int pageSize = 10);

    Task<CustomerProfileViewModel?> GetProfileAsync(int id);

    Task<CustomerFormViewModel?> GetForEditAsync(int id);

    Task<ServiceResult> CreateAsync(CustomerFormViewModel model);

    Task<ServiceResult> UpdateAsync(CustomerFormViewModel model);

    Task<ServiceResult> SetActiveAsync(int id, bool isActive);
}
