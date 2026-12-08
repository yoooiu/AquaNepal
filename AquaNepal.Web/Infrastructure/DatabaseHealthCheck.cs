using AquaNepal.Web.Data;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace AquaNepal.Web.Infrastructure;

/// <summary>
/// Readiness probe: can the application actually reach its database? The query
/// is the cheapest one SQL Server offers, so a health poll cannot become load.
/// </summary>
public class DatabaseHealthCheck : IHealthCheck
{
    private readonly ApplicationDbContext _db;

    public DatabaseHealthCheck(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));

            var canConnect = await _db.Database.CanConnectAsync(timeout.Token);

            return canConnect
                ? HealthCheckResult.Healthy("The database answered.")
                : HealthCheckResult.Unhealthy("The database did not answer.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("The database check failed.", ex);
        }
    }
}
