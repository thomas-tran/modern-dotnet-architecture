using System.Data.Common;
using ServiceMind.Demo.Operations;
using ServiceMind.Demo.ServiceDesk;
using static ServiceMind.Demo.Operations.OperationsData;

namespace ServiceMind.Demo.Analytics;

internal static class SlaData
{
    internal static void Initialise(Sql sql) => sql.Write(db =>
    {
        if (sql.IsPostgres) db.Scalar("SELECT pg_advisory_xact_lock(434582148310)");
        db.Execute("""
            CREATE TABLE IF NOT EXISTS sla_policy_versions (
                tenant TEXT NOT NULL, service TEXT NOT NULL, priority TEXT NOT NULL, version INTEGER NOT NULL,
                response_seconds BIGINT NOT NULL, resolution_seconds BIGINT NOT NULL,
                publisher TEXT NOT NULL, published_at BIGINT NOT NULL, rationale TEXT NOT NULL,
                PRIMARY KEY(tenant,service,priority,version));
            CREATE TABLE IF NOT EXISTS incident_sla (
                tenant TEXT NOT NULL, incident_id TEXT NOT NULL, original_priority TEXT NOT NULL, policy_version INTEGER NOT NULL,
                response_due BIGINT NOT NULL, resolution_due BIGINT NOT NULL,
                PRIMARY KEY(tenant,incident_id), FOREIGN KEY(tenant,incident_id) REFERENCES desk_incidents(tenant,id));
            CREATE INDEX IF NOT EXISTS desk_incidents_by_service_opened ON desk_incidents(tenant,service,opened_at,id);
            CREATE INDEX IF NOT EXISTS desk_incidents_by_opened ON desk_incidents(tenant,opened_at,id);
            CREATE INDEX IF NOT EXISTS equipment_requests_by_created ON equipment_requests(tenant,created_at,id);
            CREATE INDEX IF NOT EXISTS plans_by_changed ON plans(tenant,changed,id);
            CREATE INDEX IF NOT EXISTS recovery_by_created ON recovery_runs(tenant,created_at,major_id);
            """);
        // Existing records keep the actual response deadline. The resolution baseline follows original impact.
        return db.Execute("""
            INSERT INTO incident_sla (tenant,incident_id,original_priority,policy_version,response_due,resolution_due)
            SELECT i.tenant,i.id,
                CASE i.impact WHEN 'organisation' THEN 'p1' WHEN 'multiple' THEN 'p2' ELSE 'p3' END,
                0,i.response_due,i.opened_at+CASE i.impact WHEN 'organisation' THEN 14400 WHEN 'multiple' THEN 86400 ELSE 259200 END
            FROM desk_incidents i WHERE NOT EXISTS(SELECT 1 FROM incident_sla s WHERE s.tenant=i.tenant AND s.incident_id=i.id)
            """);
    });

    internal static string OriginalPriority(string impact) => impact switch { "organisation" => "p1", "multiple" => "p2", _ => "p3" };
    internal static bool IsPriority(string? priority) => priority is "p1" or "p2" or "p3";
    internal static SlaPolicy Baseline(string service,string priority)
    {
        var (response,resolution)=priority switch { "p1"=>(900L,14400L),"p2"=>(14400L,86400L),_=>(86400L,259200L) };
        return new(service,priority,0,response,resolution,null,null,"Default elapsed-time targets.");
    }

    internal static SlaPolicy Current(Sql.Session db,string tenant,string service,string priority) =>
        db.Query(PolicyColumns+" WHERE p.tenant=$p0 AND p.service=$p1 AND p.priority=$p2 ORDER BY p.version DESC LIMIT 1", PolicyRow,tenant,service,priority).SingleOrDefault()
        ?? Baseline(service,priority);

    internal static (long Response,long Resolution) Deadlines(Sql.Session db,string tenant,SlaPolicy policy,long opened)
    {
        if(policy.CalendarVersion is null)return (opened+policy.ResponseSeconds,opened+policy.ResolutionSeconds);
        var calendar=CalendarStore.Load(db,tenant,policy.Service,policy.CalendarVersion.Value)??throw new InvalidOperationException("Assigned SLA calendar is unavailable.");
        return (calendar.Deadline(opened,policy.ResponseSeconds),calendar.Deadline(opened,policy.ResolutionSeconds));
    }

    internal static void Assign(Sql.Session db,string tenant,Incident incident,SlaPolicy policy,long resolutionDue) => db.Execute("""
        INSERT INTO incident_sla VALUES ($p0,$p1,$p2,$p3,$p4,$p5)
        """,tenant,incident.Id,policy.Priority,policy.Version,incident.ResponseDue,resolutionDue);

    internal static IncidentSla View(Sql.Session db,string tenant,Incident incident,long now)
    {
        var assignment=db.Query("SELECT original_priority,policy_version,response_due,resolution_due FROM incident_sla WHERE tenant=$p0 AND incident_id=$p1",
            r=>new SlaAssignment(r.GetString(0),r.GetInt32(1),r.GetInt64(2),r.GetInt64(3)),tenant,incident.Id).SingleOrDefault();
        var original=OriginalPriority(incident.Impact);
        assignment??=new(original,0,incident.ResponseDue,incident.OpenedAt+Baseline(incident.Service,original).ResolutionSeconds);
        var calendarVersion=db.Scalar("SELECT calendar_version FROM sla_policy_calendar WHERE tenant=$p0 AND service=$p1 AND priority=$p2 AND policy_version=$p3",
            tenant,incident.Service,assignment.OriginalPriority,assignment.PolicyVersion);
        return new(assignment.OriginalPriority,assignment.PolicyVersion,assignment.ResponseDue,assignment.ResolutionDue,incident.RespondedAt,incident.VerifiedAt,
            Status(assignment.ResponseDue,incident.RespondedAt,now),Status(assignment.ResolutionDue,incident.VerifiedAt,now),calendarVersion is null?null:Convert.ToInt32(calendarVersion));
    }

