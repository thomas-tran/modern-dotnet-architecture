using System.Data.Common;
using ServiceMind.ServiceDesk.Analytics;
using ServiceMind.ServiceDesk.Paging;

namespace ServiceMind.ServiceDesk.Desk;

public sealed class IncidentStore
{
    private readonly Sql sql;
    private readonly TimeProvider clock;

    internal IncidentStore(Sql sql, TimeProvider clock) => (this.sql, this.clock) = (sql, clock);

    internal void Initialise() => sql.Write(db =>
    {
        if (sql.IsPostgres) db.Scalar("SELECT pg_advisory_xact_lock(434582148303)");
        return db.Execute("""
            CREATE TABLE IF NOT EXISTS desk_incidents (
                tenant TEXT NOT NULL, id TEXT NOT NULL, owner_id TEXT NOT NULL, service TEXT NOT NULL,
                symptoms TEXT NOT NULL, impact TEXT NOT NULL, priority TEXT NOT NULL, queue TEXT NOT NULL,
                state TEXT NOT NULL, revision INTEGER NOT NULL, opened_at BIGINT NOT NULL, response_due BIGINT NOT NULL,
                responded_at BIGINT, public_resolution TEXT, verified_at BIGINT,
                PRIMARY KEY (tenant,id));
            CREATE TABLE IF NOT EXISTS desk_incident_activity (
                tenant TEXT NOT NULL, incident_id TEXT NOT NULL, revision INTEGER NOT NULL,
                actor_id TEXT NOT NULL, action TEXT NOT NULL, detail TEXT NOT NULL, at BIGINT NOT NULL,
                PRIMARY KEY (tenant,incident_id,revision),
                FOREIGN KEY (tenant,incident_id) REFERENCES desk_incidents(tenant,id));
            CREATE TABLE IF NOT EXISTS desk_on_call_alerts (
                tenant TEXT NOT NULL, incident_id TEXT NOT NULL, queue TEXT NOT NULL, raised_at BIGINT NOT NULL,
                acknowledged_at BIGINT, acknowledged_by TEXT,
                PRIMARY KEY (tenant,incident_id),
                FOREIGN KEY (tenant,incident_id) REFERENCES desk_incidents(tenant,id));
            CREATE INDEX IF NOT EXISTS desk_incidents_by_queue ON desk_incidents (tenant,queue,opened_at,id);
            CREATE INDEX IF NOT EXISTS desk_incidents_by_owner ON desk_incidents (tenant,owner_id,opened_at,id);
            CREATE INDEX IF NOT EXISTS desk_alerts_by_queue ON desk_on_call_alerts (tenant,queue,raised_at,incident_id)
                WHERE acknowledged_at IS NULL;
            """);
    });

    internal DemoReply Report(DemoActor actor, ReportIncident command)
    {
        if (!actor.IsEmployee) return Denied();
        if (!RequestId.IsValid(command.Id) || command.Service is not ("vpn" or "payroll") ||
            command.Impact is not ("individual" or "multiple" or "organisation") ||
            string.IsNullOrWhiteSpace(command.Symptoms) || command.Symptoms.Length > 1000)
            return DemoReply.Reject(400, "Supply a valid incident ID, service, impact and up to 1,000 characters of symptoms.");

        return sql.Write(db =>
        {
            var symptoms = command.Symptoms.Trim();
            if (Load(db, actor.Tenant, command.Id) is { } prior)
            {
                if (prior.Owner != actor.UserId) return Hidden();
                return prior.Service == command.Service && prior.Impact == command.Impact && prior.Symptoms == symptoms
                    ? DemoReply.Ok(prior) : Conflict();
            }

            return DemoReply.Created(Create(db,actor.Tenant,command.Id,actor.UserId!,command.Service!,symptoms,command.Impact!,DeskAccess.ServiceDesk,"reported",actor.UserId!,Now()));
        });
    }

