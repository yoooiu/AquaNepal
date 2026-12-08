using AquaNepal.Web.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AquaNepal.Tests.Integration;

/// <summary>
/// Runs the real ASP.NET Core pipeline (routing, Identity, authorization,
/// antiforgery, Razor views) against a throwaway SQLite database, so tests
/// never touch the development SQL Server database.
/// </summary>
public class AquaNepalWebAppFactory : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@aquanepal.com";
    public const string AdminPassword = "Admin@12345";

    private readonly SqliteConnection _connection = new("Filename=:memory:");

    public AquaNepalWebAppFactory()
    {
        // The app reads configuration before the test host's ConfigureAppConfiguration
        // callbacks run, so these are supplied as environment variables instead.
        Environment.SetEnvironmentVariable("Database__ApplyMigrationsOnStartup", "false");
        Environment.SetEnvironmentVariable("SeedAdmin__FullName", "Test Administrator");
        Environment.SetEnvironmentVariable("SeedAdmin__Email", AdminEmail);
        Environment.SetEnvironmentVariable("SeedAdmin__Password", AdminPassword);
        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection",
            "Server=unused;Database=unused;Trusted_Connection=True;");

        // Tests post forms the instant they render, and must never send the
        // daily digest from a test host.
        Environment.SetEnvironmentVariable("AntiSpam__MinSubmitSeconds", "0");
        Environment.SetEnvironmentVariable("Digest__Enabled", "false");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureServices(services =>
        {
            // Replace the SQL Server provider registered by Program.cs.
            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
            services.RemoveAll<ApplicationDbContext>();

            _connection.Open();
            services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection));

            // Build the schema before the app's startup seeder runs.
            using var provider = services.BuildServiceProvider();
            using var scope = provider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Database.EnsureCreated();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            _connection.Dispose();
        }
    }
}
