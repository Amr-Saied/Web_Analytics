using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using WebAnalytics.Shared.Data;

namespace WebAnalytics.Api.HealthChecks;

/// <summary>
/// Health check for database connectivity
/// </summary>
public class DatabaseHealthCheck : IHealthCheck
{
    private readonly WebAnalyticsDbContext _context;

    public DatabaseHealthCheck(WebAnalyticsDbContext context)
    {
        _context = context;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            // Check database connection
            var canConnect = await _context.Database.CanConnectAsync(cancellationToken);

            if (!canConnect)
            {
                return HealthCheckResult.Unhealthy("Cannot connect to database");
            }

            // Optional: Check if database has tables (migrations applied)
            var hasUsers = await _context.Users.AnyAsync(cancellationToken);

            return HealthCheckResult.Healthy("Database is healthy and accessible");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Database health check failed", exception: ex);
        }
    }
}
