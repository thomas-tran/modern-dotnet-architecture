using System.Data.Common;
using System.Security.Cryptography;
using System.Text.Json;
using ServiceMind.ServiceDesk.Desk;

namespace ServiceMind.ServiceDesk.Operations;

internal static class OperationsData
{
    internal static bool IsService(string? service) => service is "vpn" or "payroll";
    internal static bool CanAccess(DemoActor actor, string service) =>
        IsService(service) && DeskAccess.CanHandle(actor, DeskAccess.SpecialistQueue(service));
    internal static bool Any(DemoActor actor) => CanAccess(actor, "vpn") || CanAccess(actor, "payroll");
    internal static bool Text(string? value, int limit = 1000) => !string.IsNullOrWhiteSpace(value) && value.Length <= limit;
    internal static DemoReply Denied() => DemoReply.Reject(403, "A specialist queue assignment is required.");
    internal static DemoReply Hidden() => DemoReply.Reject(404, "Record not found.");
    internal static DemoReply Conflict() => DemoReply.Reject(409, "The record, evidence or permitted action changed. Refresh and review.");
    internal static DemoReply Invalid(string reason) => DemoReply.Reject(400, reason);

    internal static void Initialise(Sql sql) => sql.Write(db =>
    {
        if (sql.IsPostgres) db.Scalar("SELECT pg_advisory_xact_lock(434582148307)");
        return db.Execute("""
            CREATE TABLE IF NOT EXISTS ops_ci (
                tenant TEXT NOT NULL, id TEXT NOT NULL, service TEXT NOT NULL, name TEXT NOT NULL,
                kind TEXT NOT NULL, criticality TEXT NOT NULL, state TEXT NOT NULL, revision INTEGER NOT NULL,
                owner_id TEXT NOT NULL, PRIMARY KEY (tenant,id));
            CREATE INDEX IF NOT EXISTS ops_ci_service ON ops_ci(tenant,service,id);
            CREATE TABLE IF NOT EXISTS ops_dependencies (
                tenant TEXT NOT NULL, dependent_id TEXT NOT NULL, dependency_id TEXT NOT NULL,
                PRIMARY KEY(tenant,dependent_id,dependency_id),
                FOREIGN KEY(tenant,dependent_id) REFERENCES ops_ci(tenant,id),
                FOREIGN KEY(tenant,dependency_id) REFERENCES ops_ci(tenant,id));
            CREATE INDEX IF NOT EXISTS ops_dependency_reverse ON ops_dependencies(tenant,dependency_id,dependent_id);
            CREATE TABLE IF NOT EXISTS ops_problems (
                tenant TEXT NOT NULL, id TEXT NOT NULL, service TEXT NOT NULL, title TEXT NOT NULL,
                state TEXT NOT NULL, revision INTEGER NOT NULL, owner_id TEXT NOT NULL,
                cause TEXT NOT NULL, workaround TEXT NOT NULL, resolution TEXT NOT NULL, created_at BIGINT NOT NULL,
                PRIMARY KEY(tenant,id));
            CREATE INDEX IF NOT EXISTS ops_problems_service ON ops_problems(tenant,service,created_at,id);
            CREATE TABLE IF NOT EXISTS ops_problem_incidents (
                tenant TEXT NOT NULL, problem_id TEXT NOT NULL, incident_id TEXT NOT NULL, incident_revision INTEGER NOT NULL,
                PRIMARY KEY(tenant,problem_id,incident_id),
                FOREIGN KEY(tenant,problem_id) REFERENCES ops_problems(tenant,id),
                FOREIGN KEY(tenant,incident_id) REFERENCES desk_incidents(tenant,id));
            CREATE TABLE IF NOT EXISTS ops_changes (
                tenant TEXT NOT NULL, id TEXT NOT NULL, service TEXT NOT NULL, ci_id TEXT NOT NULL, problem_id TEXT,
                title TEXT NOT NULL, plan TEXT NOT NULL, rollback TEXT NOT NULL, window_start BIGINT NOT NULL, window_end BIGINT NOT NULL,
                state TEXT NOT NULL, revision INTEGER NOT NULL, owner_id TEXT NOT NULL, reviewer_id TEXT,
                risk TEXT, graph_fingerprint TEXT, created_at BIGINT NOT NULL,
                PRIMARY KEY(tenant,id), FOREIGN KEY(tenant,ci_id) REFERENCES ops_ci(tenant,id),
                FOREIGN KEY(tenant,problem_id) REFERENCES ops_problems(tenant,id));
            CREATE INDEX IF NOT EXISTS ops_changes_service ON ops_changes(tenant,service,created_at,id);
            CREATE TABLE IF NOT EXISTS ops_change_versions (
                tenant TEXT NOT NULL, change_id TEXT NOT NULL, revision INTEGER NOT NULL,
                terms TEXT NOT NULL, impact TEXT NOT NULL,
                PRIMARY KEY(tenant,change_id,revision),
                FOREIGN KEY(tenant,change_id) REFERENCES ops_changes(tenant,id));
            CREATE TABLE IF NOT EXISTS ops_activity (
                tenant TEXT NOT NULL, kind TEXT NOT NULL, record_id TEXT NOT NULL, revision INTEGER NOT NULL,
                actor_id TEXT NOT NULL, action TEXT NOT NULL, detail TEXT NOT NULL, at BIGINT NOT NULL,
                PRIMARY KEY(tenant,kind,record_id,revision));
            """);
    });

    internal static void Audit(Sql.Session db, DemoActor actor, string kind, string id, int revision,
        string action, string detail, long now) => db.Execute("INSERT INTO ops_activity VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7)",
        actor.Tenant, kind, id, revision, actor.UserId, action, detail, now);

    internal static List<OperationActivity> Activity(Sql.Session db, DemoActor actor, string kind, string id) => db.Query("""
        SELECT revision,actor_id,action,detail,at FROM ops_activity WHERE tenant=$p0 AND kind=$p1 AND record_id=$p2 ORDER BY revision
        """, r => new OperationActivity(r.GetInt32(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetInt64(4)), actor.Tenant, kind, id);

    internal static string Fingerprint<T>(T data) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(data)));
    internal static string? NullableString(DbDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);
}

internal sealed record OperationActivity(int Revision, string Actor, string Action, string Detail, long At);
