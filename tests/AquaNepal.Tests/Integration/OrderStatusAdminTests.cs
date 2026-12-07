using System.Net;
using AquaNepal.Web.Data;
using AquaNepal.Web.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AquaNepal.Tests.Integration;

/// <summary>
/// Drives the real admin order details page: the status dropdown, note field,
/// anti-forgery token, controller validation and the history table.
/// </summary>
public class OrderStatusAdminTests : IClassFixture<AquaNepalWebAppFactory>
{
    private readonly AquaNepalWebAppFactory _factory;

    public OrderStatusAdminTests(AquaNepalWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Admin_can_change_status_with_a_note_and_see_it_in_the_history()
    {
        var orderId = await CreatePendingOrderAsync();
        using var client = _factory.CreateTestClient();

        var signIn = await client.SignInAsync(
            AquaNepalWebAppFactory.AdminEmail,
            AquaNepalWebAppFactory.AdminPassword);
        Assert.Equal(HttpStatusCode.Redirect, signIn.StatusCode);

        var detailsUrl = $"/Admin/Orders/Details/{orderId}";
        var details = await client.GetAsync(detailsUrl);
        Assert.Equal(HttpStatusCode.OK, details.StatusCode);

        var detailsHtml = await details.Content.ReadAsStringAsync();
        Assert.Contains("Update the order", detailsHtml);
        Assert.Contains("name=\"status\"", detailsHtml);
        Assert.Contains("name=\"note\"", detailsHtml);
        Assert.Contains("Status history", detailsHtml);
        Assert.Contains("Order placed.", detailsHtml);

        var token = await client.GetAntiforgeryTokenAsync(detailsUrl);
        var response = await client.PostAsync("/Admin/Orders/SetStatus", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["id"] = orderId.ToString(),
                ["status"] = nameof(OrderStatus.Confirmed),
                ["note"] = "Packed and waiting for the rider.",
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var order = await db.Orders.AsNoTracking().SingleAsync(entry => entry.Id == orderId);
        Assert.Equal(OrderStatus.Confirmed, order.Status);

        var history = await db.OrderStatusHistoryEntries
            .AsNoTracking()
            .Where(entry => entry.OrderId == orderId)
            .OrderBy(entry => entry.Id)
            .ToListAsync();

        Assert.Equal(2, history.Count);
        Assert.Equal(OrderStatus.Confirmed, history[1].Status);
        Assert.Equal("Packed and waiting for the rider.", history[1].Note);
        Assert.Equal("Test Administrator", history[1].ChangedByName);

        var refreshed = await client.GetAsync(detailsUrl);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);

        var refreshedHtml = await refreshed.Content.ReadAsStringAsync();
        Assert.Contains("Packed and waiting for the rider.", refreshedHtml);
        Assert.Contains("Test Administrator", refreshedHtml);
        Assert.Contains("Confirmed", refreshedHtml);
    }

    private async Task<int> CreatePendingOrderAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var category = new ProductCategory
        {
            Name = $"Test Lighting {suffix}",
            Slug = $"test-lighting-{suffix}",
            Description = "Test category for order history.",
            Icon = "bi-lightbulb",
            SortOrder = 99,
            CreatedAt = DateTime.UtcNow
        };

        var product = new Product
        {
            Name = $"Test LED {suffix}",
            Slug = $"test-led-{suffix}",
            Category = category,
            Description = "Test product for order history.",
            Price = 2400m,
            StockQuantity = 5,
            LowStockThreshold = 2,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        var phone = "98" + Random.Shared.Next(10000000, 99999999).ToString("D8");

        var customer = new Customer
        {
            FullName = "Order History Customer",
            PhoneNumber = phone,
            PhoneNormalized = "977" + phone,
            City = "Kathmandu",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        db.ProductCategories.Add(category);
        db.Products.Add(product);
        db.Customers.Add(customer);
        await db.SaveChangesAsync();

        var createdAt = DateTime.UtcNow;
        var order = new Order
        {
            ReferenceNumber = $"OR-TEST-{suffix.ToUpperInvariant()}",
            CustomerId = customer.Id,
            Status = OrderStatus.Pending,
            Fulfilment = FulfilmentMethod.Pickup,
            Total = 2400m,
            PaymentMethod = PaymentMethod.Cash,
            CreatedAt = createdAt,
            Items =
            {
                new OrderItem
                {
                    ProductId = product.Id,
                    ProductName = product.Name,
                    UnitPrice = 2400m,
                    Quantity = 1,
                    LineTotal = 2400m
                }
            },
            StatusHistory =
            {
                new OrderStatusHistory
                {
                    Status = OrderStatus.Pending,
                    Note = "Order placed.",
                    ChangedAt = createdAt
                }
            }
        };

        db.Orders.Add(order);
        await db.SaveChangesAsync();

        return order.Id;
    }
}
