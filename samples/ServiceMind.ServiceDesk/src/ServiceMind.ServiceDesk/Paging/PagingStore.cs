using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using ServiceMind.ServiceDesk.Desk;
using static ServiceMind.ServiceDesk.Operations.OperationsData;

namespace ServiceMind.ServiceDesk.Paging;

internal sealed record PageDelivery(string IncidentId,string Queue,string Action,string DedupKey,string State,int Attempts,long CreatedAt,long NextCheck,
    string? RouteFingerprint,string? LeaseId,long? LeaseUntil,string? Outcome,long? AcceptedAt);
internal sealed record PageWork(string Tenant,PageDelivery Delivery,string Lease);
internal sealed record PagingResult(string State,string Detail,long DelaySeconds=0);

public sealed class PagingStore
{
    private readonly Sql sql;
    private readonly TimeProvider clock;
    private readonly IPagingProvider provider;
    internal PagingStore(Sql sql,TimeProvider clock,IPagingProvider provider)=>(this.sql,this.clock,this.provider)=(sql,clock,provider);

    internal static void Initialise(Sql sql)=>sql.Write(db=>
    {
        if(sql.IsPostgres)db.Scalar("SELECT pg_advisory_xact_lock(434582148314)");
        return db.Execute("""
            CREATE TABLE IF NOT EXISTS paging_deliveries (
                tenant TEXT NOT NULL,incident_id TEXT NOT NULL,queue TEXT NOT NULL,action TEXT NOT NULL,dedup_key TEXT NOT NULL,
                state TEXT NOT NULL,attempts INTEGER NOT NULL,created_at BIGINT NOT NULL,next_check BIGINT NOT NULL,
                route_fingerprint TEXT,lease_id TEXT,lease_until BIGINT,outcome TEXT,accepted_at BIGINT,
                PRIMARY KEY(tenant,incident_id,action),
                FOREIGN KEY(tenant,incident_id) REFERENCES desk_on_call_alerts(tenant,incident_id));
            CREATE INDEX IF NOT EXISTS paging_due ON paging_deliveries(state,next_check,tenant,incident_id);
            CREATE INDEX IF NOT EXISTS paging_queue ON paging_deliveries(tenant,queue,created_at,incident_id);
            CREATE TABLE IF NOT EXISTS paging_activity (
                tenant TEXT NOT NULL,incident_id TEXT NOT NULL,action TEXT NOT NULL,attempt INTEGER NOT NULL,
                phase TEXT NOT NULL,at BIGINT NOT NULL,detail TEXT NOT NULL,
                PRIMARY KEY(tenant,incident_id,action,attempt,phase),
                FOREIGN KEY(tenant,incident_id,action) REFERENCES paging_deliveries(tenant,incident_id,action));
            """);
    });

    // This participates in the alert/incident transaction. Only the new alert lifecycle creates deliveries.
    internal static void Enqueue(Sql.Session db,string tenant,string incidentId,string service,string action,long now)
    {
        var queue=DeskAccess.OnCallQueue(service);
        var dedup="sm-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(tenant+"\n"+incidentId))).ToLowerInvariant();
        db.Execute("""
            INSERT INTO paging_deliveries (tenant,incident_id,queue,action,dedup_key,state,attempts,created_at,next_check)
            VALUES ($p0,$p1,$p2,$p3,$p4,'queued',0,$p5,$p5)
            ON CONFLICT(tenant,incident_id,action) DO NOTHING
            """,tenant,incidentId,queue,action,dedup,now);
    }

    internal static void EnqueueFollowup(Sql.Session db,string tenant,Incident incident,string action,long now)
    {
        if(db.Scalar("SELECT 1 FROM paging_deliveries WHERE tenant=$p0 AND incident_id=$p1 AND action='trigger'",tenant,incident.Id) is not null)
            Enqueue(db,tenant,incident.Id,incident.Service,action,now);
    }

