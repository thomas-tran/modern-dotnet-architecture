using System.Text.Json;
using ServiceMind.ServiceDesk.Integrations;
using ServiceMind.ServiceDesk.Knowledge;
using ServiceMind.ServiceDesk.Operations;
using ServiceMind.ServiceDesk.Desk;
using static ServiceMind.ServiceDesk.Operations.OperationsData;

namespace ServiceMind.ServiceDesk.Automation;

internal sealed record StoredEvaluation(string Id,string Service,string Requester,long CreatedAt,ModelEvaluation Result);
public sealed class AutomationStore
{
    private readonly Sql sql;
    private readonly TimeProvider clock;
    private readonly RecipeModel model;
    private readonly RemediationStore remediation;
    internal AutomationStore(Sql sql,TimeProvider clock,RecipeModel model,RemediationStore remediation)=>(this.sql,this.clock,this.model,this.remediation)=(sql,clock,model,remediation);
    private long Now()=>clock.GetUtcNow().ToUnixTimeSeconds();
    private static StoredEvaluation? Evaluation(Sql.Session db,string tenant,string id)=>db.Query(
        "SELECT id,service,requester,created_at,result FROM automation_evaluations WHERE tenant=$p0 AND id=$p1",
        r=>new StoredEvaluation(r.GetString(0),r.GetString(1),r.GetString(2),r.GetInt64(3),JsonSerializer.Deserialize<ModelEvaluation>(r.GetString(4))!),tenant,id).SingleOrDefault();

    internal DemoReply Catalogue(DemoActor actor,string? service)
    {
        if(!IsService(service)||!CanAccess(actor,service!))return Denied();
        return sql.Read(db=>
        {
            var recipes=RecipeCatalog.All.Where(r=>r.Service==service&&r.RequiresProposal).Select(recipe=>
            {
                var binding=AutomationData.Evidence(db,actor.Tenant,recipe.Id);
                var active=binding is not null&&AutomationData.CitationCurrent(db,actor.Tenant,service!,binding);
                return new {recipe,binding,active};
            }).ToArray();
            var deployment=AutomationData.Deployment(db,actor.Tenant,service!);
            var proposals=db.Query("SELECT "+AutomationData.ProposalColumns+"""
                 FROM automation_proposals p WHERE tenant=$p0 AND service=$p1
                 AND EXISTS(SELECT 1 FROM desk_incidents i WHERE i.tenant=p.tenant AND i.id=p.incident_id AND i.queue=$p2)
                 ORDER BY created_at DESC,id LIMIT 100
                """,AutomationData.ProposalRow,actor.Tenant,service,DeskAccess.SpecialistQueue(service!));
            var evaluations=actor.IsAutomationManager||actor.IsAutomationReviewer?db.Query("""
                SELECT id,service,requester,created_at,result FROM automation_evaluations
                WHERE tenant=$p0 AND service=$p1 ORDER BY created_at DESC,id LIMIT 50
                """,r=>new StoredEvaluation(r.GetString(0),r.GetString(1),r.GetString(2),r.GetInt64(3),JsonSerializer.Deserialize<ModelEvaluation>(r.GetString(4))!),actor.Tenant,service):[];
            return DemoReply.Ok(new {catalogVersion=RecipeCatalog.Version,model=RecipeModel.Name,digest=model.Digest,datasetDigest=model.DatasetDigest,
                engine=model.LearnedEnabled(deployment)?"learned":"rules",promotionPermitted=model.PermitLearned,deployment,recipes,proposals,
                evaluations=evaluations.Select(e=>new {e.Id,e.Service,e.Requester,e.CreatedAt,e.Result.Eligible,e.Result.Digest,e.Result.Rules,e.Result.Learned,e.Result.HoldoutCases})});
        });
    }

    internal DemoReply Bind(DemoActor actor,PublishRecipeEvidence command)
    {
        var recipe=RecipeCatalog.Find(command.Recipe);
        if(!actor.IsAutomationManager||recipe is not {RequiresProposal:true}||!CanAccess(actor,recipe.Service))return Denied();
        if(command.ExpectedVersion<0||!Text(command.Rationale)||(command.ArticleId is null)!=(command.ArticleRevision is null)||
            (command.ArticleId is not null&&(!RequestId.IsValid(command.ArticleId)||command.ArticleRevision<1)))return Invalid("Supply an evidence revision or withdraw it, with a publication rationale.");
        return sql.Write(db=>
        {
            var current=AutomationData.Evidence(db,actor.Tenant,recipe.Id);
            if((current?.Version??0)!=command.ExpectedVersion)return Conflict();
            if(command.ArticleId is not null)
            {
                var article=KnowledgeStore.Active(db,actor,command.ArticleId,command.ArticleRevision!.Value,true);
                if(article is null||article.Service!=recipe.Service||article.Audience!="operator")return Hidden();
            }
            var evidence=new RecipeEvidence(recipe.Id,command.ExpectedVersion+1,command.ArticleId,command.ArticleRevision,actor.UserId!,command.Rationale!.Trim(),Now());
            db.Execute("INSERT INTO automation_recipe_evidence VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7)",actor.Tenant,evidence.Recipe,evidence.Version,evidence.ArticleId,evidence.ArticleRevision,
                evidence.Publisher,evidence.Rationale,evidence.PublishedAt);
            return DemoReply.Created(evidence);
        });
    }

