using System.Data.Common;
using ServiceMind.ServiceDesk.Knowledge;
using ServiceMind.ServiceDesk.Operations;
using ServiceMind.ServiceDesk.Desk;
using static ServiceMind.ServiceDesk.Operations.OperationsData;

namespace ServiceMind.ServiceDesk.MajorIncidents;

public sealed class RecoveryStore
{
    private readonly Sql sql;
    private readonly TimeProvider clock;
    internal RecoveryStore(Sql sql,TimeProvider clock)=>(this.sql,this.clock)=(sql,clock);
    private long Now()=>clock.GetUtcNow().ToUnixTimeSeconds();

    internal DemoReply Read(DemoActor actor,string id) => sql.Read(db=>
    {
        if(!Any(actor)) return Denied();
        var run=Load(db,actor.Tenant,id);
        var major=run is null?null:MajorData.Load(db,actor.Tenant,run.MajorId);
        if(run is null || major is null || !CanAccess(actor,major.Service)) return Hidden();
        var links=MajorData.Links(db,actor.Tenant,major.Id).Where(l=>MajorData.VisibleLink(l,major)).Select(l=>l.Id).ToHashSet(StringComparer.Ordinal);
        return DemoReply.Ok(new { run, major, targets=Targets(db,actor.Tenant,id).Where(t=>links.Contains(t.Id)),
            reviewCurrent=Current(db,actor.Tenant,major,run) && SourceCurrent(db,actor.Tenant,major,run),activity=Activity(db,actor,"recovery",id) });
    });

    internal DemoReply Queue(DemoActor actor,string? service)
    {
        if(!IsService(service) || !CanAccess(actor,service!)) return Denied();
        return sql.Read(db=>DemoReply.Ok(db.Query("""
            SELECT r.id,r.major_id,m.title,r.state,r.revision,r.requester_id,r.created_at
            FROM recovery_runs r JOIN major_incidents m ON m.tenant=r.tenant AND m.id=r.major_id
            WHERE r.tenant=$p0 AND m.service=$p1
            ORDER BY CASE WHEN r.state IN ('pending-review','approved','awaiting-confirmation') THEN 0 ELSE 1 END,r.created_at DESC,r.id LIMIT 100
            """,r=>new { id=r.GetString(0),majorId=r.GetString(1),title=r.GetString(2),state=r.GetString(3),revision=r.GetInt32(4),requester=r.GetString(5),createdAt=r.GetInt64(6) },actor.Tenant,service)));
    }

