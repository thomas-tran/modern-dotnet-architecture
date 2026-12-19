using ServiceMind.ServiceDesk.Operations;
using ServiceMind.ServiceDesk.Desk;
using static ServiceMind.ServiceDesk.Operations.OperationsData;

namespace ServiceMind.ServiceDesk.MajorIncidents;

public sealed class MajorIncidentStore
{
    private readonly Sql sql;
    private readonly TimeProvider clock;
    internal MajorIncidentStore(Sql sql,TimeProvider clock) => (this.sql,this.clock)=(sql,clock);

    internal DemoReply Read(DemoActor actor,string? service,string? id)
    {
        if (!Any(actor)) return Denied();
        if (id is null)
            return IsService(service) && CanAccess(actor,service!) ? sql.Read(db=>DemoReply.Ok(MajorData.List(db,actor.Tenant,service!))) : Denied();
        return sql.Read(db=>
        {
            var item=MajorData.Load(db,actor.Tenant,id);
            if(item is null || !CanAccess(actor,item.Service)) return Hidden();
            var links=MajorData.Links(db,actor.Tenant,id);
            var visible=links.Where(link=>MajorData.VisibleLink(link,item)).ToArray();
            return DemoReply.Ok(new { item, incidents=visible, unavailableIncidents=links.Count-visible.Length,
                unavailableLinks=links.Where(l=>!MajorData.VisibleLink(l,item)).Select(l=>new { l.Id,l.LinkedRevision }),
                activity=Activity(db,actor,"major",id), communications=Communications(db,actor.Tenant,id),
                workflows=RecoveryStore.List(db,actor.Tenant,id) });
        });
    }

    internal DemoReply Candidates(DemoActor actor,string? service)
    {
        if(!IsService(service) || !CanAccess(actor,service!)) return Denied();
        return sql.Read(db=>DemoReply.Ok(db.Query("""
            SELECT i.id,i.revision,i.symptoms,i.priority FROM desk_incidents i
            WHERE i.tenant=$p0 AND i.service=$p1 AND i.queue=$p2 AND i.state='open'
            AND NOT EXISTS (SELECT 1 FROM major_incident_links l JOIN major_incidents m
                ON m.tenant=l.tenant AND m.id=l.major_id WHERE l.tenant=i.tenant AND l.incident_id=i.id AND m.state NOT IN ('closed','recovered'))
            ORDER BY i.priority,i.opened_at DESC,i.id LIMIT 100
            """,r=>new { id=r.GetString(0),revision=r.GetInt32(1),symptoms=r.GetString(2),priority=r.GetString(3) },
            actor.Tenant,service,DeskAccess.SpecialistQueue(service!))));
    }

    internal DemoReply Create(DemoActor actor,DeclareMajorIncident command)
    {
        if(!actor.IsMajorCommander || !IsService(command.Service) || !CanAccess(actor,command.Service!)) return Denied();
        if(!RequestId.IsValid(command.Id) || !Text(command.Title,160) || !ValidReferences(command.Incidents))
            return Invalid("Supply an incident title and one to twenty incident references with exact revisions.");
        return sql.Write(db=>
        {
            if(MajorData.Load(db,actor.Tenant,command.Id) is { } prior)
            {
                if(!CanAccess(actor,prior.Service)) return Hidden();
                var refs=MajorData.Links(db,actor.Tenant,prior.Id).Select(l=>new IncidentReference(l.Id,l.LinkedRevision)).OrderBy(l=>l.Id,StringComparer.Ordinal);
                return prior.Commander==actor.UserId && prior.Title==command.Title!.Trim() && prior.Service==command.Service &&
                    refs.SequenceEqual(command.Incidents!.OrderBy(l=>l.Id,StringComparer.Ordinal)) ? DemoReply.Ok(prior) : Conflict();
            }
            var item=new MajorIncident(command.Id,command.Service!,command.Title!.Trim(),actor.UserId!,"active",1,Now(),null,null);
            var references=command.Incidents!;
            var validation=ValidateLinks(db,actor,item,references,out var incidents);
            if(validation is not null) return validation;
            if(!incidents.Any(i=>i.Priority=="p1")) return Invalid("A major incident requires at least one open P1 incident.");
            db.Execute("INSERT INTO major_incidents VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8,$p9)",actor.Tenant,item.Id,item.Service,
                item.Title,item.Commander,item.State,item.Revision,item.CreatedAt,item.RecoveredAt,item.Review);
            AddLinks(db,actor.Tenant,item.Id,references);
            MajorData.Audit(db,actor.Tenant,"major",item.Id,1,actor.UserId!,"declared","Major incident declared from P1 evidence. Linked: "+ReferenceDetail(references),Now());
            return DemoReply.Created(item);
        });
    }

