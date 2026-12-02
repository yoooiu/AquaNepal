using AquaNepal.Web.Models.ViewModels.Staff;

namespace AquaNepal.Web.Services;

/// <summary>
/// Manages staff login accounts. Controllers depend on this interface so the
/// Identity details stay out of the HTTP layer.
/// </summary>
public interface IStaffService
{
    Task<IReadOnlyList<StaffUserViewModel>> GetAllAsync();

    Task<StaffUserViewModel?> GetByIdAsync(string id);

    Task<ServiceResult> CreateAsync(CreateStaffViewModel model);

    Task<ServiceResult> UpdateAsync(EditStaffViewModel model);

    Task<ServiceResult> SetActiveAsync(string id, bool isActive);
}