    internal DemoReply Create(DemoActor actor,RequestRecovery command)
    {
        if(!actor.IsMajorCommander || !Any(actor)) return Denied();
        if(!RequestId.IsValid(command.Id) || !RequestId.IsValid(command.MajorId) || !Text(command.Diagnosis,2000) || !Text(command.Guidance) ||
            command.Targets is not { Length:>=1 and <=20 } || command.Targets.Any(t=>t is null || !RequestId.IsValid(t.Id) || t.Revision<1) ||
            command.Targets.Select(t=>t.Id).Distinct(StringComparer.Ordinal).Count()!=command.Targets.Length ||
            (command.ArticleId is null)!=(command.ArticleRevision is null) || (command.ArticleId is not null && (!RequestId.IsValid(command.ArticleId) || command.ArticleRevision<1)))
            return Invalid("Supply verified diagnosis, requester guidance and an optional exact article revision.");
        return sql.Write(db=>
        {
            var major=MajorData.Load(db,actor.Tenant,command.MajorId);
            if(major is null || !CanAccess(actor,major.Service)) return Hidden();
            if(major.Commander!=actor.UserId) return Denied();
            if(Load(db,actor.Tenant,command.Id) is { } prior)
                return prior.MajorId==major.Id && prior.Requester==actor.UserId && prior.MajorRevision==command.ExpectedRevision &&
                    prior.Diagnosis==command.Diagnosis!.Trim() && prior.Guidance==command.Guidance!.Trim() && prior.ArticleId==command.ArticleId &&
                    prior.ArticleRevision==command.ArticleRevision && Targets(db,actor.Tenant,prior.Id).Select(t=>new IncidentReference(t.Id,t.ExpectedRevision)).OrderBy(t=>t.Id,StringComparer.Ordinal)
                        .SequenceEqual(command.Targets.OrderBy(t=>t.Id,StringComparer.Ordinal)) ? DemoReply.Ok(prior) : Conflict();
            if(major.Revision!=command.ExpectedRevision || major.State!="active" || MajorData.ActiveRun(db,actor.Tenant,major.Id)) return Conflict();
            var links=MajorData.Links(db,actor.Tenant,major.Id);
            if(!ReadyLinks(links,major) || !links.Any(l=>l.State=="open") || links.Count!=command.Targets.Length ||
                command.Targets.Any(t=>!links.Any(l=>l.Id==t.Id && l.Revision==t.Revision))) return Conflict();
            if(command.ArticleId is not null && KnowledgeStore.Active(db,actor,command.ArticleId,command.ArticleRevision!.Value,true)?.Service!=major.Service) return Hidden();
            var now=Now();
            var run=new RecoveryRun(command.Id,major.Id,major.Revision,actor.UserId!,command.Diagnosis!.Trim(),command.Guidance!.Trim(),
                command.ArticleId,command.ArticleRevision,"pending-review",1,null,null,now,now,null);
            db.Execute("INSERT INTO recovery_runs VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8,$p9,$p10,$p11,$p12,$p13,$p14,$p15)",
                actor.Tenant,run.Id,run.MajorId,run.MajorRevision,run.Requester,run.Diagnosis,run.Guidance,run.ArticleId,run.ArticleRevision,
                run.State,run.Revision,run.Reviewer,run.ApprovedUntil,run.CreatedAt,run.NextCheck,run.Outcome);
            foreach(var incident in links)
                db.Execute("INSERT INTO recovery_targets VALUES ($p0,$p1,$p2,$p3,$p4)",actor.Tenant,run.Id,incident.Id,incident.Revision,incident.State);
            MajorData.Audit(db,actor.Tenant,"recovery",run.Id,1,actor.UserId!,"requested","Recovery plan and exact target revisions saved.",now);
            return DemoReply.Created(run);
        });
    }

    internal DemoReply Decide(DemoActor actor,ActOnRecovery command) => sql.Write(db=>
    {
        if(!Any(actor)) return Denied();
        var run=Load(db,actor.Tenant,command.Id);
        var major=run is null?null:MajorData.Load(db,actor.Tenant,run.MajorId);
        if(run is null || major is null || !CanAccess(actor,major.Service)) return Hidden();
        if(run.Revision!=command.ExpectedRevision) return Conflict();
        var reviewer=actor.IsRecoveryReviewer && actor.UserId!=run.Requester && actor.UserId!=major.Commander;
        var commander=actor.IsMajorCommander && actor.UserId==major.Commander;
        if(!Text(command.Note)) return Invalid("Record the review or cancellation reason.");
        var next=run with { Revision=run.Revision+1 };
        switch(command.Action)
        {
            case "approve" when run.State=="pending-review":
                if(!reviewer) return Denied();
                if(!Current(db,actor.Tenant,major,run) || !SourceCurrent(db,actor.Tenant,major,run)) return Conflict();
                next=next with { State="approved",Reviewer=actor.UserId,ApprovedUntil=Now()+600,NextCheck=Now() };
                break;
            case "decline" when run.State=="pending-review":
                if(!reviewer) return Denied();
                next=next with { State="declined",Reviewer=actor.UserId,Outcome=command.Note!.Trim() };
                break;
            case "cancel" when run.State is "pending-review" or "approved":
                if(!commander && !reviewer) return Denied();
                next=next with { State="cancelled",Outcome=command.Note!.Trim() };
                break;
            default: return Conflict();
        }
        Save(db,actor.Tenant,next,actor.UserId!,command.Action!,command.Note!.Trim(),Now());
        return DemoReply.Ok(next);
    });

