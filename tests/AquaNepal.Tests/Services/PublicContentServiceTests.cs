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
    public void Home_page_shortlist_follows_the_live_catalogue()
    {
        // Only these two are active in the catalogue, so the home page may show
        // no other service even though the marketing copy lists eight.
        var home = _service.GetHomePage(new[] { "aquarium-installation", "aquascaping" });

        Assert.Equal(
            new[] { "aquarium-installation", "aquascaping" },
            home.FeaturedServices.Select(service => service.Slug));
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

        Assert.Equal(8, categories.Count);
        Assert.Contains(categories, category => category.Name.Contains("Aquariums"));
        Assert.Contains(categories, category => category.Name == "Filter Media");
        Assert.DoesNotContain(categories, category => category.Name.Contains("Pumps"));
        Assert.DoesNotContain(categories, category => category.Name.Contains("Heater"));
        Assert.DoesNotContain(categories, category => category.Name.Contains("Water"));
    }

    [Fact]
    public void Product_categories_have_a_local_photo()
    {
        var categories = _service.GetProductCategories();

        Assert.All(categories, category =>
            Assert.StartsWith("/images/products/", category.ImagePath));
    }

    [Fact]
    public void Featured_shelf_items_have_a_name_spec_price_and_photo()
    {
        var featured = _service.GetFeaturedProducts();

        Assert.Equal(4, featured.Count);
        Assert.All(featured, item =>
        {
            Assert.False(string.IsNullOrWhiteSpace(item.Name));
            Assert.False(string.IsNullOrWhiteSpace(item.Specification));
            Assert.StartsWith("From NPR ", item.Price);
            Assert.StartsWith("/images/products/", item.ImagePath);
        });
    }
}