    private static string Status(long deadline,long? completed,long now) => completed is not null ? completed<=deadline?"met":"breached" : now>deadline?"overdue":"pending";
    internal const string PolicyColumns="""
        SELECT p.service,p.priority,p.version,p.response_seconds,p.resolution_seconds,p.publisher,p.published_at,p.rationale,c.calendar_version FROM sla_policy_versions p
        LEFT JOIN sla_policy_calendar c ON c.tenant=p.tenant AND c.service=p.service AND c.priority=p.priority AND c.policy_version=p.version
        """;
    internal static SlaPolicy PolicyRow(DbDataReader r)=>new(r.GetString(0),r.GetString(1),r.GetInt32(2),r.GetInt64(3),r.GetInt64(4),r.GetString(5),r.GetInt64(6),r.GetString(7),r.IsDBNull(8)?null:r.GetInt32(8));
}

public sealed class SlaStore
{
    private readonly Sql sql;
    private readonly TimeProvider clock;
    internal SlaStore(Sql sql,TimeProvider clock)=>(this.sql,this.clock)=(sql,clock);

    internal DemoReply Policies(DemoActor actor,string? service)
    {
        if(!IsService(service))return Invalid("Choose VPN or payroll.");
        if(!CanAccess(actor,service!))return Denied();
        return sql.Read(db=>DemoReply.Ok(new
        {
            current=new[]{"p1","p2","p3"}.Select(priority=>SlaData.Current(db,actor.Tenant,service!,priority)).ToArray(),
            history=db.Query(SlaData.PolicyColumns+" WHERE p.tenant=$p0 AND p.service=$p1 ORDER BY p.published_at DESC,p.priority,p.version DESC LIMIT 100",SlaData.PolicyRow,actor.Tenant,service)
        }));
    }

    internal DemoReply Publish(DemoActor actor,PublishSlaPolicy command)
    {
        if(!actor.IsSlaManager || !IsService(command.Service) || !CanAccess(actor,command.Service!))return Denied();
        if(!SlaData.IsPriority(command.Priority) || command.ExpectedVersion<0 || command.ResponseSeconds is <60 or >604800 ||
            command.ResolutionSeconds<command.ResponseSeconds || command.ResolutionSeconds>2592000 || !Text(command.Rationale))
            return Invalid("Supply a valid priority, response target of 1 minute to 7 days, resolution target of up to 30 days, and rationale.");
        return sql.Write(db=>
        {
            var current=SlaData.Current(db,actor.Tenant,command.Service!,command.Priority!);
            if(current.Version!=command.ExpectedVersion)return Conflict();
            if(command.CalendarVersion is { } version && CalendarStore.Load(db,actor.Tenant,command.Service!,version) is null)return Hidden();
            var policy=new SlaPolicy(command.Service!,command.Priority!,current.Version+1,command.ResponseSeconds,command.ResolutionSeconds,
                actor.UserId,clock.GetUtcNow().ToUnixTimeSeconds(),command.Rationale!.Trim(),command.CalendarVersion);
            db.Execute("INSERT INTO sla_policy_versions VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8)",actor.Tenant,policy.Service,policy.Priority,policy.Version,
                policy.ResponseSeconds,policy.ResolutionSeconds,policy.Publisher,policy.PublishedAt,policy.Rationale);
            if(policy.CalendarVersion is not null)db.Execute("INSERT INTO sla_policy_calendar VALUES ($p0,$p1,$p2,$p3,$p4)",actor.Tenant,policy.Service,policy.Priority,policy.Version,policy.CalendarVersion);
            return DemoReply.Created(policy);
        });
    }

    internal DemoReply ReadIncident(DemoActor actor,string id)=>sql.Read(db=>
    {
        var incident=IncidentStore.Load(db,actor.Tenant,id);
        return incident is null || !(DeskAccess.CanHandle(actor,incident.Queue) || actor.IsEmployee && actor.UserId==incident.Owner) ? Hidden()
            : DemoReply.Ok(SlaData.View(db,actor.Tenant,incident,clock.GetUtcNow().ToUnixTimeSeconds()));
    });
}

internal sealed record SlaPolicy(string Service,string Priority,int Version,long ResponseSeconds,long ResolutionSeconds,string? Publisher,long? PublishedAt,string Rationale,int? CalendarVersion=null);
internal sealed record SlaAssignment(string OriginalPriority,int PolicyVersion,long ResponseDue,long ResolutionDue);
internal sealed record IncidentSla(string OriginalPriority,int PolicyVersion,long ResponseDue,long ResolutionDue,long? RespondedAt,long? VerifiedAt,string ResponseStatus,string ResolutionStatus,int? CalendarVersion);
