using System.Data.Common;
using ServiceMind.ServiceDesk.Operations;
using ServiceMind.ServiceDesk.Desk;

namespace ServiceMind.ServiceDesk.MajorIncidents;

internal static class MajorData
{
    internal static void Initialise(Sql sql) => sql.Write(db =>
    {
        if (sql.IsPostgres) db.Scalar("SELECT pg_advisory_xact_lock(434582148308)");
        return db.Execute("""
            CREATE TABLE IF NOT EXISTS major_incidents (
                tenant TEXT NOT NULL, id TEXT NOT NULL, service TEXT NOT NULL, title TEXT NOT NULL,
                commander_id TEXT NOT NULL, state TEXT NOT NULL, revision INTEGER NOT NULL,
                created_at BIGINT NOT NULL, recovered_at BIGINT, review TEXT,
                PRIMARY KEY(tenant,id));
            CREATE INDEX IF NOT EXISTS major_by_service ON major_incidents(tenant,service,created_at,id);
            CREATE TABLE IF NOT EXISTS major_incident_links (
                tenant TEXT NOT NULL, major_id TEXT NOT NULL, incident_id TEXT NOT NULL, linked_revision INTEGER NOT NULL,
                PRIMARY KEY(tenant,major_id,incident_id),
                FOREIGN KEY(tenant,major_id) REFERENCES major_incidents(tenant,id),
                FOREIGN KEY(tenant,incident_id) REFERENCES desk_incidents(tenant,id));
            CREATE INDEX IF NOT EXISTS major_by_incident ON major_incident_links(tenant,incident_id,major_id);
            CREATE TABLE IF NOT EXISTS major_communications (
                tenant TEXT NOT NULL, major_id TEXT NOT NULL, revision INTEGER NOT NULL,
                status TEXT NOT NULL, message TEXT NOT NULL, published_at BIGINT NOT NULL,
                PRIMARY KEY(tenant,major_id,revision), FOREIGN KEY(tenant,major_id) REFERENCES major_incidents(tenant,id));
            CREATE TABLE IF NOT EXISTS recovery_runs (
                tenant TEXT NOT NULL, id TEXT NOT NULL, major_id TEXT NOT NULL, major_revision INTEGER NOT NULL,
                requester_id TEXT NOT NULL, diagnosis TEXT NOT NULL, guidance TEXT NOT NULL,
                article_id TEXT, article_revision INTEGER, state TEXT NOT NULL, revision INTEGER NOT NULL,
                reviewer_id TEXT, approved_until BIGINT, created_at BIGINT NOT NULL, next_check BIGINT NOT NULL,
                outcome TEXT, PRIMARY KEY(tenant,id), FOREIGN KEY(tenant,major_id) REFERENCES major_incidents(tenant,id));
            CREATE INDEX IF NOT EXISTS recovery_due ON recovery_runs(state,next_check,tenant,id);
            CREATE INDEX IF NOT EXISTS recovery_by_major ON recovery_runs(tenant,major_id,created_at,id);
            CREATE UNIQUE INDEX IF NOT EXISTS recovery_active ON recovery_runs(tenant,major_id)
                WHERE state IN ('pending-review','approved','awaiting-confirmation');
            CREATE TABLE IF NOT EXISTS recovery_targets (
                tenant TEXT NOT NULL, run_id TEXT NOT NULL, incident_id TEXT NOT NULL, expected_revision INTEGER NOT NULL,
                initial_state TEXT NOT NULL, PRIMARY KEY(tenant,run_id,incident_id),
                FOREIGN KEY(tenant,run_id) REFERENCES recovery_runs(tenant,id),
                FOREIGN KEY(tenant,incident_id) REFERENCES desk_incidents(tenant,id));
            """);
    });

    private const string Columns = "SELECT id,service,title,commander_id,state,revision,created_at,recovered_at,review FROM major_incidents";
    private static MajorIncident Row(DbDataReader r) => new(r.GetString(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetString(4),
        r.GetInt32(5),r.GetInt64(6),r.IsDBNull(7)?null:r.GetInt64(7),OperationsData.NullableString(r,8));
    internal static MajorIncident? Load(Sql.Session db,string tenant,string id) => db.Query(Columns+" WHERE tenant=$p0 AND id=$p1",Row,tenant,id).SingleOrDefault();
    internal static List<MajorIncident> List(Sql.Session db,string tenant,string service) => db.Query(
        Columns+" WHERE tenant=$p0 AND service=$p1 ORDER BY created_at DESC,id LIMIT 100",Row,tenant,service);
    internal static List<LinkedIncident> Links(Sql.Session db,string tenant,string id) => db.Query("""
        SELECT l.incident_id,l.linked_revision,i.revision,i.service,i.queue,i.priority,i.state,i.symptoms,i.verified_at,
            a.acknowledged_at,CASE WHEN i.owner_id LIKE 'monitor:%' THEN 1 ELSE 0 END
        FROM major_incident_links l JOIN desk_incidents i ON i.tenant=l.tenant AND i.id=l.incident_id
        LEFT JOIN desk_on_call_alerts a ON a.tenant=i.tenant AND a.incident_id=i.id
        WHERE l.tenant=$p0 AND l.major_id=$p1 ORDER BY l.incident_id
        """,r=>new LinkedIncident(r.GetString(0),r.GetInt32(1),r.GetInt32(2),r.GetString(3),r.GetString(4),r.GetString(5),
            r.GetString(6),r.GetString(7),r.IsDBNull(8)?null:r.GetInt64(8),r.IsDBNull(9)?null:r.GetInt64(9),r.GetInt32(10)==1),tenant,id);

    internal static bool VisibleLink(LinkedIncident link,MajorIncident item) => link.Service==item.Service && link.Queue==DeskAccess.SpecialistQueue(item.Service);
    internal static bool ActiveRun(Sql.Session db,string tenant,string id) => db.Scalar("""
        SELECT 1 FROM recovery_runs WHERE tenant=$p0 AND major_id=$p1
            AND state IN ('pending-review','approved','awaiting-confirmation')
        """,tenant,id) is not null;

    internal static void Save(Sql.Session db,string tenant,MajorIncident item,string actor,string action,string detail,long now)
    {
        db.Execute("UPDATE major_incidents SET commander_id=$p2,state=$p3,revision=$p4,recovered_at=$p5,review=$p6 WHERE tenant=$p0 AND id=$p1",
            tenant,item.Id,item.Commander,item.State,item.Revision,item.RecoveredAt,item.Review);
        Audit(db,tenant,"major",item.Id,item.Revision,actor,action,detail,now);
    }

    internal static void Audit(Sql.Session db,string tenant,string kind,string id,int revision,string actor,string action,string detail,long now) =>
        db.Execute("INSERT INTO ops_activity VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7)",tenant,kind,id,revision,actor,action,detail,now);
}

internal sealed record MajorIncident(string Id,string Service,string Title,string Commander,string State,int Revision,long CreatedAt,long? RecoveredAt,string? Review);
internal sealed record LinkedIncident(string Id,int LinkedRevision,int Revision,string Service,string Queue,string Priority,string State,string Symptoms,long? VerifiedAt,long? AcknowledgedAt,bool IsMonitoring);
