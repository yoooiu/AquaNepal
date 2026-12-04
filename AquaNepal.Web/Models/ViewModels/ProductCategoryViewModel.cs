namespace AquaNepal.Web.Models.ViewModels;

/// <summary>A product category shown on the public website.</summary>
public record ProductCategoryViewModel(
    string Name,
    string Description,
    string Icon,
    string Examples,
    string ImagePath);

/// <summary>An item shown in the "On the shelf this week" strip.</summary>
public record FeaturedProductViewModel(
    string Name,
    string Specification,
    string Price,
    string ImagePath);

/// <summary>Everything the products page renders.</summary>
public class ProductsPageViewModel
{
    public IReadOnlyList<ProductCategoryViewModel> Categories { get; init; } =
        Array.Empty<ProductCategoryViewModel>();

    public IReadOnlyList<FeaturedProductViewModel> Featured { get; init; } =
        Array.Empty<FeaturedProductViewModel>();
}
