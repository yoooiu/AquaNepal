using AquaNepal.Web.Models.ViewModels;

namespace AquaNepal.Web.Services;

/// <summary>
/// Supplies the public website content. Controllers depend on this interface
/// so the source of the data can change without touching the views.
/// </summary>
public interface IPublicContentService
{
    /// <summary>
    /// The home page content. The featured services are taken from the live
    /// catalogue: pass the active service slugs so paused services stay off the
    /// home page, or null to show the catalogue shortlist unfiltered.
    /// </summary>
    HomeViewModel GetHomePage(IReadOnlyCollection<string>? activeServiceSlugs = null);

    IReadOnlyList<ServiceItemViewModel> GetServices();

    IReadOnlyList<ProductCategoryViewModel> GetProductCategories();

    IReadOnlyList<FeaturedProductViewModel> GetFeaturedProducts();

    IReadOnlyList<GalleryItemViewModel> GetGallery();

    IReadOnlyList<FaqItemViewModel> GetFaqs();
}
