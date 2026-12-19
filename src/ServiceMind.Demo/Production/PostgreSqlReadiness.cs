using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace ServiceMind.Demo;

internal sealed class PostgreSqlReadiness(NpgsqlDataSource database) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct)
    {
        await using var command = database.CreateCommand("""
            SELECT to_regclass('public.plan_authority') IS NOT NULL
                AND to_regclass('public.outbox') IS NOT NULL
            """);
        command.CommandTimeout = 3;
        try
        {
            return await command.ExecuteScalarAsync(ct) is true
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("Run the application migration first.");
        }
        catch (NpgsqlException)
        {
            return HealthCheckResult.Unhealthy("PostgreSQL is not available.");
        }
    }
}
