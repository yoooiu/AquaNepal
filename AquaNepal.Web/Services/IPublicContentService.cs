using AquaNepal.Web.Models.ViewModels;

namespace AquaNepal.Web.Services;

/// <summary>
/// Supplies the public website content. Controllers depend on this interface
/// so the source of the data can change without touching the views.
/// </summary>
public interface IPublicContentService
{
    HomeViewModel GetHomePage();

    IReadOnlyList<ServiceItemViewModel> GetServices();

    IReadOnlyList<ProductCategoryViewModel> GetProductCategories();

    IReadOnlyList<FeaturedProductViewModel> GetFeaturedProducts();

    IReadOnlyList<GalleryItemViewModel> GetGallery();

    IReadOnlyList<FaqItemViewModel> GetFaqs();
}
