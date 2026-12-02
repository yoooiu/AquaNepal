using AquaNepal.Web.Data;
using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Models.ViewModels.Services;
using AquaNepal.Web.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AquaNepal.Tests.Services;

/// <summary>
/// The catalogue rules: unique slugs, trimming, pausing a service and keeping
/// paused services out of the booking dropdowns.
/// </summary>
public class ServiceCatalogueServiceTests
{
    private static ApplicationDbContext CreateDb()
    {
        var connection = new SqliteConnection("Filename=:memory:");
        connection.Open();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;

        var db = new ApplicationDbContext(options);
        db.Database.EnsureCreated();
        return db;
    }

    private static ServiceFormViewModel NewService(
        string name = "Aquarium Cleaning",
        string slug = "aquarium-cleaning") => new()
        {
            Name = name,
            Slug = slug,
            Description = "Glass, substrate and filter cleaning.",
            BasePrice = 2500m,
            DurationMinutes = 90,
            Icon = "bi-stars",
            IsActive = true
        };

    [Fact]
    public async Task Create_stores_trimmed_values_and_a_lowercase_slug()
    {
        using var db = CreateDb();
        var service = new ServiceCatalogueService(db);

        var result = await service.CreateAsync(new ServiceFormViewModel
        {
            Name = "  Aquarium Cleaning  ",
            Slug = "  Aquarium-Cleaning  ",
            Description = "  Glass and filter cleaning.  ",
            BasePrice = 2500m,
            DurationMinutes = 90,
            Icon = "  ",
            IsActive = true
        });

        Assert.True(result.Succeeded, result.Message);

        var stored = await db.Services.SingleAsync();
        Assert.Equal("Aquarium Cleaning", stored.Name);
        Assert.Equal("aquarium-cleaning", stored.Slug);
        Assert.Equal("Glass and filter cleaning.", stored.Description);
        Assert.Equal("bi-droplet", stored.Icon);
    }

    [Fact]
    public async Task Create_rejects_a_slug_that_is_already_used()
    {
        using var db = CreateDb();
        var service = new ServiceCatalogueService(db);

        await service.CreateAsync(NewService());
        var duplicate = await service.CreateAsync(NewService("Cleaning Deluxe", "aquarium-cleaning"));

        Assert.False(duplicate.Succeeded);
        Assert.Contains("slug", duplicate.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, await db.Services.CountAsync());
    }

    [Fact]
    public async Task Update_keeps_its_own_slug_but_rejects_another_services_slug()
    {
        using var db = CreateDb();
        var service = new ServiceCatalogueService(db);

        await service.CreateAsync(NewService());
        await service.CreateAsync(NewService("Aquascaping", "aquascaping"));

        var first = await db.Services.SingleAsync(entry => entry.Slug == "aquarium-cleaning");
        var second = await db.Services.SingleAsync(entry => entry.Slug == "aquascaping");

        var clash = await service.UpdateAsync(new ServiceFormViewModel
        {
            Id = second.Id,
            Name = "Aquascaping",
            Slug = "aquarium-cleaning",
            Description = "Nature style layouts.",
            BasePrice = 12000m,
            DurationMinutes = 240,
            IsActive = true
        });

        Assert.False(clash.Succeeded);

        var own = await service.UpdateAsync(new ServiceFormViewModel
        {
            Id = second.Id,
            Name = "Aquascaping Plus",
            Slug = "aquascaping",
            Description = "Nature style layouts.",
            BasePrice = 13500m,
            DurationMinutes = 240,
            IsActive = true
        });

        Assert.True(own.Succeeded, own.Message);
        Assert.Equal(13500m, (await db.Services.SingleAsync(entry => entry.Id == second.Id)).BasePrice);
        Assert.Equal("aquarium-cleaning", (await db.Services.SingleAsync(entry => entry.Id == first.Id)).Slug);
    }

    [Fact]
    public async Task Pausing_hides_a_service_from_the_booking_options()
    {
        using var db = CreateDb();
        var service = new ServiceCatalogueService(db);

        await service.CreateAsync(NewService());
        var stored = await db.Services.SingleAsync();

        Assert.Single(await service.GetActiveOptionsAsync());

        var paused = await service.SetActiveAsync(stored.Id, false);

        Assert.True(paused.Succeeded);
        Assert.Empty(await service.GetActiveOptionsAsync());

        var active = await service.SearchAsync(null, includeInactive: false);
        Assert.Empty(active.Services);

        var all = await service.SearchAsync(null, includeInactive: true);
        Assert.Single(all.Services);
        Assert.Equal(0, active.ActiveCount);
    }

    [Fact]
    public async Task Search_matches_name_description_and_slug()
    {
        using var db = CreateDb();
        var service = new ServiceCatalogueService(db);

        await service.CreateAsync(NewService());
        await service.CreateAsync(new ServiceFormViewModel
        {
            Name = "Aquascaping",
            Slug = "aquascaping",
            Description = "Nature style layouts with driftwood and stone.",
            BasePrice = 12000m,
            DurationMinutes = 240,
            IsActive = true
        });

        Assert.Single((await service.SearchAsync("cleaning", false)).Services);
        Assert.Single((await service.SearchAsync("filter", false)).Services);
        Assert.Single((await service.SearchAsync("aquascaping", false)).Services);
    }

    [Fact]
    public async Task SetActive_fails_for_an_unknown_service()
    {
        using var db = CreateDb();
        var service = new ServiceCatalogueService(db);

        var result = await service.SetActiveAsync(404, false);

        Assert.False(result.Succeeded);
    }
}
