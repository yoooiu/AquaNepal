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
            var applyMigrations = configuration.GetValue("Database:ApplyMigrationsOnStartup", environment.IsDevelopment());

            if (applyMigrations)
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                await dbContext.Database.MigrateAsync();
                logger.LogInformation("Database migrations applied.");
            }

            await NormaliseCustomerPhoneNumbersAsync(scope.ServiceProvider, logger);
            await SeedRolesAsync(scope.ServiceProvider, logger);
            await SeedServicesAsync(scope.ServiceProvider, logger);
            await SeedMaintenancePlansAsync(scope.ServiceProvider, logger);
            await SeedContentAsync(scope.ServiceProvider, logger);
            await SeedProductCategoriesAsync(scope.ServiceProvider, logger);
            await SeedProductsAsync(scope.ServiceProvider, logger);
            await ProductCategoryMaintenance.ApplyAsync(
                scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(), logger);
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
                BookingPrompt = "Tank size, the room or wall, freshwater, planted or reef, and your budget. A photo of the space helps.",
                BasePrice = 18000m,
                DurationMinutes = 240,
                Icon = "bi-tools"
            },
            new Service
            {
                Name = "Aquarium Cleaning",
                Slug = "aquarium-cleaning",
                Description = "Deep cleaning of glass, substrate, decorations and filters, with a partial water change and water quality check.",
                BookingPrompt = "Tank size, when it was last cleaned, and what you see: algae, cloudy water or dirty glass.",
                BasePrice = 2500m,
                DurationMinutes = 90,
                Icon = "bi-stars"
            },
            new Service
            {
                Name = "Aquarium Maintenance",
                Slug = "aquarium-maintenance",
                Description = "Scheduled weekly, fortnightly or monthly visits that keep your tank stable, clear and healthy all year round.",
                BookingPrompt = "Tank size, how often you want visits, and what the tank is like now.",
                BasePrice = 3500m,
                DurationMinutes = 60,
                Icon = "bi-calendar2-week"
            },
            new Service
            {
                Name = "Aquarium Repair",
                Slug = "aquarium-repair",
                Description = "Leak repair, resealing, filter and pump servicing, lighting fixes and replacement of worn equipment.",
                BookingPrompt = "What is wrong: leaking seal, cracked glass, filter, pump or light. A photo of the fault helps.",
                BasePrice = 0m,
                DurationMinutes = 90,
                Icon = "bi-wrench-adjustable"
            },
            new Service
            {
                Name = "Aquarium Consultation",
                Slug = "aquarium-consultation",
                Description = "One-to-one advice on tank size, placement, equipment, budgeting and livestock for homes, offices and restaurants.",
                BookingPrompt = "The space, your budget and what you want from the tank. No tank yet is fine.",
                BasePrice = 1500m,
                DurationMinutes = 45,
                Icon = "bi-chat-square-text"
            },
            new Service
            {
                Name = "Fish Health Consultation",
                Slug = "fish-health-consultation",
                Description = "Diagnosis and treatment plans for disease, parasites, algae outbreaks and sudden livestock losses.",
                BookingPrompt = "Which fish, what you see, when it started, and any losses. A photo or video helps.",
                BasePrice = 2000m,
                DurationMinutes = 45,
                Icon = "bi-heart-pulse"
            },
            new Service
            {
                Name = "Aquascaping",
                Slug = "aquascaping",
                Description = "Nature-style layouts with driftwood, stone and live plants, arranged by aquascapers who build them for a living.",
                BookingPrompt = "Tank size and shape, stone, wood or plants you like, and a photo of a tank you admire.",
                BasePrice = 12000m,
                DurationMinutes = 240,
                Icon = "bi-tree"
            },
            new Service
            {
                Name = "Custom Aquarium Projects",
                Slug = "custom-aquarium-projects",
                Description = "Built-in and large-format aquariums for lobbies, cafés and corporate spaces, delivered as a turnkey project.",
                BookingPrompt = "The space, the size, your budget and the look you want. Photos of the room help.",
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
    /// <summary>
    /// The three maintenance plans the business already advertises. They are
    /// reference data: existing rows are never overwritten, because the plans
    /// are edited in the admin area once the database is in use.
    /// </summary>
    private static async Task SeedMaintenancePlansAsync(IServiceProvider services, ILogger logger)
    {
        var dbContext = services.GetRequiredService<ApplicationDbContext>();

        if (await dbContext.MaintenancePlans.AnyAsync())
        {
            return;
        }

        dbContext.MaintenancePlans.AddRange(
            new MaintenancePlan
            {
                Frequency = "Weekly",
                Title = "Reef & heavily stocked",
                Description = "Best for marine tanks, large cichlid setups and aquariums with high bioload.",
                PriceText = "From NPR 6,500 / month",
                SortOrder = 1
            },
            new MaintenancePlan
            {
                Frequency = "Fortnightly",
                Title = "Most community tanks",
                Description = "The usual choice for planted and freshwater community aquariums.",
                PriceText = "From NPR 4,500 / month",
                SortOrder = 2
            },
            new MaintenancePlan
            {
                Frequency = "Monthly",
                Title = "Low-stock, low-tech tanks",
                Description = "For lightly stocked tanks with strong filtration and easy plants.",
                PriceText = "From NPR 3,500 / visit",
                SortOrder = 3
            });

        await dbContext.SaveChangesAsync();
        logger.LogInformation("Seeded the maintenance plans.");
    }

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
                Name = "Filter Media",
                Slug = "filters-media",
                Description = "Canister filters, sponge filters, internal filters and filter media.",
                Icon = "bi-filter",
                Examples = "Sponges, ceramic, bio-balls",
                ImagePath = "/images/products/filters-media.jpg",
                SortOrder = 5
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
            new SeedProduct("LED Planted Light 60cm", "led-planted-light-60cm", "lighting",
                4_900m, 3_500m, 7, 2,
                "A 60 cm LED bar with a full spectrum for planted tanks, a built-in dimmer and a daily timer. Sits on the tank rim or hangs from a bracket.",
                "/images/products/lighting.jpg"),
            new SeedProduct("Driftwood Branch (Medium)", "driftwood-branch-medium", "decorations",
                1_200m, 700m, 9, 3,
                "A natural driftwood branch for aquascapes. Sinks after a short soak and releases tannins, which suit South American fish.",
                "/images/products/decorations.jpg"),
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

    /// <summary>
    /// The gallery, FAQ and testimonial copy that used to live in code. Seeding
    /// each list only when it is empty preserves every admin edit afterwards.
    /// </summary>
    private static async Task SeedContentAsync(IServiceProvider services, ILogger logger)
    {
        var dbContext = services.GetRequiredService<ApplicationDbContext>();
        var added = 0;

        if (!await dbContext.ContentEntries.AnyAsync(entry => entry.Kind == ContentKind.Gallery))
        {
            dbContext.ContentEntries.AddRange(
                new ContentEntry
                {
                    Kind = ContentKind.Gallery,
                    Title = "Planted community tank",
                    Body = "120 cm nature aquarium with carpeting plants and neon tetras.",
                    ImagePath = "/images/gallery-planted.jpg",
                    SortOrder = 1
                },
                new ContentEntry
                {
                    Kind = ContentKind.Gallery,
                    Title = "Reef display",
                    Body = "Mixed reef tank with soft and LPS corals, maintained monthly.",
                    ImagePath = "/images/gallery-reef.jpg",
                    SortOrder = 2
                },
                new ContentEntry
                {
                    Kind = ContentKind.Gallery,
                    Title = "Living-room installation",
                    Body = "Built-in aquascape with concealed filtration and automated lighting.",
                    ImagePath = "/images/hero-aquarium.jpg",
                    SortOrder = 3
                },
                new ContentEntry
                {
                    Kind = ContentKind.Gallery,
                    Title = "Maintenance visit",
                    Body = "Routine glass cleaning, filter service and water parameter testing.",
                    ImagePath = "/images/service-maintenance.jpg",
                    SortOrder = 4
                },
                new ContentEntry
                {
                    Kind = ContentKind.Gallery,
                    Title = "AquariaNepal showroom",
                    Body = "Our Jhamsikhel showroom with running display tanks and livestock.",
                    ImagePath = "/images/showroom.jpg",
                    SortOrder = 5
                },
                new ContentEntry
                {
                    Kind = ContentKind.Gallery,
                    Title = "Equipment & supplies",
                    Body = "Filters, conditioners, food and tools stocked for same-day pickup.",
                    ImagePath = "/images/products-supplies.jpg",
                    SortOrder = 6
                });

            added += 6;
        }

        if (!await dbContext.ContentEntries.AnyAsync(entry => entry.Kind == ContentKind.Faq))
        {
            dbContext.ContentEntries.AddRange(
                Faq("Do you install aquariums outside Kathmandu?", "We install and maintain aquariums across Kathmandu, Lalitpur and Bhaktapur. Projects outside the valley are taken case by case, with transport and travel quoted separately.", 1),
                Faq("How long does a new aquarium take to set up?", "A standard freshwater tank is installed within three to four days of the site visit. A planted or reef tank needs two to four weeks of cycling before livestock is added, and we schedule those visits for you.", 2),
                Faq("What does a maintenance visit include?", "Every visit covers glass cleaning, substrate siphoning, a partial water change, filter rinsing, equipment inspection and water parameter testing. We record each visit in your aquarium's history.", 3),
                Faq("Can you look after an aquarium I already own?", "Yes. We start with an inspection of the tank, filtration and livestock, then recommend either a maintenance plan or the repairs needed before one starts.", 4),
                Faq("Do you sell fish and plants separately?", "Yes. Livestock, plants, food, equipment and water-care products are available at our Lalitpur showroom, and can be added to your maintenance invoice.", 5),
                Faq("How do I book an appointment?", "Call us on +977 9812 345 678, message us on WhatsApp, or send a request through the Book an Appointment page. Our team confirms every request by phone.", 6),
                Faq("What payment methods do you accept?", "Cash, bank transfer and digital wallets such as eSewa and Khalti. Invoices are issued in Nepalese Rupees (NPR).", 7),
                Faq("What happens if my fish get sick?", "Book a fish health consultation. We test the water, inspect the livestock and give you a written treatment plan with the medication and dosing schedule.", 8));

            added += 8;
        }

        if (!await dbContext.ContentEntries.AnyAsync(entry => entry.Kind == ContentKind.Testimonial))
        {
            dbContext.ContentEntries.AddRange(
                Testimonial("They installed a 4 ft planted tank in our restaurant lobby and have kept it spotless for two years. Guests ask about it every day.", "Sujata Shrestha", "Restaurant owner, Jhamsikhel", 1),
                Testimonial("I had lost three batches of fish before AquariaNepal tested my water and fixed the filtration. Not a single loss since.", "Bikash Tamang", "Home aquarist, Baneshwor", 2),
                Testimonial("Clear pricing, punctual technicians and a proper written report after every visit. Exactly what an office needs.", "Anisha Gurung", "Facilities manager, Sanepa", 3));

            added += 3;
        }

        if (added > 0)
        {
            await dbContext.SaveChangesAsync();
            logger.LogInformation("Seeded {Count} gallery, FAQ and testimonial entries.", added);
        }
    }

    private static ContentEntry Faq(string question, string answer, int order) => new()
    {
        Kind = ContentKind.Faq,
        Title = question,
        Body = answer,
        SortOrder = order
    };

    private static ContentEntry Testimonial(string quote, string author, string role, int order) => new()
    {
        Kind = ContentKind.Testimonial,
        Title = author,
        Body = quote,
        Author = author,
        AuthorRole = role,
        Rating = 5,
        SortOrder = order
    };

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
