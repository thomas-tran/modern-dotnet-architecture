using ServiceMind.ServiceDesk.Operations;
using ServiceMind.ServiceDesk.Automation;
using ServiceMind.ServiceDesk.Desk;
using static ServiceMind.ServiceDesk.Operations.OperationsData;

namespace ServiceMind.ServiceDesk.Integrations;

public sealed class MonitoringStore
{
    private readonly Sql sql;
    private readonly TimeProvider clock;
    internal MonitoringStore(Sql sql,TimeProvider clock)=>(this.sql,this.clock)=(sql,clock);

    internal DemoReply Ingest(DemoActor actor,IngestMonitoringEvent command)
    {
        if(!IsService(command.Service)||!IntegrationData.MonitoringRole(actor,command.Service!))return Denied();
        var signal=command.SignalCode??RecipeCatalog.General;
        if(!RequestId.IsValid(command.EventId)||!RequestId.IsValid(command.TargetId)||command.Severity is not ("critical" or "degraded")||!Text(command.Summary)||!RecipeCatalog.ValidSignal(command.Service!,signal))
            return Invalid("Supply an event identifier, managed target, severity and bounded alert summary.");
        var id=Guid.NewGuid().ToString("N");
        return sql.Write(db=>
        {
            var connector=actor.UserId!;
            var prior=db.Query("""
                SELECT m.service,m.target_id,m.severity,m.summary,m.incident_id,m.received_at,COALESCE(s.signal_code,'general-health')
                FROM monitoring_events m LEFT JOIN monitoring_event_signals s ON s.tenant=m.tenant AND s.incident_id=m.incident_id
                WHERE m.tenant=$p0 AND m.connector_id=$p1 AND m.event_id=$p2
                """,r=>new MonitoringEvent(command.EventId!,connector,r.GetString(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetString(4),r.GetInt64(5),r.GetString(6)),actor.Tenant,connector,command.EventId).SingleOrDefault();
            if(prior is not null)return prior.Service==command.Service&&prior.TargetId==command.TargetId&&prior.Severity==command.Severity&&prior.Summary==command.Summary!.Trim()&&prior.SignalCode==signal?DemoReply.Ok(prior):Conflict();
            var target=CmdbStore.Load(db,actor.Tenant,command.TargetId);
            if(target is null||target.Service!=command.Service)return Hidden();
            if(target.State!="active")return Conflict();
            var now=clock.GetUtcNow().ToUnixTimeSeconds();
            var item=new MonitoringEvent(command.EventId!,connector,command.Service!,target.Id,command.Severity!,command.Summary!.Trim(),id,now,signal);
            IncidentStore.Create(db,actor.Tenant,id,"monitor:"+connector,item.Service,item.Summary,item.Severity=="critical"?"organisation":"multiple",DeskAccess.SpecialistQueue(item.Service),"monitoring-event","monitor:"+connector,now);
            db.Execute("INSERT INTO monitoring_events VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8)",actor.Tenant,item.Connector,item.EventId,item.Service,item.TargetId,item.Severity,item.Summary,item.IncidentId,item.ReceivedAt);
            db.Execute("INSERT INTO monitoring_event_signals VALUES ($p0,$p1,$p2)",actor.Tenant,id,signal);
            return DemoReply.Created(item);
        });
    }

    internal DemoReply Read(DemoActor actor,string? service)
    {
        if(!IsService(service)||!CanAccess(actor,service!))return Denied();
        return sql.Read(db=>DemoReply.Ok(db.Query("""
            SELECT m.event_id,m.connector_id,m.service,m.target_id,m.severity,m.summary,m.incident_id,m.received_at,i.revision,i.state,i.responded_at,c.name,c.revision,c.state,COALESCE(s.signal_code,'general-health')
            FROM monitoring_events m JOIN desk_incidents i ON i.tenant=m.tenant AND i.id=m.incident_id
            JOIN ops_ci c ON c.tenant=m.tenant AND c.id=m.target_id
            LEFT JOIN monitoring_event_signals s ON s.tenant=m.tenant AND s.incident_id=m.incident_id
            WHERE m.tenant=$p0 AND m.service=$p1 AND i.queue=$p2 ORDER BY m.received_at DESC,m.incident_id LIMIT 100
            """,r=>new {eventId=r.GetString(0),connector=r.GetString(1),service=r.GetString(2),targetId=r.GetString(3),severity=r.GetString(4),summary=r.GetString(5),
                incidentId=r.GetString(6),receivedAt=r.GetInt64(7),incidentRevision=r.GetInt32(8),incidentState=r.GetString(9),respondedAt=r.IsDBNull(10)?(long?)null:r.GetInt64(10),
                targetName=r.GetString(11),targetRevision=r.GetInt32(12),targetState=r.GetString(13),signalCode=r.GetString(14)},actor.Tenant,service,DeskAccess.SpecialistQueue(service!))));
    }

    internal static string? Target(Sql.Session db,string tenant,string incidentId)=>db.Scalar("SELECT target_id FROM monitoring_events WHERE tenant=$p0 AND incident_id=$p1",tenant,incidentId) as string;
    internal static string Signal(Sql.Session db,string tenant,string incidentId)=>db.Scalar("SELECT signal_code FROM monitoring_event_signals WHERE tenant=$p0 AND incident_id=$p1",tenant,incidentId) as string??RecipeCatalog.General;
    private sealed record MonitoringEvent(string EventId,string Connector,string Service,string TargetId,string Severity,string Summary,string IncidentId,long ReceivedAt,string SignalCode);
}
