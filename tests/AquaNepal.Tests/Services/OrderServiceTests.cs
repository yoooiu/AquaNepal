using AquaNepal.Web.Data;
using AquaNepal.Web.Models;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Cart;
using AquaNepal.Web.Models.ViewModels.Orders;
using AquaNepal.Web.Models.ViewModels.Products;
using AquaNepal.Web.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AquaNepal.Tests.Services;

/// <summary>
/// The order rules: requests do not move stock, confirming takes units out,
/// cancelling a confirmed order puts them back, and a shortage blocks confirmation.
/// </summary>
public class OrderServiceTests
{
    private static async Task<(ApplicationDbContext Db, OrderService Service, Product Product)> CreateAsync(
        int stock = 5,
        OrderSettings? settings = null)
    {
        var connection = new SqliteConnection("Filename=:memory:");
        connection.Open();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;

        var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var category = new ProductCategory
        {
            Name = "Lighting",
            Slug = "lighting",
            Description = "LED aquarium lights.",
            Icon = "bi-lightbulb",
            SortOrder = 1,
            CreatedAt = DateTime.UtcNow
        };

        var product = new Product
        {
            Name = "Programmable LED, 90 cm",
            Slug = "programmable-led-90cm",
            Category = category,
            Description = "Planted spectrum with app timer.",
            Price = 7500m,
            StockQuantity = stock,
            LowStockThreshold = 2,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        db.ProductCategories.Add(category);
        db.Products.Add(product);
        await db.SaveChangesAsync();

        return (db, new OrderService(db, Options.Create(settings ?? new OrderSettings())), product);
    }

    private static OrderFormViewModel NewForm(int quantity = 2) => new()
    {
        FullName = "  Ramesh Shrestha  ",
        PhoneNumber = "9812345678",
        City = "Kathmandu",
        Fulfilment = FulfilmentMethod.Pickup,
        Quantity = quantity
    };

    private static OrderFormViewModel DeliveryForm(string city, int quantity = 1)
    {
        var form = NewForm(quantity);
        form.Fulfilment = FulfilmentMethod.Delivery;
        form.Address = "Jhamsikhel, Lalitpur";
        form.City = city;
        return form;
    }

    [Fact]
    public async Task Placing_an_order_stores_a_pending_request_without_moving_stock()
    {
        var (db, service, product) = await CreateAsync();
        using var _ = db;

        var result = await service.PlaceOrderAsync(product.Slug, NewForm());

        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        Assert.StartsWith("OR-", result.Order!.ReferenceNumber);
        Assert.Equal(15000m, result.Order.Total);

        var order = await db.Orders.Include(entry => entry.Items).SingleAsync();
        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal("Ramesh Shrestha", (await db.Customers.SingleAsync()).FullName);
        Assert.Equal(2, order.Items.Single().Quantity);
        Assert.Equal(5, (await db.Products.SingleAsync()).StockQuantity);
        Assert.Empty(await db.StockMovements.ToListAsync());

        var history = await db.OrderStatusHistoryEntries.SingleAsync();
        Assert.Equal(OrderStatus.Pending, history.Status);
        Assert.Equal("Order placed.", history.Note);
        Assert.Equal(order.CreatedAt, history.ChangedAt);
    }

    [Fact]
    public async Task A_cart_order_also_starts_with_a_pending_history_row()
    {
        var (db, service, product) = await CreateAsync();
        using var _ = db;

        var result = await service.PlaceOrderFromCartAsync(NewForm(), new[]
        {
            new CartLine { ProductId = product.Id, Quantity = 2 }
        });

        Assert.True(result.Succeeded, string.Join("; ", result.Errors));

        var order = await db.Orders.SingleAsync();
        var history = await db.OrderStatusHistoryEntries.SingleAsync();

        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(OrderStatus.Pending, history.Status);
        Assert.Equal("Order placed.", history.Note);
        Assert.Equal(order.CreatedAt, history.ChangedAt);
    }

    [Fact]
    public async Task Placing_an_order_never_exceeds_the_stock_on_hand()
    {
        var (db, service, product) = await CreateAsync(stock: 1);
        using var _ = db;

        var result = await service.PlaceOrderAsync(product.Slug, NewForm(quantity: 2));

        Assert.False(result.Succeeded);
        Assert.Contains("Only 1", string.Join(" ", result.Errors));
        Assert.Empty(await db.Orders.ToListAsync());
    }

    [Fact]
    public async Task Delivery_needs_an_address()
    {
        var (db, service, product) = await CreateAsync();
        using var _ = db;

        var form = NewForm();
        form.Fulfilment = FulfilmentMethod.Delivery;

        var result = await service.PlaceOrderAsync(product.Slug, form);

        Assert.False(result.Succeeded);
        Assert.Contains("address", string.Join(" ", result.Errors), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Confirming_takes_stock_out_and_cancelling_puts_it_back()
    {
        var (db, service, product) = await CreateAsync();
        using var _ = db;

        await service.PlaceOrderAsync(product.Slug, NewForm(quantity: 3));
        var order = await db.Orders.SingleAsync();

        var confirmed = await service.ChangeStatusAsync(order.Id, OrderStatus.Confirmed, "user-1");

        Assert.True(confirmed.Succeeded, confirmed.Message);
        Assert.Equal(2, (await db.Products.SingleAsync()).StockQuantity);

        var sale = await db.StockMovements.SingleAsync(movement => movement.Type == StockMovementType.Sale);
        Assert.Equal(3, sale.Quantity);
        Assert.Equal(order.ReferenceNumber, sale.Reference);

        var cancelled = await service.ChangeStatusAsync(order.Id, OrderStatus.Cancelled, "user-1");

        Assert.True(cancelled.Succeeded, cancelled.Message);
        Assert.Equal(5, (await db.Products.SingleAsync()).StockQuantity);
        Assert.Equal(OrderStatus.Cancelled, (await db.Orders.SingleAsync()).Status);
        Assert.Equal(2, await db.StockMovements.CountAsync());

        var history = await db.OrderStatusHistoryEntries
            .OrderBy(entry => entry.Id)
            .ToListAsync();

        Assert.Equal(3, history.Count);
        Assert.Equal(OrderStatus.Pending, history[0].Status);
        Assert.Equal(OrderStatus.Confirmed, history[1].Status);
        Assert.Equal(OrderStatus.Cancelled, history[2].Status);
    }

    [Fact]
    public async Task A_status_change_records_the_note_and_admin_name()
    {
        var (db, service, product) = await CreateAsync();
        using var _ = db;

        await service.PlaceOrderAsync(product.Slug, NewForm());
        var order = await db.Orders.SingleAsync();

        var result = await service.ChangeStatusAsync(
            order.Id,
            OrderStatus.Confirmed,
            "user-1",
            "  Paid in the showroom.  ",
            "  Admin User  ");

        Assert.True(result.Succeeded, result.Message);

        var history = await db.OrderStatusHistoryEntries
            .OrderBy(entry => entry.Id)
            .LastAsync();

        Assert.Equal(OrderStatus.Confirmed, history.Status);
        Assert.Equal("Paid in the showroom.", history.Note);
        Assert.Equal("user-1", history.ChangedByUserId);
        Assert.Equal("Admin User", history.ChangedByName);
    }

    [Fact]
    public async Task A_status_note_longer_than_500_characters_is_rejected()
    {
        var (db, service, product) = await CreateAsync();
        using var _ = db;

        await service.PlaceOrderAsync(product.Slug, NewForm());
        var order = await db.Orders.SingleAsync();

        var result = await service.ChangeStatusAsync(
            order.Id,
            OrderStatus.Confirmed,
            "user-1",
            new string('x', 501));

        Assert.False(result.Succeeded);
        Assert.Contains("500", result.Message);
        Assert.Equal(OrderStatus.Pending, (await db.Orders.SingleAsync()).Status);
        Assert.Single(await db.OrderStatusHistoryEntries.ToListAsync());
    }

    [Fact]
    public async Task Confirming_is_blocked_when_stock_fell_below_the_order_quantity()
    {
        var (db, service, product) = await CreateAsync();
        using var _ = db;

        await service.PlaceOrderAsync(product.Slug, NewForm(quantity: 4));
        var order = await db.Orders.SingleAsync();

        // A correction sold two units before the order was confirmed.
        var stored = await db.Products.SingleAsync();
        stored.StockQuantity = 2;
        await db.SaveChangesAsync();

        var result = await service.ChangeStatusAsync(order.Id, OrderStatus.Confirmed, null);

        Assert.False(result.Succeeded);
        Assert.Contains("Only 2", result.Message);
        Assert.Equal(OrderStatus.Pending, (await db.Orders.SingleAsync()).Status);
    }

    [Fact]
    public async Task An_order_cannot_skip_confirmation()
    {
        var (db, service, product) = await CreateAsync();
        using var _ = db;

        await service.PlaceOrderAsync(product.Slug, NewForm());
        var order = await db.Orders.SingleAsync();

        var result = await service.ChangeStatusAsync(order.Id, OrderStatus.Completed, null);

        Assert.False(result.Succeeded);
        Assert.Equal(OrderStatus.Pending, (await db.Orders.SingleAsync()).Status);
    }

    [Fact]
    public async Task The_queue_lists_pending_orders_by_default()
    {
        var (db, service, product) = await CreateAsync();
        using var _ = db;

        await service.PlaceOrderAsync(product.Slug, NewForm());

        var queue = await service.SearchAsync(new OrderFilter());
        var completed = await service.SearchAsync(new OrderFilter { Scope = "completed" });

        Assert.Single(queue.Orders);
        Assert.Equal(1, queue.PendingCount);
        Assert.Empty(completed.Orders);
    }

    [Fact]
    public async Task Completing_an_order_keeps_its_units_out_of_stock()
    {
        var (db, service, product) = await CreateAsync();
        using var _ = db;

        await service.PlaceOrderAsync(product.Slug, NewForm(quantity: 3));
        var order = await db.Orders.SingleAsync();

        await service.ChangeStatusAsync(order.Id, OrderStatus.Confirmed, null);
        var completed = await service.ChangeStatusAsync(order.Id, OrderStatus.Completed, null);

        Assert.True(completed.Succeeded, completed.Message);
        Assert.Equal(2, (await db.Products.SingleAsync()).StockQuantity);
        Assert.Equal(1, await db.StockMovements.CountAsync());
        Assert.True(OrderStatusRules.HoldsStock(OrderStatus.Completed));
    }

    // -----------------------------------------------------------------------
    // Delivery rules: the free-delivery threshold and the optional area
    // -----------------------------------------------------------------------

    [Fact]
    public async Task Delivery_is_charged_below_the_free_delivery_threshold()
    {
        // The test product costs 7,500, so one unit is below the 15,000 threshold.
        var (db, service, product) = await CreateAsync(settings: new OrderSettings
        {
            DeliveryFee = 200m,
            FreeDeliveryThreshold = 15000m
        });
        using var _ = db;

        var result = await service.PlaceOrderAsync(product.Slug, DeliveryForm("Kathmandu"));

        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        Assert.Equal(200m, result.Order!.DeliveryFee);
        Assert.Equal(7700m, result.Order.Total);

        var stored = await db.Orders.SingleAsync();
        Assert.Equal(200m, stored.DeliveryFee);
    }

    [Fact]
    public async Task Delivery_is_free_exactly_at_the_free_delivery_threshold()
    {
        // Two units cost 15,000, the same as the threshold.
        var (db, service, product) = await CreateAsync(settings: new OrderSettings
        {
            DeliveryFee = 200m,
            FreeDeliveryThreshold = 15000m
        });
        using var _ = db;

        var result = await service.PlaceOrderAsync(product.Slug, DeliveryForm("Kathmandu", quantity: 2));

        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        Assert.Equal(0m, result.Order!.DeliveryFee);
        Assert.Equal(15000m, result.Order.Total);
        Assert.Equal(0m, (await db.Orders.SingleAsync()).DeliveryFee);
    }

    [Fact]
    public async Task Delivery_is_free_above_the_free_delivery_threshold()
    {
        // Three units cost 22,500, which is over the threshold.
        var (db, service, product) = await CreateAsync(settings: new OrderSettings
        {
            DeliveryFee = 200m,
            FreeDeliveryThreshold = 15000m
        });
        using var _ = db;

        var result = await service.PlaceOrderAsync(product.Slug, DeliveryForm("Kathmandu", quantity: 3));

        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        Assert.Equal(0m, result.Order!.DeliveryFee);
        Assert.Equal(22500m, result.Order.Total);
    }

    [Fact]
    public async Task A_cart_order_uses_the_same_free_delivery_threshold()
    {
        var (db, service, product) = await CreateAsync(settings: new OrderSettings
        {
            DeliveryFee = 200m,
            FreeDeliveryThreshold = 15000m
        });
        using var _ = db;

        var result = await service.PlaceOrderFromCartAsync(
            DeliveryForm("Kathmandu", quantity: 2),
            new[] { new CartLine { ProductId = product.Id, Quantity = 2 } });

        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        Assert.Equal(0m, result.Order!.DeliveryFee);
        Assert.Equal(0m, (await db.Orders.SingleAsync()).DeliveryFee);
    }

    [Fact]
    public async Task An_empty_delivery_area_accepts_delivery_anywhere()
    {
        // DeliveryCities is empty by default, so an address far outside the
        // valley is still accepted.
        var (db, service, product) = await CreateAsync();
        using var _ = db;

        var result = await service.PlaceOrderAsync(product.Slug, DeliveryForm("Pokhara"));

        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        Assert.Equal("Pokhara", (await db.Customers.SingleAsync()).City);
        Assert.Equal(1, await db.Orders.CountAsync());
    }

    [Fact]
    public async Task A_configured_delivery_area_rejects_a_city_outside_it()
    {
        var (db, service, product) = await CreateAsync(settings: new OrderSettings
        {
            DeliveryCities = "Kathmandu, Lalitpur"
        });
        using var _ = db;

        var result = await service.PlaceOrderAsync(product.Slug, DeliveryForm("Pokhara"));

        Assert.False(result.Succeeded);
        Assert.Contains("Kathmandu", string.Join(" ", result.Errors));
        Assert.Empty(await db.Orders.ToListAsync());
    }

    [Fact]
    public async Task A_configured_delivery_area_still_accepts_a_listed_city()
    {
        var (db, service, product) = await CreateAsync(settings: new OrderSettings
        {
            DeliveryCities = "Kathmandu, Lalitpur",
            DeliveryFee = 200m
        });
        using var _ = db;

        var result = await service.PlaceOrderAsync(product.Slug, DeliveryForm("lalitpur"));

        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        Assert.Equal(200m, result.Order!.DeliveryFee);
    }
}
