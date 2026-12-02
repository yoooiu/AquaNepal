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
