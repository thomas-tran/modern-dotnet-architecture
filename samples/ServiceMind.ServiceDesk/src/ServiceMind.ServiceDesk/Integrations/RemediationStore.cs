using System.Data.Common;
using ServiceMind.ServiceDesk.Automation;
using ServiceMind.ServiceDesk.Operations;
using ServiceMind.ServiceDesk.Desk;
using static ServiceMind.ServiceDesk.Operations.OperationsData;

namespace ServiceMind.ServiceDesk.Integrations;

internal sealed record RemediationRun(string Id,string Service,string IncidentId,int IncidentRevision,string TargetId,int TargetRevision,
    string GraphFingerprint,string Risk,string Recipe,string Operation,string RequesterId,string Rationale,string State,int Revision,
    string? ReviewerId,long? ApprovedUntil,string? ProviderReference,string? Outcome,long? VerifiedAt,int Attempts,long CreatedAt,long NextCheck,string? LeaseId,long? LeaseUntil);
internal sealed record RemediationWork(string Tenant,string Id,string Lease,RemediationOperation Operation);
internal sealed record RecipeChoice(string Id,string Name,string Description,string Verification,bool Available,bool RequiresProposal);
internal sealed record RemediationAssessment(Incident Incident,ConfigurationItem Target,ChangeImpact Impact,string Recipe,bool Available,bool Ready,string Explanation,string SignalCode,RecipeChoice[] Recipes);

public sealed class RemediationStore
{
    private readonly Sql sql;
    private readonly TimeProvider clock;
    private readonly IRemediationProvider provider;
    private readonly RecipeModel model;
    private const string Active="('pending-review','approved','executing','uncertain','verifying','needs-attention')";
    private const string Columns="id,service,incident_id,incident_revision,target_id,target_revision,graph_fingerprint,risk,recipe,operation,requester_id,rationale,state,revision,reviewer_id,approved_until,provider_reference,outcome,verified_at,attempts,created_at,next_check,lease_id,lease_until";
    internal RemediationStore(Sql sql,TimeProvider clock,IRemediationProvider provider,RecipeModel model)=>(this.sql,this.clock,this.provider,this.model)=(sql,clock,provider,model);

    private long Now()=>clock.GetUtcNow().ToUnixTimeSeconds();
    private static long? Number(DbDataReader r,int i)=>r.IsDBNull(i)?null:r.GetInt64(i);
    private static RemediationRun Row(DbDataReader r)=>new(r.GetString(0),r.GetString(1),r.GetString(2),r.GetInt32(3),r.GetString(4),r.GetInt32(5),r.GetString(6),r.GetString(7),r.GetString(8),r.GetString(9),r.GetString(10),r.GetString(11),r.GetString(12),r.GetInt32(13),NullableString(r,14),Number(r,15),NullableString(r,16),NullableString(r,17),Number(r,18),r.GetInt32(19),r.GetInt64(20),r.GetInt64(21),NullableString(r,22),Number(r,23));
    private static RemediationRun? Load(Sql.Session db,string tenant,string id)=>db.Query("SELECT "+Columns+" FROM remediation_runs WHERE tenant=$p0 AND id=$p1",Row,tenant,id).SingleOrDefault();
    // A provider receipt or withdrawal of dispatch authority permanently closes PUT for this run.
    // Status queries remain available without changing its original approval or operation identifier.
    private static void SealDispatch(Sql.Session db,string tenant,string id,long now)=>db.Execute(
        "INSERT INTO remediation_dispatch_seals VALUES ($p0,$p1,$p2) ON CONFLICT(tenant,run_id) DO NOTHING",tenant,id,now);
    private static bool DispatchSealed(Sql.Session db,string tenant,string id)=>db.Scalar(
        "SELECT 1 FROM remediation_dispatch_seals WHERE tenant=$p0 AND run_id=$p1",tenant,id) is not null;

