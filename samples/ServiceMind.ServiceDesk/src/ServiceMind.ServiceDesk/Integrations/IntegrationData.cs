using ServiceMind.ServiceDesk.Operations;

namespace ServiceMind.ServiceDesk.Integrations;

internal static class IntegrationData
{
    internal static void Initialise(Sql sql)=>sql.Write(db=>
    {
        if(sql.IsPostgres)db.Scalar("SELECT pg_advisory_xact_lock(434582148312)");
        return db.Execute("""
            CREATE TABLE IF NOT EXISTS monitoring_events (
                tenant TEXT NOT NULL,connector_id TEXT NOT NULL,event_id TEXT NOT NULL,service TEXT NOT NULL,target_id TEXT NOT NULL,
                severity TEXT NOT NULL,summary TEXT NOT NULL,incident_id TEXT NOT NULL,received_at BIGINT NOT NULL,
                PRIMARY KEY(tenant,connector_id,event_id),UNIQUE(tenant,incident_id),
                FOREIGN KEY(tenant,target_id) REFERENCES ops_ci(tenant,id),
                FOREIGN KEY(tenant,incident_id) REFERENCES desk_incidents(tenant,id));
            CREATE INDEX IF NOT EXISTS monitoring_service ON monitoring_events(tenant,service,received_at,incident_id);
            CREATE TABLE IF NOT EXISTS monitoring_event_signals (
                tenant TEXT NOT NULL,incident_id TEXT NOT NULL,signal_code TEXT NOT NULL,
                PRIMARY KEY(tenant,incident_id),FOREIGN KEY(tenant,incident_id) REFERENCES monitoring_events(tenant,incident_id));
            CREATE TABLE IF NOT EXISTS remediation_runs (
                tenant TEXT NOT NULL,id TEXT NOT NULL,service TEXT NOT NULL,incident_id TEXT NOT NULL,incident_revision INTEGER NOT NULL,
                target_id TEXT NOT NULL,target_revision INTEGER NOT NULL,graph_fingerprint TEXT NOT NULL,risk TEXT NOT NULL,
                recipe TEXT NOT NULL,operation TEXT NOT NULL,requester_id TEXT NOT NULL,rationale TEXT NOT NULL,
                state TEXT NOT NULL,revision INTEGER NOT NULL,reviewer_id TEXT,approved_until BIGINT,
                provider_reference TEXT,outcome TEXT,verified_at BIGINT,attempts INTEGER NOT NULL,
                created_at BIGINT NOT NULL,next_check BIGINT NOT NULL,lease_id TEXT,lease_until BIGINT,
                PRIMARY KEY(tenant,id),UNIQUE(tenant,operation),FOREIGN KEY(tenant,incident_id) REFERENCES monitoring_events(tenant,incident_id),
                FOREIGN KEY(tenant,target_id) REFERENCES ops_ci(tenant,id));
            CREATE INDEX IF NOT EXISTS remediation_due ON remediation_runs(state,next_check,tenant,id);
            CREATE INDEX IF NOT EXISTS remediation_service ON remediation_runs(tenant,service,created_at,id);
            CREATE TABLE IF NOT EXISTS remediation_dispatch_seals (
                tenant TEXT NOT NULL,run_id TEXT NOT NULL,sealed_at BIGINT NOT NULL,
                PRIMARY KEY(tenant,run_id),FOREIGN KEY(tenant,run_id) REFERENCES remediation_runs(tenant,id));
            INSERT INTO remediation_dispatch_seals
                SELECT tenant,id,next_check FROM remediation_runs
                WHERE provider_reference IS NOT NULL OR state IN ('verifying','needs-attention','completed','failed')
                ON CONFLICT(tenant,run_id) DO NOTHING;
            CREATE UNIQUE INDEX IF NOT EXISTS remediation_active_target ON remediation_runs(tenant,target_id)
                WHERE state IN ('pending-review','approved','executing','uncertain','verifying','needs-attention');
            CREATE UNIQUE INDEX IF NOT EXISTS remediation_active_incident ON remediation_runs(tenant,incident_id)
                WHERE state IN ('pending-review','approved','executing','uncertain','verifying','needs-attention');
            """);
    });
    internal static bool MonitoringRole(DemoActor actor,string service)=>actor.Kind==Sinew.CallerKind.Workload&&actor.ServiceId=="monitoring"&&
        actor.Roles?.Contains(service=="vpn"?"ServiceMind.Monitoring.Vpn":"ServiceMind.Monitoring.Payroll")==true;
    internal static void Audit(Sql.Session db,string tenant,string id,int revision,string actor,string action,string detail,long now)=>
        db.Execute("INSERT INTO ops_activity VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7)",tenant,"remediation",id,revision,actor,action,detail,now);
}
