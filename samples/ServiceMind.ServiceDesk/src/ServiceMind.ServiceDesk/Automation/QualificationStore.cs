using ServiceMind.ServiceDesk.Integrations;
using ServiceMind.ServiceDesk.Paging;
using ServiceMind.ServiceDesk.Desk;
using static ServiceMind.ServiceDesk.Operations.OperationsData;

namespace ServiceMind.ServiceDesk.Automation;

internal sealed record QualificationCheck(string Module,bool Configured,long EvidenceCount,long Outstanding,string State,string Detail,bool Required);

public sealed class QualificationStore
{
    private readonly Sql sql;
    private readonly TimeProvider clock;
    private readonly string profile;
    private readonly IRemediationProvider remediation;
    private readonly IPagingProvider paging;
    private readonly RecipeModel model;
    internal QualificationStore(Sql sql,TimeProvider clock,string profile,IRemediationProvider remediation,IPagingProvider paging,RecipeModel model)=>
        (this.sql,this.clock,this.profile,this.remediation,this.paging,this.model)=(sql,clock,profile,remediation,paging,model);

    internal DemoReply Read(DemoActor actor,string? service)
    {
        if((!actor.IsAutomationManager&&!actor.IsAutomationReviewer)||!IsService(service)||!CanAccess(actor,service!))return Denied();
        return sql.Read(db=>
        {
            long Count(string query,params object?[] args)=>Convert.ToInt64(db.Scalar(query,args));
            var tenant=actor.Tenant;
            var queue=DeskAccess.SpecialistQueue(service!);
            var oncall=DeskAccess.OnCallQueue(service!);
            var monitored=Count("""
                SELECT COUNT(*) FROM monitoring_events m JOIN desk_incidents i ON i.tenant=m.tenant AND i.id=m.incident_id
                WHERE m.tenant=$p0 AND m.service=$p1 AND i.queue=$p2
                """,tenant,service,queue);
            var reviewed=Count("""
                SELECT COUNT(*) FROM discovery_observations WHERE tenant=$p0 AND service=$p1 AND state='accepted' AND ci_id IS NOT NULL
                """,tenant,service);
            var pendingDiscovery=Count("SELECT COUNT(*) FROM discovery_observations WHERE tenant=$p0 AND service=$p1 AND state='pending-review'",tenant,service);
            var verified=Count("""
                SELECT COUNT(*) FROM remediation_runs r JOIN desk_incidents i ON i.tenant=r.tenant AND i.id=r.incident_id
                WHERE r.tenant=$p0 AND r.service=$p1 AND i.queue=$p2 AND r.state='completed' AND r.provider_reference IS NOT NULL AND r.verified_at IS NOT NULL
                """,tenant,service,queue);
            var advanced=Count("""
                SELECT COUNT(*) FROM remediation_proposal_links l JOIN remediation_runs r ON r.tenant=l.tenant AND r.id=l.run_id
                JOIN desk_incidents i ON i.tenant=r.tenant AND i.id=r.incident_id
                WHERE r.tenant=$p0 AND r.service=$p1 AND i.queue=$p2 AND r.state='completed' AND r.provider_reference IS NOT NULL
                """,tenant,service,queue);
            var uncertain=Count("""
                SELECT COUNT(*) FROM remediation_runs r JOIN desk_incidents i ON i.tenant=r.tenant AND i.id=r.incident_id
                WHERE r.tenant=$p0 AND r.service=$p1 AND i.queue=$p2 AND r.state IN ('uncertain','needs-attention')
                """,tenant,service,queue);
            var pages=Count("""
                SELECT COUNT(*) FROM (
                    SELECT incident_id FROM paging_deliveries WHERE tenant=$p0 AND queue=$p1 AND state='accepted'
                    GROUP BY incident_id HAVING COUNT(*)=3
                ) lifecycle
                """,tenant,oncall);
            var pageProblems=Count("SELECT COUNT(*) FROM paging_deliveries WHERE tenant=$p0 AND queue=$p1 AND state IN ('uncertain','failed','blocked')",tenant,oncall);
            var deployment=AutomationData.Deployment(db,tenant,service!);
            var modelActive=model.LearnedEnabled(deployment);
            var permitted=RecipeCatalog.All.Where(r=>r.Service==service&&remediation.HasTargets(r.Id)).ToArray();
            QualificationCheck Check(string name,bool configured,long evidence,long outstanding,string detail,bool required=true)=>new(name,configured,evidence,outstanding,
                !configured?required?"disabled":"policy-disabled":evidence==0?"awaiting-evidence":outstanding>0?"review-required":"observed",detail,required);
            var checks=new[]
            {
                Check("monitoring",true,monitored,0,"Authenticated monitoring events in the permitted specialist queue."),
                Check("discovery",true,reviewed,pendingDiscovery,"Accepted observations reconciled to authoritative configuration; outstanding observations await review."),
                Check("paging",paging.Route(oncall)!=null,pages,pageProblems,"Provider-accepted trigger, acknowledge and resolve sequences. External notification delivery requires responder validation."),
                Check("remediation",remediation.Enabled&&permitted.Length>0,verified,uncertain,"Provider-verified managed recovery records and configured service-specific recipe targets."),
                Check("advanced-automation",remediation.Enabled&&permitted.Any(r=>r.RequiresProposal),advanced,0,"Completed recovery operations linked to exact governed model or rules proposals and explicitly configured advanced targets."),
                Check("model-deployment",modelActive,modelActive?1:0,0,model.PermitLearned?"The current learned model digest has an independent deployment decision against its labelled synthetic holdout.":"Host policy retains the rules baseline pending representative model calibration.",model.PermitLearned)
            };
            return DemoReply.Ok(new {profile,service,asOf=clock.GetUtcNow().ToUnixTimeSeconds(),checks,
                evidenceScope=profile switch{"demo"=>"Local simulation","integration"=>"Signed integration fixtures","production"=>"Observed configured production connector receipts",_=>"Unknown"},
                liveQualification=profile=="production"?"Confirm actual recipient, source identity, provider effect and recovery with the dedicated pilot owner.":"External live-provider qualification remains pending."});
        });
    }
}
