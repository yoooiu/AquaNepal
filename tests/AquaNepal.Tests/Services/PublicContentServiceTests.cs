using AquaNepal.Web.Services;

namespace AquaNepal.Tests.Services;

public class PublicContentServiceTests
{
    private readonly PublicContentService _service = new();

    [Fact]
    public void Home_page_is_fully_populated()
    {
        var home = _service.GetHomePage();

        Assert.Equal(6, home.FeaturedServices.Count);
        Assert.Equal(3, home.FeaturedCategories.Count);
        Assert.Equal(3, home.Testimonials.Count);
        Assert.Equal(4, home.Stats.Count);
        Assert.NotEmpty(home.TrustPoints);
    }

    [Fact]
    public void Every_service_has_a_title_description_and_price()
    {
        var services = _service.GetServices();

        Assert.Equal(8, services.Count);
        Assert.All(services, service =>
        {
            Assert.False(string.IsNullOrWhiteSpace(service.Title));
            Assert.False(string.IsNullOrWhiteSpace(service.Description));
            Assert.False(string.IsNullOrWhiteSpace(service.Icon));
            Assert.False(string.IsNullOrWhiteSpace(service.StartingPrice));
        });
    }

    [Fact]
    public void Gallery_images_point_at_local_assets()
    {
        var gallery = _service.GetGallery();

        Assert.Equal(6, gallery.Count);
        Assert.All(gallery, item => Assert.StartsWith("/images/", item.ImagePath));
    }

    [Fact]
    public void Faqs_have_a_question_and_answer()
    {
        var faqs = _service.GetFaqs();

        Assert.Equal(8, faqs.Count);
        Assert.All(faqs, faq =>
        {
            Assert.False(string.IsNullOrWhiteSpace(faq.Question));
            Assert.False(string.IsNullOrWhiteSpace(faq.Answer));
        });
    }

    [Fact]
    public void Product_categories_cover_the_documented_range()
    {
        var categories = _service.GetProductCategories();

        Assert.Equal(11, categories.Count);
        Assert.Contains(categories, category => category.Name.Contains("Aquariums"));
        Assert.Contains(categories, category => category.Name.Contains("Water"));
    }
}
