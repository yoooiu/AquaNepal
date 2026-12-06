using AquaNepal.Web.Models.ViewModels.Services;

namespace AquaNepal.Web.Services;

/// <summary>
/// The maintenance plans advertised on the public Services page. The plans are
/// managed in the admin area, so the public section is content rather than
/// hard-coded copy.
/// </summary>
public interface IMaintenancePlanService
{
    Task<IReadOnlyList<MaintenancePlanItemViewModel>> GetAllAsync();

    Task<MaintenancePlanFormViewModel?> GetForEditAsync(int id);

    Task<ServiceResult> CreateAsync(MaintenancePlanFormViewModel model);

    Task<ServiceResult> UpdateAsync(MaintenancePlanFormViewModel model);

    Task<ServiceResult> DeleteAsync(int id);
}
