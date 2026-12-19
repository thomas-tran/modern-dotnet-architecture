using System.Data.Common;
using System.Text.Json;
using static ServiceMind.ServiceDesk.Operations.OperationsData;

namespace ServiceMind.ServiceDesk.Operations;

public sealed class ChangeStore
{
    private readonly Sql sql;
    private readonly TimeProvider clock;
    internal ChangeStore(Sql sql, TimeProvider clock) => (this.sql, this.clock) = (sql, clock);

    internal DemoReply Read(DemoActor actor, string? service, string? id)
    {
        if (!Any(actor)) return Denied();
        if (id is null)
        {
            if (!IsService(service)) return Invalid("Choose VPN or payroll.");
            if (!CanAccess(actor,service!)) return Denied();
            return sql.Read(db => DemoReply.Ok(db.Query(Columns+" WHERE tenant=$p0 AND service=$p1 ORDER BY created_at DESC,id LIMIT 100",Row,actor.Tenant,service)));
        }
        return sql.Read(db =>
        {
            var item = Load(db,actor.Tenant,id);
            if (item is null || !CanAccess(actor,item.Service)) return Hidden();
            var impact = CmdbStore.Assess(CmdbStore.AssessmentGraph(db,actor.Tenant,item.Service),item.CiId);
            return DemoReply.Ok(new { item, impact=CmdbStore.VisibleImpact(actor,impact), assessmentCurrent = item.GraphFingerprint == impact.Fingerprint,
                activity = Activity(db,actor,"change",id),
                versions = db.Query("SELECT terms,impact FROM ops_change_versions WHERE tenant=$p0 AND change_id=$p1 ORDER BY revision DESC LIMIT 20",
                    r => new { terms = JsonSerializer.Deserialize<Change>(r.GetString(0)), impact = CmdbStore.VisibleImpact(actor,JsonSerializer.Deserialize<ChangeImpact>(r.GetString(1))!) },actor.Tenant,id) });
        });
    }

    internal DemoReply Create(DemoActor actor, CreateChange command)
    {
        if (!Any(actor)) return Denied();
        if (!RequestId.IsValid(command.Id) || !RequestId.IsValid(command.CiId) || !ValidTerms(command.Terms)) return Invalid("Supply valid change terms and a configuration item.");
        return sql.Write(db =>
        {
            var ci = CmdbStore.Load(db,actor.Tenant,command.CiId);
            if (ci is null || !CanAccess(actor,ci.Service)) return Hidden();
            if (ci.State == "retired") return Conflict();
            if (!ValidProblem(db,actor,command.ProblemId,ci.Service)) return Hidden();
            var terms = command.Terms!;
            var item = new Change(command.Id,ci.Service,ci.Id,command.ProblemId,terms.Title!.Trim(),terms.Plan!.Trim(),terms.Rollback!.Trim(),
                terms.WindowStart,terms.WindowEnd,"draft",1,actor.UserId!,null,null,null,Now());
            if (Load(db,actor.Tenant,item.Id) is { } prior)
                return !CanAccess(actor,prior.Service) ? Hidden() : (prior with { CreatedAt = item.CreatedAt }) == item ? DemoReply.Ok(prior) : Conflict();
            if (terms.WindowEnd <= Now()) return Invalid("Choose a window that has not ended.");
            db.Execute("INSERT INTO ops_changes VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8,$p9,$p10,$p11,$p12,$p13,$p14,$p15,$p16)",actor.Tenant,
                item.Id,item.Service,item.CiId,item.ProblemId,item.Title,item.Plan,item.Rollback,item.WindowStart,item.WindowEnd,item.State,item.Revision,item.Owner,
                item.Reviewer,item.Risk,item.GraphFingerprint,item.CreatedAt);
            Audit(db,actor,"change",item.Id,1,"drafted","Manual implementation and rollback terms recorded.",Now());
            Version(db,actor,item,CmdbStore.Assess(CmdbStore.AssessmentGraph(db,actor.Tenant,ci.Service),ci.Id));
            return DemoReply.Created(item);
        });
    }

