using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels;
using AquaNepal.Web.Models.ViewModels.Content;

namespace AquaNepal.Web.Services;

public interface IContentService
{
    Task<IReadOnlyList<ContentEntryListItemViewModel>> GetForAdminAsync(ContentKind kind);

    Task<ContentEntryFormViewModel> NewFormAsync(ContentKind kind);

    Task<ContentEntryFormViewModel?> GetForEditAsync(ContentKind kind, int id);

    Task<ServiceResult> CreateAsync(ContentEntryFormViewModel model);

    Task<ServiceResult> UpdateAsync(ContentEntryFormViewModel model);

    Task<ServiceResult> DeleteAsync(ContentKind kind, int id);

    Task<ServiceResult> SetPublishedAsync(ContentKind kind, int id, bool isPublished);

    Task<IReadOnlyList<GalleryItemViewModel>> GetGalleryAsync();

    Task<IReadOnlyList<FaqItemViewModel>> GetFaqsAsync();

    Task<IReadOnlyList<TestimonialViewModel>> GetTestimonialsAsync();

    Task<ProductReviewsViewModel> GetProductReviewsAsync(int productId);

    Task<ServiceResult> SubmitReviewAsync(string productSlug, ProductReviewFormViewModel model);

    Task<IReadOnlyList<AdminProductReviewViewModel>> GetReviewsForAdminAsync(bool? approved);

    Task<ServiceResult> SetReviewApprovedAsync(int id, bool isApproved);

    Task<ServiceResult> DeleteReviewAsync(int id);
}
