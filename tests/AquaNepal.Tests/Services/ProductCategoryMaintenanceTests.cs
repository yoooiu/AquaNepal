using AquaNepal.Web.Data;
using AquaNepal.Web.Models.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AquaNepal.Tests.Services;

/// <summary>
/// The startup category step must bring an old database in line with the current
/// range without deleting categories, products or their links, and must be safe to
/// run on every boot.
/// </summary>
public class ProductCategoryMaintenanceTests
{
    [Fact]
    public async Task It_renames_and_pauses_retired_categories_without_touching_products()
    {
        using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;

        using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var filters = Category("Filters & Media", "filters-media", sortOrder: 5);
        var pumps = Category("Pumps & Aeration", "pumps-aeration", sortOrder: 6);
        var heaters = Category("Heaters & Chillers", "heaters-chillers", sortOrder: 8);
        var water = Category("Water Care", "water-care", sortOrder: 10);
        var lighting = Category("Lighting", "lighting", sortOrder: 7);

        db.ProductCategories.AddRange(filters, pumps, heaters, water, lighting);
        await db.SaveChangesAsync();

        var product = new Product
        {
            Name = "Dual Outlet Air Pump",
            Slug = "dual-outlet-air-pump",
            CategoryId = pumps.Id,
            Description = "A twin-outlet air pump.",
            Price = 1_800m,
            StockQuantity = 3,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        db.Products.Add(product);
        await db.SaveChangesAsync();

        var firstRun = await ProductCategoryMaintenance.ApplyAsync(
            db, NullLogger.Instance);

        Assert.Equal(4, firstRun);

        var stored = await db.ProductCategories.AsNoTracking().ToListAsync();

        Assert.Equal(
            "Filter Media",
            stored.Single(category => category.Slug == "filters-media").Name);
        Assert.All(
            ProductCategoryMaintenance.RetiredSlugs,
            slug => Assert.False(stored.Single(category => category.Slug == slug).IsActive));
        Assert.True(stored.Single(category => category.Slug == "lighting").IsActive);

        var storedProduct = await db.Products.AsNoTracking().SingleAsync();
        Assert.Equal("dual-outlet-air-pump", storedProduct.Slug);
        Assert.Equal(pumps.Id, storedProduct.CategoryId);
        Assert.True(storedProduct.IsActive);

        // Running it again on the next startup changes nothing.
        var secondRun = await ProductCategoryMaintenance.ApplyAsync(
            db, NullLogger.Instance);

        Assert.Equal(0, secondRun);
        Assert.Equal(5, await db.ProductCategories.CountAsync());
    }

    private static ProductCategory Category(string name, string slug, int sortOrder) => new()
    {
        Name = name,
        Slug = slug,
        Description = name + ".",
        Icon = "bi-box-seam",
        SortOrder = sortOrder,
        IsActive = true,
        CreatedAt = DateTime.UtcNow
    };
}