    internal DemoReply RunEvaluation(DemoActor actor,RunModelEvaluation command)
    {
        if(!actor.IsAutomationManager||!IsService(command.Service)||!CanAccess(actor,command.Service!))return Denied();
        if(!RequestId.IsValid(command.Id))return Invalid("Supply an evaluation identifier.");
        var result=model.Evaluate(command.Service!);
        return sql.Write(db=>
        {
            if(Evaluation(db,actor.Tenant,command.Id!) is { } prior)
                return prior.Service==command.Service&&prior.Requester==actor.UserId&&prior.Result.Digest==model.Digest?DemoReply.Ok(prior):Conflict();
            var now=Now();
            if(Convert.ToInt32(db.Scalar("SELECT COUNT(*) FROM automation_evaluations WHERE tenant=$p0 AND service=$p1 AND created_at>$p2",actor.Tenant,command.Service,now-3600))>=20)
                return DemoReply.Reject(429,"Evaluation rate limit reached for this service.");
            var item=new StoredEvaluation(command.Id!,command.Service!,actor.UserId!,now,result);
            db.Execute("INSERT INTO automation_evaluations VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6)",actor.Tenant,item.Id,item.Service,item.Requester,model.Digest,JsonSerializer.Serialize(result),now);
            return DemoReply.Created(item);
        });
    }

    internal DemoReply ReadEvaluation(DemoActor actor,string id)=>sql.Read(db=>
    {
        if(!actor.IsAutomationManager&&!actor.IsAutomationReviewer)return Denied();
        var evaluation=Evaluation(db,actor.Tenant,id);
        return evaluation is not null&&CanAccess(actor,evaluation.Service)?DemoReply.Ok(evaluation):Hidden();
    });

    internal DemoReply DecideDeployment(DemoActor actor,DecideModelDeployment command)
    {
        if(!actor.IsAutomationReviewer)return Denied();
        if(!Text(command.Rationale)||command.ExpectedVersion<0)return Invalid("Record the independent model deployment decision.");
        return sql.Write(db=>
        {
            var evaluation=Evaluation(db,actor.Tenant,command.Id);
            if(evaluation is null||!CanAccess(actor,evaluation.Service))return Hidden();
            if(evaluation.Requester==actor.UserId)return DemoReply.Reject(403,"A separate reviewer must decide model promotion.");
            var deployment=AutomationData.Deployment(db,actor.Tenant,evaluation.Service);
            if((deployment?.Version??0)!=command.ExpectedVersion)return Conflict();
            if(command.Enable)
            {
                if(!model.PermitLearned)return DemoReply.Reject(403,"Learned model promotion is disabled for this host pending production calibration.");
                if(!evaluation.Result.Eligible||evaluation.Result.Digest!=model.Digest||evaluation.Result.DatasetDigest!=model.DatasetDigest)return Conflict();
            }
            else if(deployment is not {Enabled:true}||deployment.EvaluationId!=evaluation.Id)return Conflict();
            var decision=new ModelDeployment(evaluation.Service,command.ExpectedVersion+1,evaluation.Id,evaluation.Result.Digest,command.Enable,actor.UserId!,command.Rationale!.Trim(),Now());
            db.Execute("INSERT INTO automation_model_deployments VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8)",actor.Tenant,decision.Service,decision.Version,decision.EvaluationId,decision.ModelDigest,
                decision.Enabled,decision.Reviewer,decision.Rationale,decision.PublishedAt);
            return DemoReply.Created(decision);
        });
    }