    internal DemoReply Act(DemoActor actor,ActOnMajorIncident command) => sql.Write(db=>
    {
        if(!Any(actor)) return Denied();
        var item=MajorData.Load(db,actor.Tenant,command.Id);
        if(item is null || !CanAccess(actor,item.Service)) return Hidden();
        if(!actor.IsMajorCommander || (item.Commander!=actor.UserId && command.Action!="take-command")) return Denied();
        if(item.Revision!=command.ExpectedRevision) return Conflict();
        var note=command.Note?.Trim()??"";
        if(!Text(note,2000)) return Invalid("Record the decision or communication in up to 2,000 characters.");
        var next=item with { Revision=item.Revision+1 };
        switch(command.Action)
        {
            case "take-command" when item.State is "active" or "monitoring":
                if(item.Commander==actor.UserId) return Conflict();
                next=next with { Commander=actor.UserId! };
                note=$"Command transferred from {item.Commander} to {next.Commander}. {note}";
                break;
            case "note" when item.State is "active" or "monitoring" or "recovered": break;
            case "attach" when item.State=="active":
                if(!ValidReferences(command.Incidents)) return Invalid("Choose incident references with revisions.");
                var existing=MajorData.Links(db,actor.Tenant,item.Id);
                if(existing.Count+command.Incidents!.Length>20 || existing.Any(l=>command.Incidents.Any(i=>i.Id==l.Id))) return Conflict();
                var rejected=ValidateLinks(db,actor,item,command.Incidents,out _);
                if(rejected is not null) return rejected;
                AddLinks(db,actor.Tenant,item.Id,command.Incidents);
                note="Linked: "+ReferenceDetail(command.Incidents)+". "+note;
                break;
            case "unlink" when item.State=="active" && !MajorData.ActiveRun(db,actor.Tenant,item.Id):
                var links=MajorData.Links(db,actor.Tenant,item.Id);
                if(!links.Any(l=>l.Id==command.IncidentId) || !links.Any(l=>l.Id!=command.IncidentId && l.Priority=="p1" && MajorData.VisibleLink(l,item))) return Conflict();
                db.Execute("DELETE FROM major_incident_links WHERE tenant=$p0 AND major_id=$p1 AND incident_id=$p2",actor.Tenant,item.Id,command.IncidentId);
                note=$"Link removed: {command.IncidentId} r{links.Single(l=>l.Id==command.IncidentId).LinkedRevision}. {note}";
                break;
            case "publish" when ValidStatus(item.State,command.Status):
                db.Execute("INSERT INTO major_communications VALUES ($p0,$p1,$p2,$p3,$p4,$p5)",actor.Tenant,item.Id,next.Revision,command.Status,note,Now());
                note="Requester-visible service update published.";
                break;
            case "confirm-recovered" when item.State=="active" && !MajorData.ActiveRun(db,actor.Tenant,item.Id):
                var current=MajorData.Links(db,actor.Tenant,item.Id);
                if(current.Count==0 || current.Any(l=>!MajorData.VisibleLink(l,item) || l.State!="verified" || l.VerifiedAt is null || (l.Priority=="p1" && l.AcknowledgedAt is null))) return Conflict();
                next=next with { State="recovered",RecoveredAt=Now() };
                break;
            case "close" when item.State=="recovered":
                if(Communications(db,actor.Tenant,item.Id).FirstOrDefault()?.Status!="resolved") return Conflict();
                next=next with { State="closed",Review=note };
                break;
            default: return Conflict();
        }
        MajorData.Save(db,actor.Tenant,next,actor.UserId!,command.Action!,note,Now());
        return DemoReply.Ok(next);
    });

