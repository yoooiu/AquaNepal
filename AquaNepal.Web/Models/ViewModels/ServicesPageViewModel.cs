using AquaNepal.Web.Models.ViewModels.Services;

namespace AquaNepal.Web.Models.ViewModels;

/// <summary>The public Services page: the bookable services and the plan cards.</summary>
public class ServicesPageViewModel
{
    public IReadOnlyList<ServiceItemViewModel> Services { get; init; } =
        Array.Empty<ServiceItemViewModel>();

    public IReadOnlyList<MaintenancePlanItemViewModel> MaintenancePlans { get; init; } =
        Array.Empty<MaintenancePlanItemViewModel>();
}
