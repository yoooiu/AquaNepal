using System.Net;
using System.Text;
using AquaNepal.Web.Data;
using AquaNepal.Web.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AquaNepal.Tests.Integration;

/// <summary>
/// Covers the follow-up features end to end: the custom quote funnel, the
/// managed gallery copy, the CSV inventory round trip and the new back-office
/// screens.
/// </summary>
public class FollowUpFeaturesTests : IClassFixture<AquaNepalWebAppFactory>
{
    private readonly AquaNepalWebAppFactory _factory;

    public FollowUpFeaturesTests(AquaNepalWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task A_quote_request_is_saved_and_can_be_worked_in_the_admin_area()
    {
        using var client = _factory.CreateTestClient();

        var token = await client.GetAntiforgeryTokenAsync("/custom-quote");
        var guard = await client.GetFormGuardTokenAsync("/custom-quote");
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["FullName"] = "Integration Quote",
            ["PhoneNumber"] = "9800000000",
            ["Email"] = "quote@example.com",
            ["City"] = "Lalitpur",
            ["ProjectType"] = "Restaurant aquarium",
            ["Dimensions"] = "6 ft x 2 ft x 2 ft",
            ["BudgetRange"] = "NPR 100,000 – 250,000",
            ["SiteVisit"] = "true",
            ["Details"] = "A display tank behind the bar with a sump room.",
            ["__formGuard"] = guard,
            ["__RequestVerificationToken"] = token
        });

        var response = await client.PostAsync("/custom-quote", form);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        QuoteRequest quote;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            quote = await db.QuoteRequests.AsNoTracking()
                .SingleAsync(entry => entry.FullName == "Integration Quote");

            Assert.Equal(QuoteStatus.New, quote.Status);
            Assert.True(quote.SiteVisit);
            Assert.StartsWith("CQ-", quote.ReferenceNumber);
        }

        await client.SignInAsync(AquaNepalWebAppFactory.AdminEmail, AquaNepalWebAppFactory.AdminPassword);

        var details = await client.GetAsync($"/Admin/Quotes/Details/{quote.Id}");
        Assert.Equal(HttpStatusCode.OK, details.StatusCode);
        Assert.Contains("Integration Quote", await details.Content.ReadAsStringAsync());

        var updateToken = await client.GetAntiforgeryTokenAsync($"/Admin/Quotes/Details/{quote.Id}");
        using var updateForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Quote.Id"] = quote.Id.ToString(),
            ["Status"] = nameof(QuoteStatus.Quoted),
            ["AdminNotes"] = "Visited and sent a quote.",
            ["__RequestVerificationToken"] = updateToken
        });

        var update = await client.PostAsync("/Admin/Quotes/Update", updateForm);
        Assert.Equal(HttpStatusCode.Redirect, update.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var updated = await db.QuoteRequests.AsNoTracking().SingleAsync(entry => entry.Id == quote.Id);

            Assert.Equal(QuoteStatus.Quoted, updated.Status);
            Assert.Equal("Visited and sent a quote.", updated.AdminNotes);
        }
    }

    [Fact]
    public async Task Gallery_content_created_in_the_admin_area_appears_on_the_public_page()
    {
        using var client = _factory.CreateTestClient();
        await client.SignInAsync(AquaNepalWebAppFactory.AdminEmail, AquaNepalWebAppFactory.AdminPassword);

        var title = "Test gallery " + Guid.NewGuid().ToString("N")[..8];

        var token = await client.GetAntiforgeryTokenAsync("/Admin/Content/Create?kind=Gallery");
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Kind"] = nameof(ContentKind.Gallery),
            ["Title"] = title,
            ["Body"] = "A planted tank photographed for the gallery.",
            ["ImagePath"] = "/images/test-gallery.jpg",
            ["SortOrder"] = "99",
            ["IsPublished"] = "true",
            ["__RequestVerificationToken"] = token
        });

        var created = await client.PostAsync("/Admin/Content/Create", form);
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);

        var gallery = await client.GetAsync("/Pages/Gallery");
        Assert.Equal(HttpStatusCode.OK, gallery.StatusCode);
        var html = await gallery.Content.ReadAsStringAsync();
        Assert.Contains(title, html);

        int entryId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            entryId = await db.ContentEntries
                .Where(entry => entry.Title == title)
                .Select(entry => entry.Id)
                .SingleAsync();
        }

        var deleteToken = await client.GetAntiforgeryTokenAsync("/Admin/Content?kind=Gallery");
        using var deleteForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["id"] = entryId.ToString(),
            ["kind"] = nameof(ContentKind.Gallery),
            ["__RequestVerificationToken"] = deleteToken
        });

        var deleted = await client.PostAsync("/Admin/Content/Delete", deleteForm);
        Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);

        html = await (await client.GetAsync("/Pages/Gallery")).Content.ReadAsStringAsync();
        Assert.DoesNotContain(title, html);
    }

    [Fact]
    public async Task Inventory_csv_export_and_import_round_trip_stock()
    {
        using var client = _factory.CreateTestClient();
        await client.SignInAsync(AquaNepalWebAppFactory.AdminEmail, AquaNepalWebAppFactory.AdminPassword);

        var export = await client.GetAsync("/Admin/Inventory/Export");
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        var csv = await export.Content.ReadAsStringAsync();
        Assert.Contains("Slug,Name,Category", csv);

        Product product;
        string categoryName;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            product = await db.Products.Include(entry => entry.Category).AsNoTracking().FirstAsync();
            categoryName = product.Category!.Name;
        }

        var newStock = product.StockQuantity + 7;
        var importCsv = new StringBuilder()
            .AppendLine("Slug,Name,Category,Price,Description,StockQuantity,LowStockThreshold,Sku,IsActive")
            .AppendLine($"{product.Slug},{product.Name},{categoryName},{product.Price},,{newStock},{product.LowStockThreshold},{product.Sku},true")
            .ToString();

        var token = await client.GetAntiforgeryTokenAsync("/Admin/Inventory/Import");
        using var form = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" }
        };
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(importCsv));
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/csv");
        form.Add(file, "File", "inventory.csv");

        var imported = await client.PostAsync("/Admin/Inventory/Import", form);
        Assert.Equal(HttpStatusCode.Redirect, imported.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var updated = await db.Products.AsNoTracking().SingleAsync(entry => entry.Id == product.Id);

            Assert.Equal(newStock, updated.StockQuantity);
            Assert.Equal(product.Description, updated.Description);
        }
    }

    [Fact]
    public async Task New_back_office_screens_render_for_an_administrator()
    {
        using var client = _factory.CreateTestClient();
        await client.SignInAsync(AquaNepalWebAppFactory.AdminEmail, AquaNepalWebAppFactory.AdminPassword);

        var urls = new[]
        {
            "/Admin/Quotes",
            "/Admin/Content?kind=Gallery",
            "/Admin/Content?kind=Faq",
            "/Admin/Content?kind=Testimonial",
            "/Admin/Content/Create?kind=Gallery",
            "/Admin/Reviews",
            "/Admin/StockAlerts",
            "/Admin/Audit",
            "/Admin/Inventory/Import",
            "/Admin/Inventory/LowStock"
        };

        foreach (var url in urls)
        {
            var response = await client.GetAsync(url);
            Assert.True(
                response.StatusCode == HttpStatusCode.OK,
                $"{url} returned {(int)response.StatusCode}.");
        }
    }
}
