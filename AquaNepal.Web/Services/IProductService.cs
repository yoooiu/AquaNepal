using AquaNepal.Web.Models.ViewModels.Products;

namespace AquaNepal.Web.Services;

/// <summary>
/// The shop catalogue and its stock ledger: what is for sale, what is on the
/// shelf, and every purchase, sale or correction that changed that number.
/// </summary>
public interface IProductService
{
    Task<ShopPageViewModel> GetShopAsync(string? categorySlug, string? query = null);

    Task<ProductPageViewModel?> GetShopProductAsync(string slug, OrderFormViewModel? form = null);

    Task<AdminProductListViewModel> SearchAsync(AdminProductFilter filter);

    Task<IReadOnlyList<ProductCategoryOptionViewModel>> GetCategoriesAsync();

    Task<ProductFormViewModel?> GetForEditAsync(int id);

    Task<ServiceResult> CreateAsync(ProductFormViewModel model);

    Task<ServiceResult> UpdateAsync(ProductFormViewModel model);

    Task<ServiceResult> SetActiveAsync(int id, bool isActive);

    /// <summary>
    /// Removes a product that has never been ordered. Products with order
    /// history cannot be deleted because that history must stay intact.
    /// </summary>
    Task<ServiceResult> DeleteAsync(int id);

    Task<StockAdjustmentViewModel?> GetStockAsync(int id);

    Task<ServiceResult> AdjustStockAsync(StockAdjustmentViewModel model, string? userId);
}
