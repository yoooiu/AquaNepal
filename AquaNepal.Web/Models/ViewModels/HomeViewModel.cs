namespace AquaNepal.Web.Models.ViewModels;

/// <summary>Everything the public home page needs to render.</summary>
public class HomeViewModel
{
    public IReadOnlyList<ServiceItemViewModel> FeaturedServices { get; init; } = Array.Empty<ServiceItemViewModel>();
    public IReadOnlyList<ProductCategoryViewModel> FeaturedCategories { get; init; } = Array.Empty<ProductCategoryViewModel>();
    /// <summary>
    /// The fallback marketing quotes, replaced at render time by the reviews
    /// staff have published from the feedback queue.
    /// </summary>
    public IReadOnlyList<TestimonialViewModel> Testimonials { get; set; } = Array.Empty<TestimonialViewModel>();
    public IReadOnlyList<StatViewModel> Stats { get; init; } = Array.Empty<StatViewModel>();
    public IReadOnlyList<string> TrustPoints { get; init; } = Array.Empty<string>();
}

/// <summary>A headline number with a caption.</summary>
public record StatViewModel(string Value, string Label);

/// <summary>A customer review shown on the home page.</summary>
public record TestimonialViewModel(string Quote, string CustomerName, string Location, int Rating);
