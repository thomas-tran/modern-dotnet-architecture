using System.Data.Common;
using ServiceMind.ServiceDesk.Knowledge;
using ServiceMind.ServiceDesk.Desk;
using static ServiceMind.ServiceDesk.Operations.OperationsData;

namespace ServiceMind.ServiceDesk.Operations;

public sealed class ProblemStore
{
    private readonly Sql sql;
    private readonly TimeProvider clock;
    internal ProblemStore(Sql sql, TimeProvider clock) => (this.sql, this.clock) = (sql, clock);

    internal DemoReply Read(DemoActor actor, string? service, string? id)
    {
        if (!Any(actor)) return Denied();
        if (id is null)
        {
            if (!IsService(service)) return Invalid("Choose VPN or payroll.");
            if (!CanAccess(actor, service!)) return Denied();
            return sql.Read(db => DemoReply.Ok(db.Query(Columns + " WHERE tenant=$p0 AND service=$p1 ORDER BY created_at DESC,id LIMIT 100", Row,actor.Tenant,service)));
        }
        return sql.Read(db =>
        {
            var item = Load(db, actor.Tenant, id);
            if (item is null || !CanAccess(actor, item.Service)) return Hidden();
            var links = db.Query("""
                SELECT l.incident_id,l.incident_revision,i.revision,i.symptoms FROM ops_problem_incidents l
                JOIN desk_incidents i ON i.tenant=l.tenant AND i.id=l.incident_id
                WHERE l.tenant=$p0 AND l.problem_id=$p1 AND i.queue=$p2 ORDER BY l.incident_id
                """, r => new { id = r.GetString(0), linkedRevision = r.GetInt32(1), revision = r.GetInt32(2), symptoms = r.GetString(3) },
                actor.Tenant,id,DeskAccess.SpecialistQueue(item.Service));
            return DemoReply.Ok(new { item, incidents = links, activity = Activity(db,actor,"problem",id) });
        });
    }

    internal DemoReply Correlate(DemoActor actor, string? service, string? anchorId)
    {
        if (!Any(actor)) return Denied();
        if (!IsService(service)) return Invalid("Choose VPN or payroll.");
        if (!CanAccess(actor,service!)) return Denied();
        return sql.Read(db =>
        {
            var candidates = db.Query("""
                SELECT id,revision,symptoms FROM desk_incidents WHERE tenant=$p0 AND service=$p1 AND queue=$p2
                ORDER BY opened_at DESC,id LIMIT 100
                """, r => new IncidentEvidence(r.GetString(0),r.GetInt32(1),r.GetString(2)),actor.Tenant,service,DeskAccess.SpecialistQueue(service!));
            if (anchorId is null) return DemoReply.Ok(new { candidates, matches = Array.Empty<object>() });
            var anchor = candidates.SingleOrDefault(i => i.Id == anchorId);
            if (anchor is null) return Hidden();
            var terms = KnowledgeStore.Terms(anchor.Symptoms).Where(t => t != service).ToHashSet(StringComparer.Ordinal);
            var matches = candidates.Where(i => i.Id != anchor.Id).Select(i => new
            {
                incident = i, sharedTerms = KnowledgeStore.Terms(i.Symptoms).Where(terms.Contains).Order().ToArray()
            }).Where(i => i.sharedTerms.Length >= 2).OrderByDescending(i => i.sharedTerms.Length).ThenBy(i => i.incident.Id).Take(20);
            return DemoReply.Ok(new { candidates, anchor, matches, engine = "lexical-correlation", state = "review-required",
                explanation = "Shared symptom terms suggest investigation. Confirm the root cause using independent evidence." });
        });
    }

