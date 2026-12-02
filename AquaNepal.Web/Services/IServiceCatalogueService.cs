using AquaNepal.Web.Models.ViewModels.Services;

namespace AquaNepal.Web.Services;

/// <summary>
/// The services the business sells. Appointments pick a service from this
/// catalogue, so the price and duration rules live in one place.
/// </summary>
public interface IServiceCatalogueService
{
    Task<ServiceListViewModel> SearchAsync(string? query, bool includeInactive);

    Task<IReadOnlyList<ServiceOptionViewModel>> GetActiveOptionsAsync();

    Task<ServiceFormViewModel?> GetForEditAsync(int id);

    Task<ServiceResult> CreateAsync(ServiceFormViewModel model);

    Task<ServiceResult> UpdateAsync(ServiceFormViewModel model);

    Task<ServiceResult> SetActiveAsync(int id, bool isActive);
}
