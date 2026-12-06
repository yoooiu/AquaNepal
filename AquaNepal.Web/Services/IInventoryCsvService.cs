using AquaNepal.Web.Models.ViewModels.Products;

namespace AquaNepal.Web.Services;

public interface IInventoryCsvService
{
    Task<byte[]> ExportAsync();

    Task<InventoryImportResult> ImportAsync(Stream stream);
}
