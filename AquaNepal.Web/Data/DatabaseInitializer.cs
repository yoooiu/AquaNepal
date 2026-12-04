using AquaNepal.Web.Models.Entities;
using AquaNepal.Web.Security;
using AquaNepal.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AquaNepal.Web.Data;

/// <summary>
/// Runs once at startup: keeps the development database in sync with the
/// migrations, creates the roles and makes sure a first administrator exists.
/// </summary>
public static class DatabaseInitializer
{
    public static async Task InitialiseAsync(
        IServiceProvider services,
        IWebHostEnvironment environment,
        IConfiguration configuration,
        ILogger logger)
    {
        using var scope = services.CreateScope();

        try
        {
            var applyMigrations = configuration.GetValue("Database:ApplyMigrationsOnStartup", true);

            if (environment.IsDevelopment() && applyMigrations)
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                await dbContext.Database.MigrateAsync();
                logger.LogInformation("Database migrations applied.");
            }

            await NormaliseCustomerPhoneNumbersAsync(scope.ServiceProvider, logger);
            await SeedRolesAsync(scope.ServiceProvider, logger);
            await SeedServicesAsync(scope.ServiceProvider, logger);
            await SeedProductCategoriesAsync(scope.ServiceProvider, logger);
            await SeedProductsAsync(scope.ServiceProvider, logger);
            await SeedAdministratorAsync(scope.ServiceProvider, configuration, logger);
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "Database initialisation failed. Check the 'DefaultConnection' string and that SQL Server is running.");
            throw;
        }
    }

    /// <summary>
    /// Customers saved before phone numbers were normalised have no comparison
    /// key yet. This fills it in once, so duplicate detection works for old
    /// records too.
    /// </summary>
    private static async Task NormaliseCustomerPhoneNumbersAsync(IServiceProvider services, ILogger logger)
    {
        var dbContext = services.GetRequiredService<ApplicationDbContext>();
        var pending = await dbContext.Customers
            .Where(customer => customer.PhoneNormalized == string.Empty)
            .ToListAsync();

        if (pending.Count == 0)
        {
            return;
        }

        var normalised = 0;

        foreach (var customer in pending)
        {
            if (!PhoneNumberNormalizer.TryNormalize(customer.PhoneNumber, out var phone, out _))
            {
                logger.LogWarning(
                    "Customer {CustomerId} has a phone number that cannot be normalised: {PhoneNumber}",
                    customer.Id, customer.PhoneNumber);
                continue;
            }

            customer.PhoneNumber = phone.Display;
            customer.PhoneNormalized = phone.Comparison;
            normalised++;
        }

        await dbContext.SaveChangesAsync();
        logger.LogInformation("Normalised {Count} customer phone number(s).", normalised);
    }

    /// <summary>
    /// The eight services the business already advertises. They are reference
    /// data, not demo rows: without them no appointment could be booked. Existing
    /// edits are never overwritten because seeding stops at the first service.
    /// </summary>
    private static async Task SeedServicesAsync(IServiceProvider services, ILogger logger)
    {
        var dbContext = services.GetRequiredService<ApplicationDbContext>();

        if (await dbContext.Services.AnyAsync())
        {
            return;
        }

        var catalogue = new[]
        {
            new Service
            {
                Name = "Aquarium Installation",
                Slug = "aquarium-installation",
                Description = "Complete design and installation of freshwater, planted or reef aquariums, including stand, filtration, lighting and the first cycle.",
                BasePrice = 18000m,
                DurationMinutes = 240,
                Icon = "bi-tools"
            },
            new Service
            {
                Name = "Aquarium Cleaning",
                Slug = "aquarium-cleaning",
                Description = "Deep cleaning of glass, substrate, decorations and filters, with a partial water change and water quality check.",
                BasePrice = 2500m,
                DurationMinutes = 90,
                Icon = "bi-stars"
            },
            new Service
            {
                Name = "Aquarium Maintenance",
                Slug = "aquarium-maintenance",
                Description = "Scheduled weekly, fortnightly or monthly visits that keep your tank stable, clear and healthy all year round.",
                BasePrice = 3500m,
                DurationMinutes = 60,
                Icon = "bi-calendar2-week"
            },
            new Service
            {
                Name = "Aquarium Repair",
                Slug = "aquarium-repair",
                Description = "Leak repair, resealing, filter and pump servicing, lighting fixes and replacement of worn equipment.",
                BasePrice = 0m,
                DurationMinutes = 90,
                Icon = "bi-wrench-adjustable"
            },
            new Service
            {
                Name = "Aquarium Consultation",
                Slug = "aquarium-consultation",
                Description = "One-to-one advice on tank size, placement, equipment, budgeting and livestock for homes, offices and restaurants.",
                BasePrice = 1500m,
                DurationMinutes = 45,
                Icon = "bi-chat-square-text"
            },
            new Service
            {
                Name = "Fish Health Consultation",
                Slug = "fish-health-consultation",
                Description = "Diagnosis and treatment plans for disease, parasites, algae outbreaks and sudden livestock losses.",
                BasePrice = 2000m,
                DurationMinutes = 45,
                Icon = "bi-heart-pulse"
            },
            new Service
            {
                Name = "Aquascaping",
                Slug = "aquascaping",
                Description = "Nature-style layouts with driftwood, stone and live plants, arranged by aquascapers who build them for a living.",
                BasePrice = 12000m,
                DurationMinutes = 240,
                Icon = "bi-tree"
            },
            new Service
            {
                Name = "Custom Aquarium Projects",
                Slug = "custom-aquarium-projects",
                Description = "Built-in and large-format aquariums for lobbies, cafés and corporate spaces, delivered as a turnkey project.",
                BasePrice = 0m,
                DurationMinutes = 480,
                Icon = "bi-droplet-half"
            }
        };

        dbContext.Services.AddRange(catalogue);
        await dbContext.SaveChangesAsync();
        logger.LogInformation("Seeded {Count} services into the catalogue.", catalogue.Length);
    }

    /// <summary>
    /// The shop categories the business already advertises. Like the service
    /// catalogue they are reference data: products hang off them, so they are
    /// seeded once and never overwritten.
    /// </summary>
    private static async Task SeedProductCategoriesAsync(IServiceProvider services, ILogger logger)
    {
        var dbContext = services.GetRequiredService<ApplicationDbContext>();

        if (await dbContext.ProductCategories.AnyAsync())
        {
            return;
        }

        var categories = new[]
        {
            new ProductCategory
            {
                Name = "Aquariums & Tanks",
                Slug = "aquariums-tanks",
                Description = "Ready-made and custom glass tanks in every size, with stands and lids.",
                Icon = "bi-box-seam",
                Examples = "Nano to 6 ft custom builds",
                ImagePath = "/images/products/aquariums-tanks.jpg",
                SortOrder = 1
            },
            new ProductCategory
            {
                Name = "Fish & Livestock",
                Slug = "fish-livestock",
                Description = "Quarantined freshwater and marine fish, invertebrates and clean-up crews.",
                Icon = "bi-water",
                Examples = "Freshwater, marine, inverts",
                ImagePath = "/images/products/fish-livestock.jpg",
                SortOrder = 2
            },
            new ProductCategory
            {
                Name = "Aquatic Plants",
                Slug = "aquatic-plants",
                Description = "Easy carpeting plants, stem plants, mosses and ferns for planted tanks.",
                Icon = "bi-flower1",
                Examples = "Tissue-culture and potted",
                ImagePath = "/images/products/aquatic-plants.jpg",
                SortOrder = 3
            },
            new ProductCategory
            {
                Name = "Fish Food",
                Slug = "fish-food",
                Description = "Flakes, pellets, wafers and frozen food for every feeding habit.",
                Icon = "bi-basket",
                Examples = "Daily and specialty feeds",
                ImagePath = "/images/products/fish-food.jpg",
                SortOrder = 4
            },
            new ProductCategory
            {
                Name = "Filters & Media",
                Slug = "filters-media",
                Description = "Canister filters, sponge filters, internal filters and filter media.",
                Icon = "bi-filter",
                Examples = "Sponges, ceramic, bio-balls",
                ImagePath = "/images/products/filters-media.jpg",
                SortOrder = 5
            },
            new ProductCategory
            {
                Name = "Pumps & Aeration",
                Slug = "pumps-aeration",
                Description = "Return pumps, wave makers, air pumps and complete aeration kits.",
                Icon = "bi-fan",
                Examples = "Submersible and external",
                ImagePath = "/images/products/pumps-aeration.jpg",
                SortOrder = 6
            },
            new ProductCategory
            {
                Name = "Lighting",
                Slug = "lighting",
                Description = "LED aquarium lights with programmable schedules for plants and corals.",
                Icon = "bi-lightbulb",
                Examples = "Planted and reef spectrum",
                ImagePath = "/images/products/lighting.jpg",
                SortOrder = 7
            },
            new ProductCategory
            {
                Name = "Heaters & Chillers",
                Slug = "heaters-chillers",
                Description = "Reliable thermostats and chillers for stable tropical temperatures.",
                Icon = "bi-thermometer-half",
                Examples = "50W to 500W",
                ImagePath = "/images/products/heaters-chillers.jpg",
                SortOrder = 8
            },
            new ProductCategory
            {
                Name = "Decorations",
                Slug = "decorations",
                Description = "Driftwood, rocks, caves, backgrounds and themed ornaments.",
                Icon = "bi-gem",
                Examples = "Natural and themed",
                ImagePath = "/images/products/decorations.jpg",
                SortOrder = 9
            },
            new ProductCategory
            {
                Name = "Water Care",
                Slug = "water-care",
                Description = "Conditioners, buffers, test kits, salt mix and beneficial bacteria.",
                Icon = "bi-droplet",
                Examples = "Test kits and dosing",
                ImagePath = "/images/products/water-care.jpg",
                SortOrder = 10
            },
            new ProductCategory
            {
                Name = "Accessories",
                Slug = "accessories",
                Description = "Nets, siphons, algae magnets, thermometers and everyday tools.",
                Icon = "bi-tools",
                Examples = "Everyday essentials",
                ImagePath = "/images/products/accessories.jpg",
                SortOrder = 11
            }
        };

        dbContext.ProductCategories.AddRange(categories);
        await dbContext.SaveChangesAsync();
        logger.LogInformation("Seeded {Count} product categories.", categories.Length);
    }

    /// <summary>
    /// A starter catalogue so the shop opens with something to buy. Like the
    /// categories these rows are only written when the table is empty; staff edit
    /// or remove them from Admin → Inventory from then on. Opening stock enters the
    /// ledger as a purchase, so the inventory page has real costs and history.
    /// </summary>
    private static async Task SeedProductsAsync(IServiceProvider services, ILogger logger)
    {
        var dbContext = services.GetRequiredService<ApplicationDbContext>();

        if (await dbContext.Products.AnyAsync())
        {
            return;
        }

        var categoryIds = await dbContext.ProductCategories
            .ToDictionaryAsync(category => category.Slug, category => category.Id);

        var seeds = new[]
        {
            new SeedProduct("Rimless Nano Tank 45cm", "rimless-nano-tank-45cm", "aquariums-tanks",
                8_500m, 6_200m, 6, 2,
                "A 45 cm rimless tank in 6 mm low-iron glass with no bracing, so the plants and light are the only thing in view. A clean start for a planted nano aquascape.",
                "/images/products/aquariums-tanks.jpg"),
            new SeedProduct("Curved Glass Tank 60cm with Stand", "curved-glass-tank-60cm-stand", "aquariums-tanks",
                18_900m, 14_200m, 3, 1,
                "A 60 cm curved-front aquarium with a matching stand, lid and built-in LED strip. Delivery and setup inside the valley are included in the price.",
                "/images/products/aquariums-tanks.jpg"),
            new SeedProduct("Neon Tetra", "neon-tetra", "fish-livestock",
                120m, 70m, 80, 20,
                "Quarantined neon tetras, sold per fish. They colour up and school tightly in a planted tank from eight fish upwards.",
                "/images/products/fish-livestock.jpg"),
            new SeedProduct("Guppy Pair", "guppy-pair", "fish-livestock",
                250m, 150m, 30, 10,
                "A male and female guppy pair, bred locally and already used to Kathmandu tap water. Hardy first fish for a new tank.",
                "/images/products/fish-livestock.jpg"),
            new SeedProduct("Betta splendens (Male)", "betta-splendens-male", "fish-livestock",
                900m, 600m, 12, 4,
                "A single male betta in a range of colours. House one per tank, 20 litres or more, with peaceful tank mates or none at all.",
                "/images/products/fish-livestock.jpg"),
            new SeedProduct("Anubias Nana Potted", "anubias-nana-potted", "aquatic-plants",
                450m, 260m, 25, 8,
                "A potted Anubias nana that ties easily to driftwood or rock. Grows in low light without CO2, and the fish leave it alone.",
                "/images/products/aquatic-plants.jpg"),
            new SeedProduct("Java Moss Cup", "java-moss-cup", "aquatic-plants",
                350m, 200m, 18, 6,
                "A cup of Java moss for carpeting, moss walls or cover for fry. It tolerates almost any tank and any light.",
                "/images/products/aquatic-plants.jpg"),
            new SeedProduct("Tropical Flake Food 100g", "tropical-flake-food-100g", "fish-food",
                450m, 290m, 24, 10,
                "A daily flake food for community tanks, with spirulina for colour and easy digestion. One tub lasts a small tank months.",
                "/images/products/fish-food.jpg"),
            new SeedProduct("Sinking Pleco Wafers 120g", "sinking-pleco-wafers-120g", "fish-food",
                690m, 450m, 16, 6,
                "Sinking wafers for plecos, loaches and catfish, fed after lights out so the bottom feeders get their share.",
                "/images/products/fish-food.jpg"),
            new SeedProduct("Sponge Filter with Air Stone", "sponge-filter-air-stone", "filters-media",
                850m, 520m, 15, 5,
                "A quiet air-driven sponge filter for fry tanks and quarantine tanks. Includes the air stone and tubing; run it with any air pump.",
                "/images/products/filters-media.jpg"),
            new SeedProduct("Ceramic Bio Media 1kg", "ceramic-bio-media-1kg", "filters-media",
                1_250m, 800m, 10, 4,
                "Porous ceramic rings that give nitrifying bacteria somewhere to live. One kilogram is enough biological media for tanks up to 200 litres.",
                "/images/products/filters-media.jpg"),
            new SeedProduct("Submersible Return Pump 1200 L/h", "submersible-return-pump-1200", "pumps-aeration",
                3_200m, 2_300m, 8, 3,
                "A quiet submersible pump with adjustable flow for sumps and large filters. 1200 litres per hour at zero head, with a 1.5 m cable.",
                "/images/products/pumps-aeration.jpg"),
            new SeedProduct("Dual Outlet Air Pump", "dual-outlet-air-pump", "pumps-aeration",
                1_800m, 1_250m, 9, 3,
                "A twin-outlet air pump that runs two sponge filters or air stones at once. Adjustable output and quiet rubber feet.",
                "/images/products/pumps-aeration.jpg"),
            new SeedProduct("LED Planted Light 60cm", "led-planted-light-60cm", "lighting",
                4_900m, 3_500m, 7, 2,
                "A 60 cm LED bar with a full spectrum for planted tanks, a built-in dimmer and a daily timer. Sits on the tank rim or hangs from a bracket.",
                "/images/products/lighting.jpg"),
            new SeedProduct("Submersible Heater 200W", "submersible-heater-200w", "heaters-chillers",
                1_650m, 1_100m, 11, 4,
                "A 200 W glass heater with an external thermostat dial, sized for tanks up to 200 litres. Holds the 25–27 °C that most tropical fish want.",
                "/images/products/heaters-chillers.jpg"),
            new SeedProduct("Driftwood Branch (Medium)", "driftwood-branch-medium", "decorations",
                1_200m, 700m, 9, 3,
                "A natural driftwood branch for aquascapes. Sinks after a short soak and releases tannins, which suit South American fish.",
                "/images/products/decorations.jpg"),
            new SeedProduct("Water Conditioner 250ml", "water-conditioner-250ml", "water-care",
                750m, 480m, 20, 8,
                "Removes chlorine and chloramine from tap water and protects fish through a water change. 250 ml treats about 2,500 litres.",
                "/images/products/water-care.jpg"),
            new SeedProduct("Freshwater Master Test Kit", "freshwater-master-test-kit", "water-care",
                2_600m, 1_900m, 6, 2,
                "Liquid tests for pH, ammonia, nitrite and nitrate — the four numbers that explain almost every fish loss. Around 800 tests in the box.",
                "/images/products/water-care.jpg"),
            new SeedProduct("Algae Magnet Cleaner", "algae-magnet-cleaner", "accessories",
                650m, 400m, 14, 5,
                "A two-piece magnetic cleaner for glass tanks up to 8 mm. The inner pad floats, so it is easy to retrieve when it slips off.",
                "/images/products/accessories.jpg"),
            new SeedProduct("Gravel Siphon Cleaner", "gravel-siphon-cleaner", "accessories",
                550m, 330m, 16, 6,
                "A self-starting siphon for water changes and for lifting waste out of the gravel bed instead of just stirring it up.",
                "/images/products/accessories.jpg")
        };

        var now = DateTime.UtcNow;
        var added = 0;

        foreach (var seed in seeds)
        {
            if (!categoryIds.TryGetValue(seed.CategorySlug, out var categoryId))
            {
                continue;
            }

            var product = new Product
            {
                Name = seed.Name,
                Slug = seed.Slug,
                CategoryId = categoryId,
                Description = seed.Description,
                Price = seed.Price,
                ImagePath = seed.ImagePath,
                StockQuantity = seed.Stock,
                LowStockThreshold = seed.LowStockLevel,
                IsActive = true,
                CreatedAt = now
            };

            // Opening stock is never typed straight in: it enters the ledger as a
            // purchase, so stock value and the movement history start from a real entry.
            product.StockMovements.Add(new StockMovement
            {
                Type = StockMovementType.Purchase,
                Quantity = seed.Stock,
                UnitCost = seed.UnitCost,
                Note = "Opening stock",
                CreatedAt = now
            });

            dbContext.Products.Add(product);
            added++;
        }

        await dbContext.SaveChangesAsync();
        logger.LogInformation("Seeded {Count} products.", added);
    }

    private sealed record SeedProduct(
        string Name,
        string Slug,
        string CategorySlug,
        decimal Price,
        decimal UnitCost,
        int Stock,
        int LowStockLevel,
        string Description,
        string ImagePath);

    private static async Task SeedRolesAsync(IServiceProvider services, ILogger logger)
    {
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

        foreach (var roleName in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                await roleManager.CreateAsync(new IdentityRole(roleName));
                logger.LogInformation("Seeded role {Role}.", roleName);
            }
        }
    }

    /// <summary>
    /// Creates the first administrator from the "SeedAdmin" configuration
    /// section. Credentials are never hard-coded in source: they come from
    /// appsettings.Development.json locally, or user-secrets / environment
    /// variables in any other environment.
    /// </summary>
    private static async Task SeedAdministratorAsync(
        IServiceProvider services,
        IConfiguration configuration,
        ILogger logger)
    {
        var email = configuration["SeedAdmin:Email"];
        var password = configuration["SeedAdmin:Password"];
        var fullName = configuration["SeedAdmin:FullName"] ?? "AquaNepal Administrator";

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogInformation("No SeedAdmin credentials configured; skipping administrator seeding.");
            return;
        }

        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var existing = await userManager.FindByEmailAsync(email);

        if (existing is null)
        {
            var admin = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = fullName,
                EmailConfirmed = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            var created = await userManager.CreateAsync(admin, password);

            if (!created.Succeeded)
            {
                logger.LogError("Could not create the seeded administrator: {Errors}",
                    string.Join("; ", created.Errors.Select(error => error.Description)));
                return;
            }

            existing = admin;
            logger.LogInformation("Seeded administrator account {Email}.", email);
        }

        if (!await userManager.IsInRoleAsync(existing, AppRoles.Admin))
        {
            await userManager.AddToRoleAsync(existing, AppRoles.Admin);
            logger.LogInformation("Granted the Admin role to {Email}.", email);
        }
    }
}