    internal RemediationAssessment? Assess(Sql.Session db,string tenant,string id)
    {
        var incident=IncidentStore.Load(db,tenant,id);
        var targetId=MonitoringStore.Target(db,tenant,id);
        var target=targetId is null?null:CmdbStore.Load(db,tenant,targetId);
        if(incident is null||target is null||target.Service!=incident.Service||incident.Queue!=DeskAccess.SpecialistQueue(incident.Service))return null;
        var signal=MonitoringStore.Signal(db,tenant,id);
        var recipes=RecipeCatalog.Candidates(incident.Service,signal,target.Kind).Select(recipe=>new RecipeChoice(recipe.Id,recipe.Name,recipe.Description,recipe.Verification,
            provider.Enabled&&provider.Allows(incident.Service,target.Id,recipe.Id),recipe.RequiresProposal)).ToArray();
        var available=recipes.Any(r=>r.Available);
        var ack=incident.Priority!="p1"||db.Scalar("SELECT 1 FROM desk_on_call_alerts WHERE tenant=$p0 AND incident_id=$p1 AND acknowledged_at IS NOT NULL",tenant,id)!=null;
        var ready=incident.State is "open" or "awaiting-confirmation" && incident.RespondedAt.HasValue && ack && target.State=="active";
        return new(incident,target,CmdbStore.Assess(CmdbStore.AssessmentGraph(db,tenant,incident.Service),target.Id),signal==RecipeCatalog.General?RecipeCatalog.Default(incident.Service):"",available,ready,
            !ready?"Requires an active target, an open triaged specialist incident and P1 on-call acknowledgement.":!available?"No enabled provider allowlist entry for an eligible recipe and target.":"Ready for an independent approval.",signal,recipes);
    }

    internal DemoReply Assessment(DemoActor actor,string id)=>sql.Read(db=>
        Assess(db,actor.Tenant,id) is { } item&&CanAccess(actor,item.Incident.Service)?DemoReply.Ok(item with {Impact=CmdbStore.VisibleImpact(actor,item.Impact),Ready=item.Ready&&CmdbStore.CanCoordinate(actor,item.Impact),Explanation=CmdbStore.CanCoordinate(actor,item.Impact)?item.Explanation:"Cross-service impact requires an inventory manager assigned to both specialist queues."}):Hidden());

    internal DemoReply Read(DemoActor actor,string? service,string? id)=>sql.Read(db=>
    {
        if(id is not null)
        {
            var item=Load(db,actor.Tenant,id);
            return item is not null&&Visible(db,actor,item)?View(db,actor,item):Hidden();
        }
        if(!IsService(service)||!CanAccess(actor,service!))return Denied();
        var runs=db.Query("SELECT "+Columns+" FROM remediation_runs r WHERE r.tenant=$p0 AND r.service=$p1 AND EXISTS (SELECT 1 FROM desk_incidents i WHERE i.tenant=r.tenant AND i.id=r.incident_id AND i.queue=$p2) ORDER BY r.created_at DESC,r.id LIMIT 100",Row,actor.Tenant,service,DeskAccess.SpecialistQueue(service!));
        return DemoReply.Ok(runs.Select(Public).ToArray());
    });

    private static bool Visible(Sql.Session db,DemoActor actor,RemediationRun item)=>CanAccess(actor,item.Service)&&
        IncidentStore.Load(db,actor.Tenant,item.IncidentId)?.Queue==DeskAccess.SpecialistQueue(item.Service);
    private static object Public(RemediationRun r)=>new {r.Id,r.Service,r.IncidentId,r.IncidentRevision,r.TargetId,r.TargetRevision,r.GraphFingerprint,r.Risk,r.Recipe,r.Operation,
        r.RequesterId,r.Rationale,r.State,r.Revision,r.ReviewerId,r.ApprovedUntil,r.ProviderReference,r.Outcome,r.VerifiedAt,r.Attempts,r.CreatedAt};
    private DemoReply View(Sql.Session db,DemoActor actor,RemediationRun item)=>DemoReply.Ok(new{item=Public(item),activity=Activity(db,actor,"remediation",item.Id),current=Matches(db,actor.Tenant,item),dispatchSealed=DispatchSealed(db,actor.Tenant,item.Id),proposalId=AutomationData.ProposalForRun(db,actor.Tenant,item.Id)});

