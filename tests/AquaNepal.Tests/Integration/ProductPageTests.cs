using System.Net;
using AquaNepal.Web.Data;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AquaNepal.Tests.Integration;

/// <summary>
/// Drives the public product page through the real HTTP pipeline: what a
/// visitor sees, the order request it records, and the cases that must not
/// produce an order at all.
/// </summary>
public class ProductPageTests : IClassFixture<AquaNepalWebAppFactory>
{
    private readonly AquaNepalWebAppFactory _factory;

    public ProductPageTests(AquaNepalWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task The_product_page_shows_the_price_stock_and_both_forms()
    {
        using var client = _factory.CreateTestClient();

        var response = await client.GetAsync("/products/led-planted-light-60cm");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("LED Planted Light 60cm", html);
        Assert.Contains("Lighting", html);
        Assert.Contains("A 60 cm LED bar with a full spectrum", html);
        Assert.Contains("NPR", html);
        Assert.Contains("7 in stock", html);
        Assert.Contains("action=\"/cart/add/led-planted-light-60cm\"", html);
        Assert.Contains("action=\"/products/led-planted-light-60cm/order\"", html);
        Assert.Contains("Request this order", html);
    }

    [Fact]
    public async Task A_product_page_suggests_other_products_from_the_same_category()
    {
        using var client = _factory.CreateTestClient();

        var response = await client.GetAsync("/products/neon-tetra");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("You might also need", html);
        Assert.Contains("Guppy Pair", html);
        Assert.Contains("/products/guppy-pair", html);
        Assert.DoesNotContain("Neon Tetra</h3>", html);
    }

    [Fact]
    public async Task The_products_page_renders_search_bar_and_filters_by_query()
    {
        using var client = _factory.CreateTestClient();

        var allResponse = await client.GetAsync("/products");
        Assert.Equal(HttpStatusCode.OK, allResponse.StatusCode);

        var allHtml = await allResponse.Content.ReadAsStringAsync();
        Assert.Contains("id=\"productSearch\"", allHtml);
        Assert.Contains("data-search-text=", allHtml);
        Assert.Contains("Neon Tetra", allHtml);

        var filteredResponse = await client.GetAsync("/products?q=neon");
        Assert.Equal(HttpStatusCode.OK, filteredResponse.StatusCode);

        var filteredHtml = await filteredResponse.Content.ReadAsStringAsync();
        Assert.Contains("value=\"neon\"", filteredHtml);
        Assert.Contains("Neon Tetra", filteredHtml);
        Assert.DoesNotContain("LED Planted Light 60cm", filteredHtml);
    }

    [Fact]
    public async Task An_order_request_is_stored_and_confirms_with_a_reference()
    {
        var product = await CreateProductAsync(
            "lighting", "Test Reef Bar 45cm", "test-reef-bar-45cm", price: 2_400m, stock: 5);

        using var client = _factory.CreateTestClient();
        var phone = UniquePhone();
        var token = await client.GetAntiforgeryTokenAsync($"/products/{product.Slug}");
        var guard = await client.GetFormGuardTokenAsync($"/products/{product.Slug}");

        var response = await client.PostAsync($"/products/{product.Slug}/order",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Order.FullName"] = "Ordering Visitor",
                ["Order.PhoneNumber"] = phone,
                ["Order.City"] = "Bhaktapur",
                ["Order.Quantity"] = "3",
                ["Order.Fulfilment"] = nameof(FulfilmentMethod.Pickup),
                ["Order.Notes"] = "Call after 5 pm.",
                ["__formGuard"] = guard,
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var location = response.Headers.Location!.ToString();
        Assert.Contains("/orders/", location);

        var reference = location[(location.LastIndexOf('/') + 1)..];

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var order = await db.Orders
            .Include(entry => entry.Items)
            .Include(entry => entry.Customer)
            .SingleAsync(entry => entry.ReferenceNumber == reference);

        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(7_200m, order.Total);
        Assert.Equal("Call after 5 pm.", order.Notes);
        Assert.Equal(FulfilmentMethod.Pickup, order.Fulfilment);

        var item = Assert.Single(order.Items);
        Assert.Equal(product.Id, item.ProductId);
        Assert.Equal(3, item.Quantity);
        Assert.Equal(2_400m, item.UnitPrice);
        Assert.Equal("Ordering Visitor", order.Customer!.FullName);
        Assert.Equal("977" + phone, order.Customer.PhoneNormalized);
        Assert.Equal("Bhaktapur", order.Customer.City);

        // A request does not reserve stock; only confirming it does.
        Assert.Equal(5, (await db.Products.AsNoTracking().SingleAsync(entry => entry.Id == product.Id)).StockQuantity);

        var confirmation = await client.GetAsync(location);
        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);

        var confirmationHtml = await confirmation.Content.ReadAsStringAsync();
        Assert.Contains("Your order reference", confirmationHtml);
        Assert.Contains(order.ReferenceNumber, confirmationHtml);
        Assert.Contains("Thank you, Ordering Visitor", confirmationHtml);
        Assert.Contains(product.Name, confirmationHtml);
    }

    [Fact]
    public async Task An_incomplete_order_shows_the_errors_and_keeps_the_page()
    {
        var product = await CreateProductAsync(
            "lighting", "Test Nano Clip Light", "test-nano-clip-light", price: 1_500m, stock: 4);

        using var client = _factory.CreateTestClient();
        var phone = UniquePhone();
        var token = await client.GetAntiforgeryTokenAsync($"/products/{product.Slug}");
        var guard = await client.GetFormGuardTokenAsync($"/products/{product.Slug}");

        var response = await client.PostAsync($"/products/{product.Slug}/order",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Order.FullName"] = "",
                ["Order.PhoneNumber"] = "",
                ["Order.City"] = "",
                ["Order.Quantity"] = "1",
                ["Order.Fulfilment"] = nameof(FulfilmentMethod.Pickup),
                ["__formGuard"] = guard,
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Enter your name.", html);
        Assert.Contains("Enter a phone number.", html);
        Assert.Contains("Enter your city.", html);
        Assert.Contains(product.Name, html);
        Assert.Equal(0, await OrdersForPhoneAsync(phone));
        Assert.Equal(0, await OrdersForProductAsync(product.Id));
    }

    [Fact]
    public async Task Requesting_more_units_than_the_shelf_holds_is_refused()
    {
        var product = await CreateProductAsync(
            "lighting", "Test Dimmer Module", "test-dimmer-module", price: 900m, stock: 2);

        using var client = _factory.CreateTestClient();
        var phone = UniquePhone();
        var token = await client.GetAntiforgeryTokenAsync($"/products/{product.Slug}");
        var guard = await client.GetFormGuardTokenAsync($"/products/{product.Slug}");

        var response = await client.PostAsync($"/products/{product.Slug}/order",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Order.FullName"] = "Greedy Visitor",
                ["Order.PhoneNumber"] = phone,
                ["Order.City"] = "Lalitpur",
                ["Order.Quantity"] = "5",
                ["Order.Fulfilment"] = nameof(FulfilmentMethod.Pickup),
                ["__formGuard"] = guard,
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Only 2 unit(s) of Test Dimmer Module are available.", html);
        Assert.Equal(0, await OrdersForProductAsync(product.Id));
    }

    [Fact]
    public async Task An_out_of_stock_product_cannot_be_ordered()
    {
        var product = await CreateProductAsync(
            "lighting", "Test Sold Out Light", "test-sold-out-light", price: 3_100m, stock: 0);

        using var client = _factory.CreateTestClient();
        var token = await client.GetAntiforgeryTokenAsync($"/products/{product.Slug}");
        var guard = await client.GetFormGuardTokenAsync($"/products/{product.Slug}");

        var page = await client.GetAsync($"/products/{product.Slug}");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);

        var pageHtml = await page.Content.ReadAsStringAsync();
        Assert.Contains("This product is out of stock right now", pageHtml);
        Assert.Contains("disabled=\"disabled\"", pageHtml);

        var response = await client.PostAsync($"/products/{product.Slug}/order",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Order.FullName"] = "Hopeful Visitor",
                ["Order.PhoneNumber"] = UniquePhone(),
                ["Order.City"] = "Kathmandu",
                ["Order.Quantity"] = "1",
                ["Order.Fulfilment"] = nameof(FulfilmentMethod.Pickup),
                ["__formGuard"] = guard,
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Test Sold Out Light is out of stock.", html);
        Assert.Equal(0, await OrdersForProductAsync(product.Id));
    }

    [Fact]
    public async Task An_unknown_or_hidden_product_sends_the_visitor_back_to_the_shop()
    {
        var paused = await CreateProductAsync(
            "lighting", "Test Paused Light", "test-paused-light", price: 1_000m, stock: 3, isActive: false);

        var category = await CreateCategoryAsync("Test Only Category", "test-only-category");
        var inPausedCategory = await CreateProductAsync(
            category.Slug, "Test Hidden Light", "test-hidden-light", price: 1_000m, stock: 3);
        await PauseCategoryAsync(category.Id);

        using var client = _factory.CreateTestClient();

        foreach (var slug in new[] { "no-such-product-here", paused.Slug, inPausedCategory.Slug })
        {
            var response = await client.GetAsync($"/products/{slug}");

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal("/products", response.Headers.Location!.ToString());

            // The shop page then explains why the product is not there.
            var shop = await client.GetAsync("/products");
            var shopHtml = await shop.Content.ReadAsStringAsync();
            Assert.Contains("That product could not be found.", shopHtml);
            Assert.DoesNotContain("Test Paused Light", shopHtml);
            Assert.DoesNotContain("Test Hidden Light", shopHtml);
        }
    }

    private async Task<Product> CreateProductAsync(
        string categorySlug,
        string name,
        string slug,
        decimal price,
        int stock,
        bool isActive = true)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var categoryId = await db.ProductCategories
            .Where(category => category.Slug == categorySlug)
            .Select(category => category.Id)
            .SingleAsync();

        var product = new Product
        {
            Name = name,
            Slug = slug,
            CategoryId = categoryId,
            Description = "A product created by the product page tests.",
            Price = price,
            StockQuantity = stock,
            LowStockThreshold = 1,
            IsActive = isActive,
            CreatedAt = DateTime.UtcNow
        };

        db.Products.Add(product);
        await db.SaveChangesAsync();

        return product;
    }

    private async Task<ProductCategory> CreateCategoryAsync(string name, string slug)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var category = new ProductCategory
        {
            Name = name,
            Slug = slug,
            Description = "Only used by the product page tests.",
            Icon = "bi-lightbulb",
            SortOrder = 99,
            CreatedAt = DateTime.UtcNow
        };

        db.ProductCategories.Add(category);
        await db.SaveChangesAsync();

        return category;
    }

    private async Task PauseCategoryAsync(int categoryId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var category = await db.ProductCategories.SingleAsync(entry => entry.Id == categoryId);
        category.IsActive = false;
        await db.SaveChangesAsync();
    }

    private async Task<int> OrdersForProductAsync(int productId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        return await db.Orders.CountAsync(order =>
            order.Items.Any(item => item.ProductId == productId));
    }

    private async Task<int> OrdersForPhoneAsync(string phone)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        return await db.Orders.CountAsync(order =>
            order.Customer!.PhoneNormalized == PhoneNumberNormalizer.CountryCode + phone);
    }

    private static string UniquePhone() =>
        "98" + Random.Shared.Next(10000000, 99999999).ToString("D8")[..8];
}