    internal DemoReply Create(DemoActor actor, CreateProblem command)
    {
        if (!Any(actor)) return Denied();
        if (!IsService(command.Service) || !RequestId.IsValid(command.Id) || !Text(command.Title,160) ||
            command.Incidents is null || command.Incidents.Length is < 2 or > 20 ||
            command.Incidents.Any(i => i is null || !RequestId.IsValid(i.Id) || i.Revision < 1) ||
            command.Incidents.Select(i => i.Id).Distinct(StringComparer.Ordinal).Count() != command.Incidents.Length)
            return Invalid("Supply a title, service and two to twenty distinct incident references with revisions.");
        if (!CanAccess(actor,command.Service!)) return Denied();
        return sql.Write(db =>
        {
            if (Load(db,actor.Tenant,command.Id) is { } prior)
            {
                if (!CanAccess(actor,prior.Service)) return Hidden();
                var refs = db.Query("SELECT incident_id,incident_revision FROM ops_problem_incidents WHERE tenant=$p0 AND problem_id=$p1 ORDER BY incident_id",
                    r => new IncidentReference(r.GetString(0),r.GetInt32(1)),actor.Tenant,prior.Id);
                return prior.Owner == actor.UserId && prior.Service == command.Service && prior.Title == command.Title!.Trim() &&
                    refs.OrderBy(i => i.Id,StringComparer.Ordinal).SequenceEqual(command.Incidents.OrderBy(i => i.Id,StringComparer.Ordinal)) ? DemoReply.Ok(prior) : Conflict();
            }
            foreach (var reference in command.Incidents)
            {
                var incident = IncidentStore.Load(db,actor.Tenant,reference.Id);
                if (incident is null || incident.Service != command.Service || incident.Queue != DeskAccess.SpecialistQueue(command.Service!)) return Hidden();
                if (incident.Revision != reference.Revision) return Conflict();
            }
            var item = new Problem(command.Id,command.Service!,command.Title!.Trim(),"investigating",1,actor.UserId!,"","","",Now());
            db.Execute("INSERT INTO ops_problems VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8,$p9,$p10)",actor.Tenant,
                item.Id,item.Service,item.Title,item.State,item.Revision,item.Owner,item.Cause,item.Workaround,item.Resolution,item.CreatedAt);
            foreach (var reference in command.Incidents)
                db.Execute("INSERT INTO ops_problem_incidents VALUES ($p0,$p1,$p2,$p3)",actor.Tenant,item.Id,reference.Id,reference.Revision);
            Audit(db,actor,"problem",item.Id,1,"opened","Incident revisions linked for investigation.",Now());
            return DemoReply.Created(item);
        });
    }

    internal DemoReply Act(DemoActor actor, ActOnProblem command) => sql.Write(db =>
    {
        if (!Any(actor)) return Denied();
        var item = Load(db,actor.Tenant,command.Id);
        if (item is null || !CanAccess(actor,item.Service)) return Hidden();
        if (item.Revision != command.ExpectedRevision) return Conflict();
        var changed = item with { Revision = item.Revision+1 };
        if (command.Action == "known-error" && item.State == "investigating")
        {
            if (!Text(command.Cause) || !Text(command.Workaround)) return Invalid("Record a verified root cause and workaround.");
            changed = changed with { State = "known-error", Cause = command.Cause!.Trim(), Workaround = command.Workaround!.Trim() };
        }
        else if (command.Action == "resolve" && item.State == "known-error")
        {
            if (!Text(command.Resolution)) return Invalid("Record resolution evidence.");
            changed = changed with { State = "resolved", Resolution = command.Resolution!.Trim() };
        }
        else return Conflict();
        db.Execute("UPDATE ops_problems SET state=$p2,revision=$p3,cause=$p4,workaround=$p5,resolution=$p6 WHERE tenant=$p0 AND id=$p1",
            actor.Tenant,changed.Id,changed.State,changed.Revision,changed.Cause,changed.Workaround,changed.Resolution);
        Audit(db,actor,"problem",changed.Id,changed.Revision,command.Action,changed.State == "resolved" ? changed.Resolution : changed.Cause,Now());
        return DemoReply.Ok(changed);
    });

    private long Now() => clock.GetUtcNow().ToUnixTimeSeconds();
    private const string Columns = "SELECT id,service,title,state,revision,owner_id,cause,workaround,resolution,created_at FROM ops_problems";
    private static Problem Row(DbDataReader r) => new(r.GetString(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetInt32(4),r.GetString(5),r.GetString(6),r.GetString(7),r.GetString(8),r.GetInt64(9));
    internal static Problem? Load(Sql.Session db,string tenant,string id) => db.Query(Columns + " WHERE tenant=$p0 AND id=$p1",Row,tenant,id).SingleOrDefault();
}

public sealed record IncidentReference(string Id,int Revision);
internal sealed record IncidentEvidence(string Id,int Revision,string Symptoms);
internal sealed record Problem(string Id,string Service,string Title,string State,int Revision,string Owner,string Cause,string Workaround,string Resolution,long CreatedAt);