    internal DemoReply Request(DemoActor actor,RequestRemediation command)
    {
        if(!actor.IsRemediationOperator)return Denied();
        if(!RequestId.IsValid(command.Id)||!RequestId.IsValid(command.IncidentId)||!Text(command.Rationale)||!Text(command.GraphFingerprint,64)||
            (command.ProposalId is not null&&!RequestId.IsValid(command.ProposalId)))
            return Invalid("Supply a request identifier, monitoring incident and rationale.");
        return sql.Write(db=>
        {
            var assessment=Assess(db,actor.Tenant,command.IncidentId!);
            if(assessment is null||!CanAccess(actor,assessment.Incident.Service))return Hidden();
            if(Load(db,actor.Tenant,command.Id!) is { } existing)
                return existing.RequesterId==actor.UserId&&existing.IncidentId==command.IncidentId&&existing.IncidentRevision==command.IncidentRevision&&
                    existing.TargetRevision==command.TargetRevision&&existing.GraphFingerprint==command.GraphFingerprint&&existing.Rationale==command.Rationale!.Trim()&&
                    AutomationData.ProposalForRun(db,actor.Tenant,existing.Id)==command.ProposalId
                    ?DemoReply.Ok(Public(existing)):Conflict();
            if(!CmdbStore.CanCoordinate(actor,assessment.Impact))return Denied();
            if(!assessment.Ready||!assessment.Available||assessment.Incident.Revision!=command.IncidentRevision||assessment.Target.Revision!=command.TargetRevision||
                assessment.Impact.Fingerprint!=command.GraphFingerprint)return Conflict();
            var now=Now();
            var recipe=assessment.Recipe;
            if(assessment.SignalCode!=RecipeCatalog.General)
            {
                if(command.ProposalId is null)return Conflict();
                var proposal=AutomationData.Proposal(db,actor.Tenant,command.ProposalId);
                if(proposal is null||proposal.Requester!=actor.UserId||proposal.ExpiresAt<=now||
                    !AutomationData.Current(db,actor.Tenant,proposal,assessment,model)||
                    db.Scalar("SELECT 1 FROM remediation_proposal_links WHERE tenant=$p0 AND proposal_id=$p1",actor.Tenant,command.ProposalId) is not null)return Conflict();
                recipe=proposal.Recipe!;
            }
            else if(command.ProposalId is not null)return Conflict();
            if(!provider.Allows(assessment.Incident.Service,assessment.Target.Id,recipe))return Conflict();
            if(db.Scalar("SELECT 1 FROM remediation_runs WHERE tenant=$p0 AND (target_id=$p1 OR incident_id=$p2) AND state IN "+Active,actor.Tenant,assessment.Target.Id,assessment.Incident.Id)!=null)return Conflict();
            var item=new RemediationRun(command.Id!,assessment.Incident.Service,assessment.Incident.Id,assessment.Incident.Revision,assessment.Target.Id,assessment.Target.Revision,
                assessment.Impact.Fingerprint,assessment.Impact.Risk,recipe,Guid.NewGuid().ToString("N"),actor.UserId!,command.Rationale!.Trim(),"pending-review",1,
                null,null,null,null,null,0,now,now,null,null);
            db.Execute("INSERT INTO remediation_runs (tenant,"+Columns+") VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8,$p9,$p10,$p11,$p12,$p13,$p14,$p15,$p16,$p17,$p18,$p19,$p20,$p21,$p22,$p23,$p24)",
                actor.Tenant,item.Id,item.Service,item.IncidentId,item.IncidentRevision,item.TargetId,item.TargetRevision,item.GraphFingerprint,item.Risk,item.Recipe,item.Operation,item.RequesterId,
                item.Rationale,item.State,item.Revision,item.ReviewerId,item.ApprovedUntil,item.ProviderReference,item.Outcome,item.VerifiedAt,item.Attempts,item.CreatedAt,item.NextCheck,item.LeaseId,item.LeaseUntil);
            IntegrationData.Audit(db,actor.Tenant,item.Id,1,actor.UserId!,"requested",item.Rationale,now);
            if(command.ProposalId is not null)db.Execute("INSERT INTO remediation_proposal_links VALUES ($p0,$p1,$p2)",actor.Tenant,item.Id,command.ProposalId);
            return DemoReply.Created(Public(item));
        });
    }