    internal DemoReply Public(DemoActor actor,string? service)
    {
        if(service is not null && !IsService(service)) return Invalid("Choose VPN or payroll.");
        return sql.Read(db=>DemoReply.Ok(db.Query("""
            SELECT c.major_id,m.service,c.status,c.message,c.published_at FROM major_communications c
            JOIN major_incidents m ON m.tenant=c.tenant AND m.id=c.major_id
            WHERE c.tenant=$p0 AND ($p1='' OR m.service=$p1)
            AND c.revision=(SELECT MAX(prior.revision) FROM major_communications prior WHERE prior.tenant=c.tenant AND prior.major_id=c.major_id)
            ORDER BY c.published_at DESC,c.major_id LIMIT 30
            """,r=>new { id=r.GetString(0),service=r.GetString(1),status=r.GetString(2),message=r.GetString(3),publishedAt=r.GetInt64(4) },actor.Tenant,service??"")));
    }

    private static bool ValidStatus(string state,string? status) => state switch
    {
        "active" => status is "investigating" or "identified",
        "monitoring" => status=="monitoring",
        "recovered" or "closed" => status=="resolved",
        _ => false
    };
    private static bool ValidReferences(IncidentReference[]? refs) => refs is { Length:>=1 and <=20 } &&
        refs.All(r=>r is not null && RequestId.IsValid(r.Id) && r.Revision>0) && refs.Select(r=>r.Id).Distinct(StringComparer.Ordinal).Count()==refs.Length;

    private static DemoReply? ValidateLinks(Sql.Session db,DemoActor actor,MajorIncident item,IncidentReference[] references,out List<Incident> incidents)
    {
        incidents=[];
        foreach(var reference in references)
        {
            var incident=IncidentStore.Load(db,actor.Tenant,reference.Id);
            if(incident is null || incident.Service!=item.Service || incident.Queue!=DeskAccess.SpecialistQueue(item.Service)) return Hidden();
            if(incident.Revision!=reference.Revision || incident.State!="open" || db.Scalar("""
                SELECT 1 FROM major_incident_links l JOIN major_incidents m ON m.tenant=l.tenant AND m.id=l.major_id
                WHERE l.tenant=$p0 AND l.incident_id=$p1 AND m.state NOT IN ('closed','recovered')
                """,actor.Tenant,incident.Id) is not null) return Conflict();
            incidents.Add(incident);
        }
        return null;
    }
    private static void AddLinks(Sql.Session db,string tenant,string id,IncidentReference[] references)
    {
        foreach(var reference in references) db.Execute("INSERT INTO major_incident_links VALUES ($p0,$p1,$p2,$p3)",tenant,id,reference.Id,reference.Revision);
    }
    private static string ReferenceDetail(IncidentReference[] references) => string.Join(", ",references.Select(reference=>$"{reference.Id} r{reference.Revision}"));
    private static List<Communication> Communications(Sql.Session db,string tenant,string id) => db.Query("""
        SELECT revision,status,message,published_at FROM major_communications WHERE tenant=$p0 AND major_id=$p1 ORDER BY revision DESC
        """,r=>new Communication(r.GetInt32(0),r.GetString(1),r.GetString(2),r.GetInt64(3)),tenant,id);
    private long Now()=>clock.GetUtcNow().ToUnixTimeSeconds();
    private sealed record Communication(int Revision,string Status,string Message,long PublishedAt);
}