    internal DemoReply Generate(DemoActor actor,ProposeAutomation command)
    {
        if(!actor.IsRemediationOperator)return Denied();
        if(!RequestId.IsValid(command.Id)||!RequestId.IsValid(command.IncidentId)||command.ExpectedIncidentRevision<1)return Invalid("Supply a proposal identifier and current monitoring incident revision.");
        return sql.Write(db=>
        {
            var assessment=remediation.Assess(db,actor.Tenant,command.IncidentId!);
            if(assessment is null||!CanAccess(actor,assessment.Incident.Service))return Hidden();
            if(AutomationData.Proposal(db,actor.Tenant,command.Id!) is { } prior)
                return prior.Requester==actor.UserId&&prior.IncidentId==command.IncidentId&&prior.IncidentRevision==command.ExpectedIncidentRevision?DemoReply.Ok(prior):Conflict();
            if(!assessment.Ready||assessment.Incident.Revision!=command.ExpectedIncidentRevision||!CmdbStore.CanCoordinate(actor,assessment.Impact)||assessment.SignalCode==RecipeCatalog.General)return Conflict();
            var service=assessment.Incident.Service;
            var now=Now();
            if(Convert.ToInt32(db.Scalar("SELECT COUNT(*) FROM automation_proposals WHERE tenant=$p0 AND service=$p1 AND created_at>$p2",actor.Tenant,service,now-60))>=60)
                return DemoReply.Reject(429,"Automation proposal rate limit reached for this service.");
            var deployment=AutomationData.Deployment(db,actor.Tenant,service);
            var learned=model.LearnedEnabled(deployment);
            var prediction=learned?model.Predict(service,assessment.Incident.Symptoms):model.Rules(service,assessment.Incident.Symptoms);
            var candidate=assessment.Recipes.FirstOrDefault(r=>r.Id==prediction.Recipe&&r.Available);
            var evidence=candidate is null?null:AutomationData.Evidence(db,actor.Tenant,candidate.Id);
            var citation=evidence?.ArticleId is { } articleId&&evidence.ArticleRevision is { } articleRevision
                ?KnowledgeStore.Active(db,actor,articleId,articleRevision,true):null;
            var recommended=candidate is not null&&citation is {Audience:"operator"}&&citation.Service==service;
            var explanation=recommended?prediction.Explanation:prediction.Recipe is null?prediction.Explanation:
                "The selected recipe has no current scoped evidence binding or explicit provider target permission.";
            var proposal=new AutomationProposal(command.Id!,service,assessment.Incident.Id,assessment.Incident.Revision,assessment.Target.Id,assessment.Target.Revision,assessment.Impact.Fingerprint,
                assessment.SignalCode,actor.UserId!,learned?"learned":"rules",model.Digest,deployment?.Version??0,recommended?candidate!.Id:null,
                recommended?evidence!.Version:null,recommended?citation!.Id:null,recommended?citation!.Revision:null,prediction.Score,explanation,
                recommended?"recommended":"abstained",now,now+900);
            db.Execute("INSERT INTO automation_proposals (tenant,"+AutomationData.ProposalColumns+") VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8,$p9,$p10,$p11,$p12,$p13,$p14,$p15,$p16,$p17,$p18,$p19,$p20,$p21)",
                actor.Tenant,proposal.Id,proposal.Service,proposal.IncidentId,proposal.IncidentRevision,proposal.TargetId,proposal.TargetRevision,proposal.GraphFingerprint,proposal.SignalCode,proposal.Requester,
                proposal.Engine,proposal.ModelDigest,proposal.DeploymentVersion,proposal.Recipe,proposal.EvidenceVersion,proposal.ArticleId,proposal.ArticleRevision,proposal.Score,proposal.Explanation,proposal.State,proposal.CreatedAt,proposal.ExpiresAt);
            return DemoReply.Created(proposal);
        });
    }

    internal DemoReply ReadProposal(DemoActor actor,string id)=>sql.Read(db=>
    {
        var proposal=AutomationData.Proposal(db,actor.Tenant,id);
        if(proposal is null||!CanAccess(actor,proposal.Service)||IncidentStore.Load(db,actor.Tenant,proposal.IncidentId)?.Queue!=DeskAccess.SpecialistQueue(proposal.Service))return Hidden();
        var assessment=remediation.Assess(db,actor.Tenant,proposal.IncidentId);
        var current=assessment is {Ready:true}&&CmdbStore.CanCoordinate(actor,assessment.Impact)&&proposal.ExpiresAt>Now()&&
            AutomationData.Current(db,actor.Tenant,proposal,assessment,model)&&assessment.Recipes.Any(r=>r.Id==proposal.Recipe&&r.Available);
        var citation=current&&proposal.ArticleId is { } articleId&&proposal.ArticleRevision is { } articleRevision?KnowledgeStore.Active(db,actor,articleId,articleRevision,true):null;
        var linked=db.Scalar("SELECT run_id FROM remediation_proposal_links WHERE tenant=$p0 AND proposal_id=$p1",actor.Tenant,proposal.Id) as string;
        return DemoReply.Ok(new {item=proposal,current,citation,linkedRun=linked,recipe=proposal.Recipe is null?null:RecipeCatalog.Find(proposal.Recipe)});
    });
}