    // This is the only execution entry point. The worker invokes a fixed recipe in a single local transaction.
    internal bool AdvanceOne() => sql.Write(db=>
    {
        var now=Now();
        const string dueQuery="SELECT tenant,id FROM recovery_runs WHERE state IN ('approved','awaiting-confirmation') AND next_check<=$p0 ORDER BY next_check,tenant,id LIMIT 1";
        var due=db.Query(sql.IsPostgres ? dueQuery+" FOR UPDATE SKIP LOCKED" : dueQuery,
            r=>new { Tenant=r.GetString(0),Id=r.GetString(1) },now).SingleOrDefault();
        if(due is null) return false;
        var run=Load(db,due.Tenant,due.Id)!;
        var major=MajorData.Load(db,due.Tenant,run.MajorId)!;
        var worker="workflow:"+run.Id;
        if(run.State=="approved")
        {
            if(run.ApprovedUntil is null || run.ApprovedUntil<=now || !Current(db,due.Tenant,major,run) || !SourceCurrent(db,due.Tenant,major,run))
            {
                Block(db,due.Tenant,run,"Approval expired or incident, command or article evidence changed.",now);
                return true;
            }
            foreach(var target in Targets(db,due.Tenant,run.Id).Where(t=>t.InitialState=="open"))
                IncidentStore.ApplyApprovedRecovery(db,due.Tenant,IncidentStore.Load(db,due.Tenant,target.Id)!,run.Guidance,run.Id,now);
            MajorData.Save(db,due.Tenant,major with { State="monitoring",Revision=major.Revision+1 },worker,"monitoring","Approved requester guidance recorded atomically.",now);
            Save(db,due.Tenant,run with { State="awaiting-confirmation",Revision=run.Revision+1,NextCheck=now+2 },worker,"guidance-recorded",
                "Approved guidance sent to linked open incidents. Awaiting independent requester confirmations.",now);
            return true;
        }

        var links=MajorData.Links(db,due.Tenant,major.Id);
        var targets=Targets(db,due.Tenant,run.Id);
        if(major.State!="monitoring" || !targets.Select(t=>t.Id).ToHashSet(StringComparer.Ordinal).SetEquals(links.Select(l=>l.Id)) ||
            links.Any(l=>!MajorData.VisibleLink(l,major) || l.State is not ("awaiting-confirmation" or "verified")))
        {
            Block(db,due.Tenant,run,"Linked incident scope or recovery state changed during monitoring.",now);
            if(major.State=="monitoring") MajorData.Save(db,due.Tenant,major with { State="active",Revision=major.Revision+1 },worker,"monitoring-blocked","Review current linked incidents.",now);
            return true;
        }
        if(links.All(l=>l.State=="verified" && l.VerifiedAt is not null))
        {
            MajorData.Save(db,due.Tenant,major with { State="recovered",Revision=major.Revision+1,RecoveredAt=now },worker,"recovered","All linked incidents have verified recovery evidence.",now);
            Save(db,due.Tenant,run with { State="completed",Revision=run.Revision+1,Outcome="All linked incidents have verified recovery evidence." },worker,"completed","Recovery verified from the saved incident records.",now);
        }
        else db.Execute("UPDATE recovery_runs SET next_check=$p2 WHERE tenant=$p0 AND id=$p1",due.Tenant,run.Id,now+2);
        return true;
    });

    private static bool ReadyLinks(List<LinkedIncident> links,MajorIncident major) => links.Count>0 && links.All(l=>MajorData.VisibleLink(l,major) &&
        (l.State=="open"&&!l.IsMonitoring || (l.State=="verified" && l.VerifiedAt is not null)) && (l.Priority!="p1" || l.AcknowledgedAt is not null));

