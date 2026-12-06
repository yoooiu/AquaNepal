namespace AquaNepal.Web.Models.ViewModels.Products;

public class InventoryImportResult
{
    public int Created { get; set; }
    public int Updated { get; set; }
    public List<string> Errors { get; } = new();

    public bool Succeeded => Errors.Count == 0;
}

public class InventoryImportViewModel
{
    public IFormFile? File { get; set; }
    public InventoryImportResult? Result { get; set; }
}

public class LowStockDigestViewModel
{
    public AdminProductListViewModel Products { get; init; } = new();
    public string Recipient { get; init; } = string.Empty;
    public bool EmailConfigured { get; init; }
}
