using ClientPortal.Api.Data;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ClientPortal.Api.Health;

public sealed class DatabaseHealthCheck(ApplicationDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            return await db.Database.CanConnectAsync(ct)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("Database unreachable.");
        }
        catch (Exception ex)
        {
            // Do not leak connection details in the response.
            return HealthCheckResult.Unhealthy("Database unreachable.", ex);
        }
    }
}
