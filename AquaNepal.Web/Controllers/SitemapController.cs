using System.Text;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace AquaNepal.Web.Controllers;

/// <summary>
/// A small, always-current sitemap so search engines discover the shop and
/// every product page without anyone maintaining a static file by hand.
/// </summary>
public class SitemapController : Controller
{
    private readonly IProductService _products;

    public SitemapController(IProductService products)
    {
        _products = products;
    }

    [HttpGet("/sitemap.xml")]
    [ResponseCache(Duration = 3600, Location = ResponseCacheLocation.Any)]
    public async Task<IActionResult> Index()
    {
        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        var shop = await _products.GetShopAsync(null);

        var urls = new List<string>
        {
            "/",
            "/Pages/About",
            "/Pages/Services",
            "/products",
            "/Pages/Gallery",
            "/Pages/Faq",
            "/Pages/Contact",
            "/Pages/Reviews",
            "/Pages/BookAppointment",
            "/custom-quote"
        };

        urls.AddRange(shop.Categories.Select(category => $"/products?category={Uri.EscapeDataString(category.Slug)}"));
        urls.AddRange(shop.Products.Select(product => $"/products/{Uri.EscapeDataString(product.Slug)}"));

        var xml = new StringBuilder();
        xml.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        xml.AppendLine("<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">");

        foreach (var url in urls.Distinct())
        {
            xml.AppendLine("  <url>");
            xml.Append("    <loc>").Append(baseUrl).Append(url).AppendLine("</loc>");
            xml.AppendLine("  </url>");
        }

        xml.AppendLine("</urlset>");

        return Content(xml.ToString(), "application/xml", Encoding.UTF8);
    }
}