    internal DemoReply Decide(DemoActor actor,ActOnRemediation command)=>sql.Write(db=>
    {
        var item=Load(db,actor.Tenant,command.Id);
        if(item is null||!Visible(db,actor,item))return Hidden();
        if(item.Revision!=command.ExpectedRevision)return Conflict();
        if(!Text(command.Note))return Invalid("Add an audit note.");
        var reviewer=actor.IsRemediationReviewer&&actor.UserId!=item.RequesterId;
        var requester=actor.IsRemediationOperator&&actor.UserId==item.RequesterId;
        var now=Now();
        RemediationRun next;
        switch(command.Action)
        {
            case "approve" when reviewer&&item.State=="pending-review":
                if(Assess(db,actor.Tenant,item.IncidentId) is { } reviewAssessment&&!CmdbStore.CanCoordinate(actor,reviewAssessment.Impact))return Denied();
                if(!Matches(db,actor.Tenant,item)||!provider.Allows(item.Service,item.TargetId,item.Recipe))return Conflict();
                next=item with {State="approved",ReviewerId=actor.UserId,ApprovedUntil=now+600,NextCheck=now};break;
            case "decline" when reviewer&&item.State=="pending-review":
                next=item with {State="declined",ReviewerId=actor.UserId,Outcome="Declined by reviewer."};break;
            case "cancel" when (requester||reviewer)&&item.State is "pending-review" or "approved":
                next=item with {State="cancelled",Outcome="Cancelled before execution."};break;
            case "reconcile" when (requester||reviewer)&&item.State=="needs-attention":
                SealDispatch(db,actor.Tenant,item.Id,now);
                next=item with {State="uncertain",NextCheck=now};break;
            default:return Denied();
        }
        Save(db,actor.Tenant,next,actor.UserId!,command.Action!,command.Note!.Trim(),now);
        return View(db,actor,next with {Revision=next.Revision+1});
    });

    private bool Matches(Sql.Session db,string tenant,RemediationRun item)
    {
        var assessment=Assess(db,tenant,item.IncidentId);
        if(assessment is not {Ready:true}||assessment.Incident.Revision!=item.IncidentRevision||assessment.Target.Id!=item.TargetId||
            assessment.Target.Revision!=item.TargetRevision||assessment.Impact.Fingerprint!=item.GraphFingerprint||!assessment.Recipes.Any(r=>r.Id==item.Recipe))return false;
        if(assessment.SignalCode==RecipeCatalog.General)return assessment.Recipe==item.Recipe;
        var proposalId=AutomationData.ProposalForRun(db,tenant,item.Id);
        var proposal=proposalId is null?null:AutomationData.Proposal(db,tenant,proposalId);
        return proposal is not null&&proposal.Recipe==item.Recipe&&AutomationData.Current(db,tenant,proposal,assessment,model);
    }

    private static void Save(Sql.Session db,string tenant,RemediationRun item,string actor,string action,string detail,long now)
    {
        db.Execute("""
            UPDATE remediation_runs SET state=$p2,revision=$p3,reviewer_id=$p4,approved_until=$p5,provider_reference=$p6,outcome=$p7,
                verified_at=$p8,attempts=$p9,next_check=$p10,lease_id=$p11,lease_until=$p12 WHERE tenant=$p0 AND id=$p1
            """,tenant,item.Id,item.State,item.Revision+1,item.ReviewerId,item.ApprovedUntil,item.ProviderReference,item.Outcome,item.VerifiedAt,item.Attempts,item.NextCheck,item.LeaseId,item.LeaseUntil);
        IntegrationData.Audit(db,tenant,item.Id,item.Revision+1,actor,action,detail,now);
    }

