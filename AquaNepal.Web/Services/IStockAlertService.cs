using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Products;

namespace AquaNepal.Web.Services;

public interface IStockAlertService
{
    Task<ServiceResult> RequestAsync(StockAlertFormViewModel model);

    Task<IReadOnlyList<AdminStockAlertViewModel>> GetForAdminAsync();

    Task<ServiceResult> DeleteAsync(int id);

    /// <summary>
    /// Sends an email to every waiting alert for a product that has just come
    /// back into stock and marks the ones that were actually sent.
    /// </summary>
    Task<ServiceResult> NotifyRestockedAsync(Product product);
}
