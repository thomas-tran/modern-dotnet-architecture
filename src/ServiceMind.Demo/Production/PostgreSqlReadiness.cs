using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace ServiceMind.Demo;

internal sealed class PostgreSqlReadiness(NpgsqlDataSource database) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct)
    {
        // One table from each schema the migrate role creates: Requests, Fulfilment, Sinew messaging and the history
        // the host still keeps.
        await using var command = database.CreateCommand("""
            SELECT to_regclass('requests.cases') IS NOT NULL
                AND to_regclass('fulfilment.tasks') IS NOT NULL
                AND to_regclass('servicemind_messages.outbox') IS NOT NULL
                AND to_regclass('public.timeline') IS NOT NULL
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
