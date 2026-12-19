using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace ServiceMind.Demo;

internal sealed class PostgreSqlReadiness(NpgsqlDataSource database) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct)
    {
        await using var command = database.CreateCommand("""
            SELECT to_regclass('public.plan_authority') IS NOT NULL
                AND to_regclass('public.equipment_dispatch') IS NOT NULL
                AND to_regclass('public.desk_on_call_alerts') IS NOT NULL
                AND to_regclass('public.desk_payroll_lookups') IS NOT NULL
                AND to_regclass('public.desk_knowledge_terms') IS NOT NULL
                AND to_regclass('public.desk_copilot_drafts') IS NOT NULL
                AND to_regclass('public.ops_ci') IS NOT NULL
                AND to_regclass('public.ops_dependencies') IS NOT NULL
                AND to_regclass('public.ops_problems') IS NOT NULL
                AND to_regclass('public.ops_problem_incidents') IS NOT NULL
                AND to_regclass('public.ops_changes') IS NOT NULL
                AND to_regclass('public.ops_change_versions') IS NOT NULL
                AND to_regclass('public.ops_activity') IS NOT NULL
                AND to_regclass('public.major_incidents') IS NOT NULL
                AND to_regclass('public.major_incident_links') IS NOT NULL
                AND to_regclass('public.major_communications') IS NOT NULL
                AND to_regclass('public.recovery_runs') IS NOT NULL
                AND to_regclass('public.recovery_targets') IS NOT NULL
                AND to_regclass('public.sla_policy_versions') IS NOT NULL
                AND to_regclass('public.incident_sla') IS NOT NULL
                AND to_regclass('public.sla_calendar_versions') IS NOT NULL
                AND to_regclass('public.sla_policy_calendar') IS NOT NULL
                AND to_regclass('public.monitoring_events') IS NOT NULL
                AND to_regclass('public.remediation_runs') IS NOT NULL
                AND to_regclass('public.remediation_dispatch_seals') IS NOT NULL
                AND to_regclass('public.inventory_dependency_history') IS NOT NULL
                AND to_regclass('public.discovery_cursors') IS NOT NULL
                AND to_regclass('public.discovery_batches') IS NOT NULL
                AND to_regclass('public.discovery_observations') IS NOT NULL
                AND to_regclass('public.discovery_reviews') IS NOT NULL
                AND to_regclass('public.paging_deliveries') IS NOT NULL
                AND to_regclass('public.paging_activity') IS NOT NULL
                AND to_regclass('public.monitoring_event_signals') IS NOT NULL
                AND to_regclass('public.automation_recipe_evidence') IS NOT NULL
                AND to_regclass('public.automation_evaluations') IS NOT NULL
                AND to_regclass('public.automation_model_deployments') IS NOT NULL
                AND to_regclass('public.automation_proposals') IS NOT NULL
                AND to_regclass('public.remediation_proposal_links') IS NOT NULL
                AND to_regclass('public.pilot_qualification_evidence') IS NOT NULL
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
