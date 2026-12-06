using AquaNepal.Web.Data;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Products;
using AquaNepal.Web.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AquaNepal.Tests.Services;

/// <summary>
/// The shop rules: unique slugs, opening stock recorded in the ledger, stock
/// corrections that cannot go negative, and paused products hidden from the shop.
/// </summary>
public class ProductServiceTests
{
    private static async Task<(ApplicationDbContext Db, ProductService Service, ProductCategory Category)> CreateAsync()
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
            Examples = "Planted and reef spectrum",
            ImagePath = "/images/products/lighting.jpg",
            SortOrder = 1,
            CreatedAt = DateTime.UtcNow
        };

        db.ProductCategories.Add(category);
        await db.SaveChangesAsync();

        return (db, new ProductService(db), category);
    }

    private static ProductFormViewModel NewProduct(
        int categoryId,
        string name = "Programmable LED, 90 cm",
        string slug = "programmable-led-90cm") => new()
    {
        Name = $"  {name}  ",
        Slug = $"  {slug}  ",
        CategoryId = categoryId,
        Description = "  Planted spectrum with app timer.  ",
        Price = 7500m,
        Sku = " LED-90 ",
        ImagePath = " /images/products/lighting.jpg ",
        LowStockThreshold = 3,
        IsActive = true,
        OpeningStock = 4
    };

    [Fact]
    public async Task Create_trims_values_and_records_opening_stock_in_the_ledger()
    {
        var (db, service, category) = await CreateAsync();
        using var _ = db;

        var result = await service.CreateAsync(NewProduct(category.Id));

        Assert.True(result.Succeeded, result.Message);

        var product = await db.Products.SingleAsync();
        Assert.Equal("Programmable LED, 90 cm", product.Name);
        Assert.Equal("programmable-led-90cm", product.Slug);
        Assert.Equal("LED-90", product.Sku);
        Assert.Equal(7500m, product.Price);
        Assert.Equal(4, product.StockQuantity);

        var movement = await db.StockMovements.SingleAsync();
        Assert.Equal(StockMovementType.Purchase, movement.Type);
        Assert.Equal(4, movement.Quantity);
        Assert.Equal("Opening stock", movement.Note);
    }

    [Fact]
    public async Task Create_rejects_a_slug_that_is_already_used()
    {
        var (db, service, category) = await CreateAsync();
        using var _ = db;

        await service.CreateAsync(NewProduct(category.Id));
        var duplicate = await service.CreateAsync(NewProduct(category.Id, "Other LED", "programmable-led-90cm"));

        Assert.False(duplicate.Succeeded);
        Assert.Contains("slug", duplicate.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, await db.Products.CountAsync());
    }

    [Fact]
    public async Task Adjusting_stock_down_never_goes_below_zero()
    {
        var (db, service, category) = await CreateAsync();
        using var _ = db;

        await service.CreateAsync(NewProduct(category.Id));
        var product = await db.Products.SingleAsync();

        var tooMany = await service.AdjustStockAsync(new StockAdjustmentViewModel
        {
            ProductId = product.Id,
            Type = StockMovementType.Adjustment,
            Quantity = 5,
            Note = "Daily count"
        }, null);

        Assert.False(tooMany.Succeeded);
        Assert.Equal(4, (await db.Products.SingleAsync()).StockQuantity);

        var correction = await service.AdjustStockAsync(new StockAdjustmentViewModel
        {
            ProductId = product.Id,
            Type = StockMovementType.Adjustment,
            Quantity = 2,
            Note = "Damaged in transit"
        }, null);

        Assert.True(correction.Succeeded, correction.Message);
        Assert.Equal(2, (await db.Products.SingleAsync()).StockQuantity);
        Assert.Equal(2, await db.StockMovements.CountAsync());
    }

    [Fact]
    public async Task Purchases_add_units_and_keep_the_unit_cost()
    {
        var (db, service, category) = await CreateAsync();
        using var _ = db;

        await service.CreateAsync(NewProduct(category.Id));
        var product = await db.Products.SingleAsync();

        var result = await service.AdjustStockAsync(new StockAdjustmentViewModel
        {
            ProductId = product.Id,
            Type = StockMovementType.Purchase,
            Quantity = 6,
            UnitCost = 5200m,
            Note = "Restock from supplier"
        }, "user-1");

        Assert.True(result.Succeeded, result.Message);
        Assert.Equal(10, (await db.Products.SingleAsync()).StockQuantity);

        var purchase = await db.StockMovements
            .SingleAsync(movement => movement.Type == StockMovementType.Purchase && movement.Quantity == 6);
        Assert.Equal(5200m, purchase.UnitCost);
        Assert.Equal("user-1", purchase.CreatedByUserId);
    }

    [Fact]
    public async Task Paused_products_leave_the_shop_but_stay_in_the_admin_list()
    {
        var (db, service, category) = await CreateAsync();
        using var _ = db;

        await service.CreateAsync(NewProduct(category.Id));
        var product = await db.Products.SingleAsync();
        await service.SetActiveAsync(product.Id, false);

        var shop = await service.GetShopAsync(null);
        var admin = await service.SearchAsync(new AdminProductFilter { IncludeInactive = true });

        Assert.Empty(shop.Products);
        Assert.Single(admin.Products);
        Assert.False(admin.Products[0].IsActive);
    }

    [Fact]
    public async Task Shop_filters_by_category_slug()
    {
        var (db, service, category) = await CreateAsync();
        using var _ = db;

        var other = new ProductCategory
        {
            Name = "Fish Food",
            Slug = "fish-food",
            Description = "Flakes and pellets.",
            Icon = "bi-basket",
            SortOrder = 2,
            CreatedAt = DateTime.UtcNow
        };
        db.ProductCategories.Add(other);
        await db.SaveChangesAsync();

        await service.CreateAsync(NewProduct(category.Id));
        await service.CreateAsync(NewProduct(other.Id, "Tetra flakes", "tetra-flakes"));

        var lighting = await service.GetShopAsync("lighting");
        var all = await service.GetShopAsync(null);

        Assert.Single(lighting.Products);
        Assert.Equal("Programmable LED, 90 cm", lighting.Products[0].Name);
        Assert.Equal("Lighting", lighting.SelectedCategoryName);
        Assert.Equal(2, all.Products.Count);
    }

    [Fact]
    public async Task Products_in_a_paused_category_leave_the_shop()
    {
        var (db, service, category) = await CreateAsync();
        using var _ = db;

        await service.CreateAsync(NewProduct(category.Id));
        var product = await db.Products.SingleAsync();

        var stored = await db.ProductCategories.SingleAsync();
        stored.IsActive = false;
        await db.SaveChangesAsync();

        Assert.Empty((await service.GetShopAsync(null)).Products);
        Assert.Null(await service.GetShopProductAsync(product.Slug));
    }

    [Fact]
    public async Task A_sale_cannot_be_recorded_from_the_stock_screen()
    {
        var (db, service, category) = await CreateAsync();
        using var _ = db;

        await service.CreateAsync(NewProduct(category.Id));
        var product = await db.Products.SingleAsync();

        var result = await service.AdjustStockAsync(new StockAdjustmentViewModel
        {
            ProductId = product.Id,
            Type = StockMovementType.Sale,
            Quantity = 1,
            Note = "Pretend sale"
        }, null);

        Assert.False(result.Succeeded);
        Assert.Equal(4, (await db.Products.SingleAsync()).StockQuantity);
        Assert.Empty(await db.StockMovements
            .Where(movement => movement.Type == StockMovementType.Sale)
            .ToListAsync());
    }

    [Fact]
    public async Task Inventory_filters_low_stock_and_values_the_shelf()
    {
        var (db, service, category) = await CreateAsync();
        using var _ = db;

        await service.CreateAsync(NewProduct(category.Id));
        await service.CreateAsync(NewProduct(category.Id, "Tetra flakes", "tetra-flakes"));

        var flakes = await db.Products.SingleAsync(product => product.Slug == "tetra-flakes");

        await service.AdjustStockAsync(new StockAdjustmentViewModel
        {
            ProductId = flakes.Id,
            Type = StockMovementType.Purchase,
            Quantity = 2,
            UnitCost = 1200m,
            Note = "Restock from supplier"
        }, null);

        await service.AdjustStockAsync(new StockAdjustmentViewModel
        {
            ProductId = flakes.Id,
            Type = StockMovementType.Adjustment,
            Quantity = 4,
            Note = "Damaged in transit"
        }, null);

        var all = await service.SearchAsync(new AdminProductFilter { Sort = InventorySort.StockLowest });
        var low = await service.SearchAsync(new AdminProductFilter { LowStockOnly = true });

        Assert.Equal(2, all.TotalCount);
        Assert.Equal(6, all.TotalUnits);
        Assert.Equal(2400m, all.StockValue);
        Assert.Equal(1, all.LowStockCount);
        Assert.Equal(0, all.OutOfStockCount);

        // Two units left at the last purchase cost of 1,200 each.
        Assert.Equal("tetra-flakes", all.Products[0].Slug);
        Assert.Equal(2400m, all.Products[0].StockValue);
        Assert.Equal(StockMovementType.Adjustment, all.RecentMovements[0].Type);

        Assert.Single(low.Products);
        Assert.Equal("tetra-flakes", low.Products[0].Slug);
    }

    [Fact]
    public async Task Shop_search_filters_by_name_category_and_description_case_insensitively()
    {
        var (db, service, category) = await CreateAsync();
        using var _ = db;

        await service.CreateAsync(NewProduct(category.Id, "Programmable LED, 90 cm", "programmable-led-90cm"));
        await service.CreateAsync(NewProduct(category.Id, "Coral Reef Spot", "coral-reef-spot"));

        var byNameAndDesc = await service.GetShopAsync(null, "  app 90  ");
        var byCategory = await service.GetShopAsync(null, "LIGHTING");
        var noMatch = await service.GetShopAsync(null, "canister");

        Assert.Equal("app 90", byNameAndDesc.Query);
        Assert.Single(byNameAndDesc.Products);
        Assert.Equal("programmable-led-90cm", byNameAndDesc.Products[0].Slug);

        Assert.Equal(2, byCategory.Products.Count);
        Assert.Empty(noMatch.Products);
        Assert.Equal("canister", noMatch.Query);
    }
}
