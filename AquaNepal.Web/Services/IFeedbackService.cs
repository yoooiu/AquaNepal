using AquaNepal.Web.Models.ViewModels;
using AquaNepal.Web.Models.ViewModels.Feedback;

namespace AquaNepal.Web.Services;

/// <summary>
/// Customer reviews: accepting them from the public page, moderating them in the
/// back office and handing the published ones to the home page.
/// </summary>
public interface IFeedbackService
{
    Task<ServiceResult> SubmitAsync(FeedbackFormViewModel model);

    Task<FeedbackListViewModel> SearchAsync(FeedbackFilter filter);

    Task<ServiceResult> SetPublishedAsync(int id, bool isPublished);

    /// <summary>
    /// The newest published reviews, shaped for the home page. An empty list
    /// means nothing has been approved yet.
    /// </summary>
    Task<IReadOnlyList<TestimonialViewModel>> GetPublishedTestimonialsAsync(int limit = 3);
}