    internal DemoReply Revise(DemoActor actor, ReviseChange command) => sql.Write(db =>
    {
        if (!Any(actor)) return Denied();
        var item = Load(db,actor.Tenant,command.Id);
        if (item is null || !CanAccess(actor,item.Service)) return Hidden();
        if (item.Owner != actor.UserId) return DemoReply.Reject(403,"Only the change owner can revise terms.");
        if (item.Revision != command.ExpectedRevision || item.State is not ("draft" or "pending-review" or "approved" or "declined")) return Conflict();
        if (!ValidTerms(command.Terms) || command.Terms!.WindowEnd <= Now()) return Invalid("Supply valid terms and a window that has not ended.");
        var terms = command.Terms;
        var next = item with { Title=terms.Title!.Trim(), Plan=terms.Plan!.Trim(), Rollback=terms.Rollback!.Trim(), WindowStart=terms.WindowStart,
            WindowEnd=terms.WindowEnd, State="draft", Revision=item.Revision+1, Reviewer=null, Risk=null, GraphFingerprint=null };
        Save(db,actor,next,"revised","Approval and assessment reset.",CmdbStore.Assess(CmdbStore.AssessmentGraph(db,actor.Tenant,item.Service),item.CiId));
        return DemoReply.Ok(next);
    });

    internal DemoReply Act(DemoActor actor, ActOnChange command) => sql.Write(db =>
    {
        if (!Any(actor)) return Denied();
        var item = Load(db,actor.Tenant,command.Id);
        if (item is null || !CanAccess(actor,item.Service)) return Hidden();
        var isReview = command.Action is "approve" or "decline";
        if (isReview ? !actor.IsChangeReviewer || item.Owner == actor.UserId : item.Owner != actor.UserId)
            return DemoReply.Reject(403,"The change requires its owner or an independent reviewer assigned to this queue.");
        if (item.Revision != command.ExpectedRevision) return Conflict();
        var ci = CmdbStore.Load(db,actor.Tenant,item.CiId)!;
        var impact = CmdbStore.Assess(CmdbStore.AssessmentGraph(db,actor.Tenant,item.Service),item.CiId);
        if(command.Action is "submit" or "approve" or "start" && !CmdbStore.CanCoordinate(actor,impact))
            return DemoReply.Reject(403,"Cross-service impact requires an inventory manager assigned to both specialist queues.");
        var now = Now();
        var next = item with { Revision = item.Revision+1 };
        var note = command.Note?.Trim() ?? "";
        if (note.Length > 1000) return Invalid("Limit action notes to 1,000 characters.");
        switch (command.Action)
        {
            case "submit" when item.State == "draft" && ci.State != "retired" && item.WindowEnd > now:
                next = next with { State="pending-review", Risk=impact.Risk, GraphFingerprint=impact.Fingerprint };
                note = $"Assessment captured: {impact.Risk}, {impact.Affected.Length} affected configuration items.";
                break;
            case "approve" when item.State == "pending-review" && item.WindowEnd > now && ci.State != "retired" && item.GraphFingerprint == impact.Fingerprint && !Overlaps(db,actor,item):
                if (!Text(note)) return Invalid("Record the independent review decision.");
                next = next with { State="approved", Reviewer=actor.UserId };
                break;
            case "decline" when item.State == "pending-review":
                if (!Text(note)) return Invalid("Record the reason for declining.");
                next = next with { State="declined", Reviewer=actor.UserId };
                break;
            case "start" when item.State == "approved" && item.WindowStart <= now && now < item.WindowEnd && ci.State != "retired" && item.GraphFingerprint == impact.Fingerprint && !Overlaps(db,actor,item):
                if (!Text(note)) return Invalid("Record manual implementation authorisation and readiness.");
                next = next with { State="implementing" };
                break;
            case "complete" when item.State == "implementing":
                if (!Text(note)) return Invalid("Record implementation and verification evidence.");
                next = next with { State="completed" };
                break;
            case "rollback" when item.State == "implementing":
                if (!Text(note)) return Invalid("Record manual rollback and verification evidence.");
                next = next with { State="rolled-back" };
                break;
            case "cancel" when item.State is "draft" or "pending-review" or "approved":
                if (!Text(note)) return Invalid("Record the cancellation reason.");
                next = next with { State="cancelled" };
                break;
            default: return Conflict();
        }
        Save(db,actor,next,command.Action!,note,impact);
        return DemoReply.Ok(next);
    });