    internal RemediationWork? Claim()=>sql.Write(db=>
    {
        var now=Now();
        const string query="SELECT tenant,id FROM remediation_runs WHERE state IN ('approved','executing','uncertain','verifying') AND next_check<=$p0 AND (lease_until IS NULL OR lease_until<=$p0) ORDER BY next_check,tenant,id LIMIT 1";
        var due=db.Query(query+(sql.IsPostgres?" FOR UPDATE SKIP LOCKED":""),r=>(Tenant:r.GetString(0),Id:r.GetString(1)),now).SingleOrDefault();
        if(due.Tenant is null)return null;
        var item=Load(db,due.Tenant,due.Id)!;
        if(item.State=="approved"&&(!Matches(db,due.Tenant,item)||(item.ApprovedUntil is null||item.ApprovedUntil<=now)||!provider.Allows(item.Service,item.TargetId,item.Recipe)))
        {
            Save(db,due.Tenant,item with {State="blocked",Outcome="Approval expired or its evidence/allowlist changed."},"remediation-worker","blocked","No provider action was attempted.",now);
            return null;
        }
        var lease=Guid.NewGuid().ToString("N");
        var next=item with {State=item.State=="approved"?"executing":item.State,LeaseId=lease,LeaseUntil=now+45};
        if(item.State=="approved")Save(db,due.Tenant,next,"remediation-worker","execution-intent","Durable operation reserved before provider access.",now);
        else db.Execute("UPDATE remediation_runs SET lease_id=$p2,lease_until=$p3 WHERE tenant=$p0 AND id=$p1",due.Tenant,item.Id,lease,now+45);
        return new RemediationWork(due.Tenant,item.Id,lease,new(due.Tenant,item.Operation,item.Service,item.TargetId,item.Recipe));
    });

    private RemediationRun? Owned(Sql.Session db,RemediationWork work,long now)
    {
        var item=Load(db,work.Tenant,work.Id);
        return item?.LeaseId==work.Lease&&item.LeaseUntil>now?item:null;
    }

    internal bool AuthorizeDispatch(RemediationWork work)=>sql.Write(db=>
    {
        var now=Now();
        var item=Owned(db,work,now);
        if(item is null)return false;
        var sealedDispatch=DispatchSealed(db,work.Tenant,item.Id)||item.ProviderReference is not null;
        if((item.ApprovedUntil is null||item.ApprovedUntil<=now)||!Matches(db,work.Tenant,item)||!provider.Allows(item.Service,item.TargetId,item.Recipe)||item.Attempts>=3||sealedDispatch)
        {
            SealDispatch(db,work.Tenant,item.Id,now);
            var next=item with {State=item.Attempts==0&&!sealedDispatch?"blocked":"needs-attention",Outcome="Provider has no receipt; fresh execution is no longer authorised.",LeaseId=null,LeaseUntil=null};
            Save(db,work.Tenant,next,"remediation-worker",next.State,next.Outcome!,now);
            return false;
        }
        Save(db,work.Tenant,item with {State="executing",Attempts=item.Attempts+1},"remediation-worker","dispatch","Attempt reserved against the existing operation identifier.",now);
        return true;
    });

    internal void Finish(RemediationWork work,RemediationResult? result)=>sql.Write(db=>
    {
        var now=Now();
        var item=Owned(db,work,now);
        if(item is null)return false;
        if(result is not null)SealDispatch(db,work.Tenant,item.Id,now);
        var next=item with {LeaseId=null,LeaseUntil=null,NextCheck=now+3};
        if(result is null)next=next with {State="uncertain",Outcome="Provider response unavailable; reconcile the existing operation."};
        else if(result.State=="failed")next=next with {State="failed",ProviderReference=result.Reference,Outcome="Provider reported a terminal failure. Incident remains open."};
        else if(result.State=="succeeded"&&result.Healthy)
        {
            if(Matches(db,work.Tenant,item))
            {
                var incident=IncidentStore.Load(db,work.Tenant,item.IncidentId)!;
                IncidentStore.ApplyVerifiedRemediation(db,work.Tenant,incident,item.Operation,result.Reference!,now);
                next=next with {State="completed",ProviderReference=result.Reference,VerifiedAt=now,Outcome="Provider reported healthy service for the approved operation."};
            }
            else next=next with {State="needs-attention",ProviderReference=result.Reference,Outcome="Provider reports healthy; approved incident or configuration evidence changed. Manual review required."};
        }
        else next=next with {State="verifying",ProviderReference=result.Reference,Outcome="Waiting for provider health evidence."};
        if(next.State==item.State&&next.Outcome==item.Outcome&&next.ProviderReference==item.ProviderReference)
            db.Execute("UPDATE remediation_runs SET lease_id=NULL,lease_until=NULL,next_check=$p2 WHERE tenant=$p0 AND id=$p1",work.Tenant,item.Id,next.NextCheck);
        else Save(db,work.Tenant,next,"remediation-worker",next.State,next.Outcome!,now);
        return true;
    });
}