    internal static Incident Create(Sql.Session db,string tenant,string id,string owner,string service,string symptoms,string impact,string queue,string action,string actor,long now)
    {
        var priority=SlaData.OriginalPriority(impact);
        var policy=SlaData.Current(db,tenant,service,priority);
        var deadlines=SlaData.Deadlines(db,tenant,policy,now);
        var incident=new Incident(id,owner,service,symptoms,impact,priority,queue,"open",1,now,deadlines.Response,null,null,null);
        db.Execute("""
            INSERT INTO desk_incidents
                (tenant,id,owner_id,service,symptoms,impact,priority,queue,state,revision,opened_at,response_due)
            VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8,$p9,$p10,$p11)
            """,tenant,incident.Id,incident.Owner,incident.Service,incident.Symptoms,incident.Impact,incident.Priority,incident.Queue,incident.State,incident.Revision,incident.OpenedAt,incident.ResponseDue);
        SlaData.Assign(db,tenant,incident,policy,deadlines.Resolution);
        db.Execute("INSERT INTO desk_incident_activity VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6)",tenant,id,1,actor,action,"Incident recorded.",now);
        if(priority=="p1")RaiseAlert(db,tenant,incident,now);
        return incident;
    }

    internal DemoReply Read(DemoActor actor, string? id) => sql.Read(db =>
    {
        if (id is null)
            return DemoReply.Ok(db.Query("""
                SELECT id,owner_id,service,symptoms,impact,priority,queue,state,revision,opened_at,response_due,
                    responded_at,public_resolution,verified_at FROM desk_incidents
                WHERE tenant=$p0 AND (owner_id=$p1 OR ($p2=1 AND queue='service-desk')
                    OR ($p3=1 AND queue='network-support') OR ($p4=1 AND queue='payroll-support'))
                ORDER BY opened_at DESC,id
                """, ReadIncident, actor.Tenant, actor.UserId, DeskAccess.CanHandle(actor, DeskAccess.ServiceDesk),
                DeskAccess.CanHandle(actor, DeskAccess.NetworkSupport), DeskAccess.CanHandle(actor, DeskAccess.PayrollSupport)));

        var incident = Load(db, actor.Tenant, id);
        if (incident is null) return Hidden();
        var handles = DeskAccess.CanHandle(actor,incident.Queue);
        if(!handles && incident.Owner!=actor.UserId)return Hidden();
        var sla=SlaData.View(db,actor.Tenant,incident,Now());
        if (!handles) return DemoReply.Ok(new { incident,sla });

        var activity = db.Query("""
            SELECT revision,actor_id,action,detail,at FROM desk_incident_activity
            WHERE tenant=$p0 AND incident_id=$p1 ORDER BY revision
            """, row => new { revision = row.GetInt32(0), actor = row.GetString(1), action = row.GetString(2),
                detail = row.GetString(3), at = row.GetInt64(4) }, actor.Tenant, id);
        return DemoReply.Ok(new { incident,sla,activity });
    });

    internal DemoReply Alerts(DemoActor actor)
    {
        var network = DeskAccess.CanAcknowledge(actor, DeskAccess.NetworkOnCall);
        var payroll = DeskAccess.CanAcknowledge(actor, DeskAccess.PayrollOnCall);
        if (!network && !payroll) return Denied();
        return sql.Read(db => DemoReply.Ok(db.Query("""
            SELECT a.incident_id,a.queue,a.raised_at,i.revision FROM desk_on_call_alerts a
            JOIN desk_incidents i ON i.tenant=a.tenant AND i.id=a.incident_id
            WHERE a.tenant=$p0 AND a.acknowledged_at IS NULL
                AND (($p1=1 AND a.queue='network-on-call') OR ($p2=1 AND a.queue='payroll-on-call'))
            ORDER BY a.raised_at,a.incident_id
            """, row => new { incidentId = row.GetString(0), queue = row.GetString(1), raisedAt = row.GetInt64(2),
                revision = row.GetInt32(3) }, actor.Tenant, network, payroll)));
    }