    private void Save(Sql.Session db,DemoActor actor,Change item,string action,string note,ChangeImpact impact)
    {
        db.Execute("""
            UPDATE ops_changes SET title=$p2,plan=$p3,rollback=$p4,window_start=$p5,window_end=$p6,state=$p7,revision=$p8,
            reviewer_id=$p9,risk=$p10,graph_fingerprint=$p11 WHERE tenant=$p0 AND id=$p1
            """,actor.Tenant,item.Id,item.Title,item.Plan,item.Rollback,item.WindowStart,item.WindowEnd,item.State,item.Revision,item.Reviewer,item.Risk,item.GraphFingerprint);
        Audit(db,actor,"change",item.Id,item.Revision,action,note,Now());
        Version(db,actor,item,impact);
    }

    private static void Version(Sql.Session db,DemoActor actor,Change item,ChangeImpact impact) => db.Execute(
        "INSERT INTO ops_change_versions VALUES ($p0,$p1,$p2,$p3,$p4)",actor.Tenant,item.Id,item.Revision,
        JsonSerializer.Serialize(item),JsonSerializer.Serialize(impact));

    private static bool Overlaps(Sql.Session db,DemoActor actor,Change item) => Convert.ToInt32(db.Scalar("""
        SELECT COUNT(*) FROM ops_changes WHERE tenant=$p0 AND (service=$p1 OR $p5=1) AND id<>$p2
        AND ((state='approved' AND window_start<$p3 AND window_end>$p4) OR state='implementing')
        """,actor.Tenant,item.Service,item.Id,item.WindowEnd,item.WindowStart,CmdbStore.HasCrossServiceDependencies(db,actor.Tenant))) > 0;

    private static bool ValidProblem(Sql.Session db,DemoActor actor,string? id,string service) =>
        id is null || (RequestId.IsValid(id) && ProblemStore.Load(db,actor.Tenant,id)?.Service == service);
    private static bool ValidTerms(ChangeTerms? terms) => terms is not null && Text(terms.Title,160) && Text(terms.Plan,2000) && Text(terms.Rollback,2000) &&
        terms.WindowStart >= 0 && terms.WindowEnd <= 253402300799 && terms.WindowEnd > terms.WindowStart && terms.WindowEnd-terms.WindowStart <= 86400;
    private long Now() => clock.GetUtcNow().ToUnixTimeSeconds();
    private const string Columns = "SELECT id,service,ci_id,problem_id,title,plan,rollback,window_start,window_end,state,revision,owner_id,reviewer_id,risk,graph_fingerprint,created_at FROM ops_changes";
    private static Change Row(DbDataReader r) => new(r.GetString(0),r.GetString(1),r.GetString(2),NullableString(r,3),r.GetString(4),r.GetString(5),r.GetString(6),r.GetInt64(7),r.GetInt64(8),r.GetString(9),r.GetInt32(10),r.GetString(11),NullableString(r,12),NullableString(r,13),NullableString(r,14),r.GetInt64(15));
    internal static Change? Load(Sql.Session db,string tenant,string id) => db.Query(Columns+" WHERE tenant=$p0 AND id=$p1",Row,tenant,id).SingleOrDefault();
}

public sealed record ChangeTerms(string? Title,string? Plan,string? Rollback,long WindowStart,long WindowEnd);
internal sealed record Change(string Id,string Service,string CiId,string? ProblemId,string Title,string Plan,string Rollback,long WindowStart,long WindowEnd,
    string State,int Revision,string Owner,string? Reviewer,string? Risk,string? GraphFingerprint,long CreatedAt);