    private static bool Current(Sql.Session db,string tenant,MajorIncident major,RecoveryRun run)
    {
        if(major.State!="active" || major.Revision!=run.MajorRevision || major.Commander!=run.Requester) return false;
        var links=MajorData.Links(db,tenant,major.Id);
        var targets=Targets(db,tenant,run.Id);
        return ReadyLinks(links,major) && links.Count==targets.Count && targets.All(t=>links.Any(l=>l.Id==t.Id && l.Revision==t.ExpectedRevision && l.State==t.InitialState));
    }

    private static bool SourceCurrent(Sql.Session db,string tenant,MajorIncident major,RecoveryRun run) => run.ArticleId is null || db.Scalar("""
        SELECT 1 FROM desk_knowledge_revisions WHERE tenant=$p0 AND id=$p1 AND revision=$p2 AND service=$p3
            AND published_at IS NOT NULL AND retired_at IS NULL
        """,tenant,run.ArticleId,run.ArticleRevision,major.Service) is not null;

    private static void Block(Sql.Session db,string tenant,RecoveryRun run,string reason,long now) =>
        Save(db,tenant,run with { State="blocked",Revision=run.Revision+1,Outcome=reason },"workflow:"+run.Id,"blocked",reason,now);

    private static void Save(Sql.Session db,string tenant,RecoveryRun run,string actor,string action,string detail,long now)
    {
        db.Execute("UPDATE recovery_runs SET state=$p2,revision=$p3,reviewer_id=$p4,approved_until=$p5,next_check=$p6,outcome=$p7 WHERE tenant=$p0 AND id=$p1",
            tenant,run.Id,run.State,run.Revision,run.Reviewer,run.ApprovedUntil,run.NextCheck,run.Outcome);
        MajorData.Audit(db,tenant,"recovery",run.Id,run.Revision,actor,action,detail,now);
    }

    private const string Columns="SELECT id,major_id,major_revision,requester_id,diagnosis,guidance,article_id,article_revision,state,revision,reviewer_id,approved_until,created_at,next_check,outcome FROM recovery_runs";
    private static RecoveryRun Row(DbDataReader r)=>new(r.GetString(0),r.GetString(1),r.GetInt32(2),r.GetString(3),r.GetString(4),r.GetString(5),
        NullableString(r,6),r.IsDBNull(7)?null:r.GetInt32(7),r.GetString(8),r.GetInt32(9),NullableString(r,10),r.IsDBNull(11)?null:r.GetInt64(11),r.GetInt64(12),r.GetInt64(13),NullableString(r,14));
    private static RecoveryRun? Load(Sql.Session db,string tenant,string id)=>db.Query(Columns+" WHERE tenant=$p0 AND id=$p1",Row,tenant,id).SingleOrDefault();
    internal static List<RecoveryRun> List(Sql.Session db,string tenant,string majorId)=>db.Query(Columns+" WHERE tenant=$p0 AND major_id=$p1 ORDER BY created_at DESC,id LIMIT 30",Row,tenant,majorId);
    private static List<RecoveryTarget> Targets(Sql.Session db,string tenant,string id)=>db.Query("SELECT incident_id,expected_revision,initial_state FROM recovery_targets WHERE tenant=$p0 AND run_id=$p1 ORDER BY incident_id",
        r=>new RecoveryTarget(r.GetString(0),r.GetInt32(1),r.GetString(2)),tenant,id);
}

internal sealed record RecoveryRun(string Id,string MajorId,int MajorRevision,string Requester,string Diagnosis,string Guidance,string? ArticleId,int? ArticleRevision,
    string State,int Revision,string? Reviewer,long? ApprovedUntil,long CreatedAt,long NextCheck,string? Outcome);
internal sealed record RecoveryTarget(string Id,int ExpectedRevision,string InitialState);
