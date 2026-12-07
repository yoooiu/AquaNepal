using AquaNepal.Web.Models.ViewModels.Content;

namespace AquaNepal.Web.Models.ViewModels;

/// <summary>
/// The public testimonials page: approved product reviews and published
/// feedback in one place, so visitors can see the whole record of a customer's
/// experience instead of a single quote on the home page.
/// </summary>
public class ReviewsPageViewModel
{
    public IReadOnlyList<PublicReviewViewModel> ProductReviews { get; init; } =
        Array.Empty<PublicReviewViewModel>();

    public IReadOnlyList<TestimonialViewModel> Testimonials { get; init; } =
        Array.Empty<TestimonialViewModel>();

    public int TotalCount => ProductReviews.Count + Testimonials.Count;

    public double AverageRating
    {
        get
        {
            var ratings = ProductReviews.Select(review => review.Rating)
                .Concat(Testimonials.Select(testimonial => testimonial.Rating))
                .ToList();

            return ratings.Count == 0 ? 0 : Math.Round(ratings.Average(), 1);
        }
    }
}

/// <summary>One approved product review, shaped for the public site.</summary>
public class PublicReviewViewModel
{
    public string Name { get; init; } = string.Empty;
    public int Rating { get; init; }
    public string Comment { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
    public string ProductName { get; init; } = string.Empty;
    public string ProductSlug { get; init; } = string.Empty;
}