    private long Now()=>clock.GetUtcNow().ToUnixTimeSeconds();
    private const string Columns="incident_id,queue,action,dedup_key,state,attempts,created_at,next_check,route_fingerprint,lease_id,lease_until,outcome,accepted_at";
    private static PageDelivery Row(DbDataReader r)=>new(r.GetString(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetString(4),r.GetInt32(5),r.GetInt64(6),r.GetInt64(7),
        NullableString(r,8),NullableString(r,9),r.IsDBNull(10)?null:r.GetInt64(10),NullableString(r,11),r.IsDBNull(12)?null:r.GetInt64(12));
    private static PageDelivery? Load(Sql.Session db,string tenant,string incident,string action)=>db.Query("SELECT "+Columns+" FROM paging_deliveries WHERE tenant=$p0 AND incident_id=$p1 AND action=$p2",Row,tenant,incident,action).SingleOrDefault();
    private static object Public(PageDelivery d)=>new {d.IncidentId,d.Queue,d.Action,d.DedupKey,d.State,d.Attempts,d.CreatedAt,d.Outcome,d.AcceptedAt};

    internal DemoReply Read(DemoActor actor,string? incidentId)
    {
        var network=DeskAccess.CanAcknowledge(actor,"network-on-call");
        var payroll=DeskAccess.CanAcknowledge(actor,"payroll-on-call");
        if(!network&&!payroll)return Denied();
        return sql.Read(db=>
        {
            if(incidentId is not null)
            {
                var trigger=Load(db,actor.Tenant,incidentId,"trigger");
                if(trigger is null||!DeskAccess.CanAcknowledge(actor,trigger.Queue))return Hidden();
                return DemoReply.Ok(new {deliveries=db.Query("SELECT "+Columns+" FROM paging_deliveries WHERE tenant=$p0 AND incident_id=$p1 ORDER BY created_at,action",Row,actor.Tenant,incidentId).Select(Public),
                    activity=db.Query("""
                        SELECT action,attempt,phase,at,detail FROM paging_activity WHERE tenant=$p0 AND incident_id=$p1 ORDER BY at,action,attempt,phase
                        """,r=>new {action=r.GetString(0),attempt=r.GetInt32(1),phase=r.GetString(2),at=r.GetInt64(3),detail=r.GetString(4)},actor.Tenant,incidentId)});
            }
            var rows=db.Query("SELECT "+Columns+"""
                 FROM paging_deliveries WHERE tenant=$p0 AND (($p1=1 AND queue='network-on-call') OR ($p2=1 AND queue='payroll-on-call'))
                 ORDER BY created_at DESC,incident_id,action LIMIT 300
                """,Row,actor.Tenant,network,payroll);
            return DemoReply.Ok(new {configuredQueues=new[]{"network-on-call","payroll-on-call"}.Where(q=>DeskAccess.CanAcknowledge(actor,q)&&provider.Route(q)!=null).ToArray(),deliveries=rows.Select(Public)});
        });
    }

    private static void Audit(Sql.Session db,string tenant,PageDelivery item,string phase,string detail,long now)=>db.Execute(
        "INSERT INTO paging_activity VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6) ON CONFLICT DO NOTHING",tenant,item.IncidentId,item.Action,item.Attempts,phase,now,detail);

    private static void Settle(Sql.Session db,string tenant,PageDelivery item,string state,string detail,long now,long next=0)
    {
        db.Execute("""
            UPDATE paging_deliveries SET state=$p3,outcome=$p4,next_check=$p5,lease_id=NULL,lease_until=NULL,accepted_at=$p6
            WHERE tenant=$p0 AND incident_id=$p1 AND action=$p2
            """,tenant,item.IncidentId,item.Action,state,detail,next,state=="accepted"?now:(long?)null);
        Audit(db,tenant,item,state,detail,now);
    }

    internal PageWork? Claim()=>sql.Write(db=>
    {
        var now=Now();
        const string query="""
            SELECT tenant,incident_id,action FROM paging_deliveries
            WHERE (state IN ('queued','retry') AND next_check<=$p0) OR (state='dispatching' AND lease_until<=$p0)
            ORDER BY next_check,CASE action WHEN 'trigger' THEN 0 WHEN 'acknowledge' THEN 1 ELSE 2 END,tenant,incident_id LIMIT 1
            """;
        var due=db.Query(query+(sql.IsPostgres?" FOR UPDATE SKIP LOCKED":""),r=>new {Tenant=r.GetString(0),Incident=r.GetString(1),Action=r.GetString(2)},now).SingleOrDefault();
        if(due is null)return null;
        var item=Load(db,due.Tenant,due.Incident,due.Action)!;
        if(item.State=="dispatching")
        {
            // The provider may already have accepted the POST. A stale lease cannot authorise another trigger.
            Settle(db,due.Tenant,item,"uncertain","Dispatch lease expired before a receipt was recorded; investigate the original paging key.",now);
            return null;
        }
        var route=provider.Route(item.Queue);
        var alert=db.Query("SELECT acknowledged_at FROM desk_on_call_alerts WHERE tenant=$p0 AND incident_id=$p1",
            r=>r.IsDBNull(0)?(long?)null:r.GetInt64(0),due.Tenant,item.IncidentId).SingleOrDefault();
        var incident=IncidentStore.Load(db,due.Tenant,item.IncidentId)!;
        if(item.Action=="trigger")
        {
            if(alert is not null||incident.State=="verified"||now-item.CreatedAt>600)
            {
                Settle(db,due.Tenant,item,"suppressed","Alert was acknowledged, recovered or exceeded the ten-minute dispatch window.",now);
                return null;
            }
        }
        else
        {
            var trigger=Load(db,due.Tenant,item.IncidentId,"trigger")!;
            var acknowledgement=item.Action=="resolve"?Load(db,due.Tenant,item.IncidentId,"acknowledge"):null;
            if(item.Action=="acknowledge"&&incident.State=="verified")
            {
                Settle(db,due.Tenant,item,"suppressed","Verified incident recovery supersedes acknowledgement delivery.",now);
                return null;
            }
            if(trigger.State is "queued" or "retry" or "dispatching"||acknowledgement?.State is "queued" or "retry" or "dispatching")
            {
                db.Execute("UPDATE paging_deliveries SET next_check=$p3 WHERE tenant=$p0 AND incident_id=$p1 AND action=$p2",due.Tenant,item.IncidentId,item.Action,now+2);
                return null;
            }
            if(trigger.State=="suppressed")
            {
                Settle(db,due.Tenant,item,"suppressed","No external trigger was sent.",now);
                return null;
            }
            if(trigger.State!="accepted"||route!=trigger.RouteFingerprint)
            {
                Settle(db,due.Tenant,item,"blocked","External trigger or preceding paging action requires operator review.",now);
                return null;
            }
        }
        if(route is null)
        {
            // A disabled route holds a recent trigger briefly; it never pages a historical alert on enable.
            db.Execute("UPDATE paging_deliveries SET next_check=$p3 WHERE tenant=$p0 AND incident_id=$p1 AND action=$p2",due.Tenant,item.IncidentId,item.Action,now+30);
            return null;
        }
        if(item.RouteFingerprint is not null&&item.RouteFingerprint!=route)
        {
            Settle(db,due.Tenant,item,"blocked","Configured paging route changed after the first attempt.",now);
            return null;
        }
        var lease=Guid.NewGuid().ToString("N");
        var claimed=item with {State="dispatching",Attempts=item.Attempts+1,RouteFingerprint=route,LeaseId=lease,LeaseUntil=now+30};
        db.Execute("""
            UPDATE paging_deliveries SET state='dispatching',attempts=$p3,route_fingerprint=$p4,lease_id=$p5,lease_until=$p6
            WHERE tenant=$p0 AND incident_id=$p1 AND action=$p2
            """,due.Tenant,item.IncidentId,item.Action,claimed.Attempts,route,lease,now+30);
        Audit(db,due.Tenant,claimed,"dispatch","Durable dispatch intent saved before sending the paging event.",now);
        return new PageWork(due.Tenant,claimed,lease);
    });

    internal bool AuthorizeSend(PageWork work)=>sql.Write(db=>
    {
        var now=Now();
        var item=Load(db,work.Tenant,work.Delivery.IncidentId,work.Delivery.Action);
        if(item?.LeaseId!=work.Lease||item.LeaseUntil<=now)return false;
        // Recheck immediately before network access. A resumed process cannot send with an expired lease.
        var incident=IncidentStore.Load(db,work.Tenant,item.IncidentId)!;
        var closed=incident.State=="verified";
        var acknowledged=db.Scalar("SELECT acknowledged_at FROM desk_on_call_alerts WHERE tenant=$p0 AND incident_id=$p1",work.Tenant,item.IncidentId) is not null;
        if((item.Action=="trigger"&&(closed||acknowledged||now-item.CreatedAt>600))||(item.Action=="acknowledge"&&closed))
        {
            Settle(db,work.Tenant,item,"suppressed","Local alert state changed before network dispatch.",now);
            return false;
        }
        return true;
    });

    internal void Finish(PageWork work,PagingResult result)=>sql.Write(db=>
    {
        var item=Load(db,work.Tenant,work.Delivery.IncidentId,work.Delivery.Action);
        var now=Now();
        if(item?.LeaseId!=work.Lease||item.LeaseUntil<=now)return false;
        if(result.State=="retry"&&item.Attempts<4)
            Settle(db,work.Tenant,item,"retry",result.Detail,now,now+Math.Clamp(result.DelaySeconds,2,600));
        else
            Settle(db,work.Tenant,item,result.State=="retry"?"failed":result.State,result.Detail,now);
        return true;
    });
}