    internal DemoReply Act(DemoActor actor, ActOnIncident command) => sql.Write(db =>
    {
        var incident = Load(db, actor.Tenant, command.Id);
        if (incident is null) return Hidden();
        if (command.Action == "acknowledge-alert") return AcknowledgeAlert(db, actor, incident, command.ExpectedRevision);
        var handlesQueue = DeskAccess.CanHandle(actor, incident.Queue);
        if (!handlesQueue && incident.Owner != actor.UserId) return Hidden();
        if (command.Action == "verify")
        {
            if (!actor.IsEmployee || incident.Owner != actor.UserId) return Denied();
        }
        else if (!handlesQueue) return Denied();
        if (incident.Revision != command.ExpectedRevision) return Conflict();

        var now = Now();
        var note = command.Note?.Trim() ?? "";
        if (note.Length > 1000) return DemoReply.Reject(400, "Limit notes to 1,000 characters.");
        var changed = incident with { Revision = incident.Revision + 1 };
        if (command.Action == "verify" && incident.State == "awaiting-confirmation")
        {
            changed = changed with { State = "verified", VerifiedAt = now };
            note = "Requester confirmed recovery.";
        }
        else if (incident.State == "open" && note.Length > 0)
        {
            switch (command.Action)
            {
                case "triage":
                    changed = changed with { RespondedAt = incident.RespondedAt ?? now };
                    break;
                case "handoff" when command.Queue == DeskAccess.SpecialistQueue(incident.Service) || command.Queue == DeskAccess.ServiceDesk:
                    if (command.Queue == incident.Queue) return Conflict();
                    changed = changed with { Queue = command.Queue! };
                    note = $"From {incident.Queue} to {changed.Queue}. {note}";
                    break;
                case "escalate" when incident.Priority != "p1":
                    changed = changed with { Priority = "p1" };
                    RaiseAlert(db, actor.Tenant, incident, now);
                    break;
                case "propose-fix" when !incident.Owner.StartsWith("monitor:",StringComparison.Ordinal):
                    changed = RecoveryProposal(incident,note,now);
                    break;
                default:
                    return Conflict();
            }
        }
        else return Conflict();

        Save(db,actor.Tenant,changed,actor.UserId!,command.Action??"",note,now);
        return DemoReply.Ok(changed);
    });

    private static Incident RecoveryProposal(Incident incident,string note,long now) => incident with
    {
        Revision=incident.Revision+1,State="awaiting-confirmation",PublicResolution=note,RespondedAt=incident.RespondedAt??now
    };

    // Called within the recovery run transaction after all target, revision and approval checks succeed.
    internal static void ApplyApprovedRecovery(Sql.Session db,string tenant,Incident incident,string guidance,string runId,long now) =>
        Save(db,tenant,RecoveryProposal(incident,guidance,now),"workflow:"+runId,"propose-fix",guidance,now);

    internal static void ApplyVerifiedRemediation(Sql.Session db,string tenant,Incident incident,string operation,string reference,long now) =>
        Save(db,tenant,incident with {Revision=incident.Revision+1,State="verified",VerifiedAt=now,PublicResolution="Managed provider verified service health."},
            "remediation:"+operation,"remediation-verified","Provider health proof: "+reference,now);

    private static void Save(Sql.Session db,string tenant,Incident changed,string actor,string action,string note,long now)
    {
        db.Execute("""
            UPDATE desk_incidents SET priority=$p2,queue=$p3,state=$p4,revision=$p5,
                responded_at=$p6,public_resolution=$p7,verified_at=$p8 WHERE tenant=$p0 AND id=$p1
            """, tenant, changed.Id, changed.Priority, changed.Queue, changed.State, changed.Revision,
            changed.RespondedAt, changed.PublicResolution, changed.VerifiedAt);
        db.Execute("INSERT INTO desk_incident_activity VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6)",tenant,changed.Id,changed.Revision,actor,action,note,now);
        if(changed.State=="verified")PagingStore.EnqueueFollowup(db,tenant,changed,"resolve",now);
    }

