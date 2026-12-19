namespace ServiceMind.ServiceDesk.Inventory;

internal static class InventoryData
{
    internal static void Initialise(Sql sql)=>sql.Write(db=>
    {
        if(sql.IsPostgres)db.Scalar("SELECT pg_advisory_xact_lock(434582148313)");
        return db.Execute("""
            CREATE TABLE IF NOT EXISTS inventory_dependency_history (
                tenant TEXT NOT NULL,dependent_id TEXT NOT NULL,revision INTEGER NOT NULL,dependency_id TEXT NOT NULL,
                action TEXT NOT NULL,actor_id TEXT NOT NULL,changed_at BIGINT NOT NULL,
                PRIMARY KEY(tenant,dependent_id,revision),
                FOREIGN KEY(tenant,dependent_id) REFERENCES ops_ci(tenant,id),
                FOREIGN KEY(tenant,dependency_id) REFERENCES ops_ci(tenant,id));
            CREATE TABLE IF NOT EXISTS discovery_cursors (
                tenant TEXT NOT NULL,connector_id TEXT NOT NULL,service TEXT NOT NULL,last_sequence BIGINT NOT NULL,
                PRIMARY KEY(tenant,connector_id,service));
            CREATE TABLE IF NOT EXISTS discovery_batches (
                tenant TEXT NOT NULL,connector_id TEXT NOT NULL,service TEXT NOT NULL,batch_id TEXT NOT NULL,
                sequence BIGINT NOT NULL,fingerprint TEXT NOT NULL,item_count INTEGER NOT NULL,received_at BIGINT NOT NULL,
                PRIMARY KEY(tenant,connector_id,service,batch_id));
            CREATE INDEX IF NOT EXISTS discovery_batch_rate ON discovery_batches(tenant,service,received_at);
            CREATE TABLE IF NOT EXISTS discovery_observations (
                tenant TEXT NOT NULL,id TEXT NOT NULL,connector_id TEXT NOT NULL,service TEXT NOT NULL,external_id TEXT NOT NULL,
                name TEXT NOT NULL,kind TEXT NOT NULL,criticality TEXT NOT NULL,revision INTEGER NOT NULL,state TEXT NOT NULL,
                ci_id TEXT,reviewed_revision INTEGER,reviewer_id TEXT,review_note TEXT,last_seen BIGINT NOT NULL,
                PRIMARY KEY(tenant,id),UNIQUE(tenant,external_id),UNIQUE(tenant,ci_id),
                FOREIGN KEY(tenant,ci_id) REFERENCES ops_ci(tenant,id));
            CREATE INDEX IF NOT EXISTS discovery_service ON discovery_observations(tenant,service,id);
            CREATE INDEX IF NOT EXISTS discovery_service_state ON discovery_observations(tenant,service,state,id);
            CREATE TABLE IF NOT EXISTS discovery_reviews (
                tenant TEXT NOT NULL,observation_id TEXT NOT NULL,revision INTEGER NOT NULL,
                reviewer_id TEXT NOT NULL,decision TEXT NOT NULL,note TEXT NOT NULL,ci_id TEXT,ci_revision INTEGER,reviewed_at BIGINT NOT NULL,source_snapshot TEXT NOT NULL,expected_ci_revision INTEGER,
                PRIMARY KEY(tenant,observation_id,revision),
                FOREIGN KEY(tenant,observation_id) REFERENCES discovery_observations(tenant,id));
            """);
    });
}