    private long Now() => clock.GetUtcNow().ToUnixTimeSeconds();

    private DemoReply AcknowledgeAlert(Sql.Session db, DemoActor actor, Incident incident, int expectedRevision)
    {
        var queue = DeskAccess.OnCallQueue(incident.Service);
        if (!DeskAccess.CanAcknowledge(actor, queue) || db.Scalar("""
            SELECT 1 FROM desk_on_call_alerts WHERE tenant=$p0 AND incident_id=$p1 AND queue=$p2
                AND acknowledged_at IS NULL
            """, actor.Tenant, incident.Id, queue) is null) return Hidden();
        if (incident.Revision != expectedRevision) return Conflict();
        var now = Now();
        db.Execute("""
            UPDATE desk_on_call_alerts SET acknowledged_at=$p3,acknowledged_by=$p4
            WHERE tenant=$p0 AND incident_id=$p1 AND queue=$p2
            """, actor.Tenant, incident.Id, queue, now, actor.UserId);
        var changed = incident with { Revision = incident.Revision + 1 };
        db.Execute("UPDATE desk_incidents SET revision=$p2 WHERE tenant=$p0 AND id=$p1",
            actor.Tenant, changed.Id, changed.Revision);
        AddActivity(db, actor, changed, "acknowledge-alert", "On-call alert acknowledged.", now);
        if(changed.State!="verified")PagingStore.EnqueueFollowup(db,actor.Tenant,changed,"acknowledge",now);
        return DemoReply.Ok(new { incidentId = changed.Id, queue, acknowledgedAt = now });
    }

    private static void RaiseAlert(Sql.Session db, string tenant, Incident incident, long now)
    {
        db.Execute("INSERT INTO desk_on_call_alerts (tenant,incident_id,queue,raised_at) VALUES ($p0,$p1,$p2,$p3)",
            tenant, incident.Id, DeskAccess.OnCallQueue(incident.Service), now);
        PagingStore.Enqueue(db,tenant,incident.Id,incident.Service,"trigger",now);
    }

    private static void AddActivity(Sql.Session db, DemoActor actor, Incident incident, string action, string detail, long now) =>
        db.Execute("INSERT INTO desk_incident_activity VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6)",
            actor.Tenant, incident.Id, incident.Revision, actor.UserId, action, detail, now);

    internal static Incident? Load(Sql.Session db, string tenant, string id) => db.Query("""
        SELECT id,owner_id,service,symptoms,impact,priority,queue,state,revision,opened_at,response_due,
            responded_at,public_resolution,verified_at FROM desk_incidents WHERE tenant=$p0 AND id=$p1
        """, ReadIncident, tenant, id).SingleOrDefault();

    private static Incident ReadIncident(DbDataReader r) => new(r.GetString(0), r.GetString(1), r.GetString(2),
        r.GetString(3), r.GetString(4), r.GetString(5), r.GetString(6), r.GetString(7), r.GetInt32(8),
        r.GetInt64(9), r.GetInt64(10), r.IsDBNull(11) ? null : r.GetInt64(11),
        r.IsDBNull(12) ? null : r.GetString(12), r.IsDBNull(13) ? null : r.GetInt64(13));

    private static DemoReply Denied() => DemoReply.Reject(403, "This action requires the requester or an authorised operator.");
    private static DemoReply Hidden() => DemoReply.Reject(404, "Incident not found.");
    private static DemoReply Conflict() => DemoReply.Reject(409, "The incident changed or the action is unavailable. Refresh the incident.");
}

internal sealed record Incident(string Id, string Owner, string Service, string Symptoms, string Impact,
    string Priority, string Queue, string State, int Revision, long OpenedAt, long ResponseDue,
    long? RespondedAt, string? PublicResolution, long? VerifiedAt);
