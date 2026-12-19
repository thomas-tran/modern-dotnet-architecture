using System.Data.Common;
using ServiceMind.ServiceDesk.Integrations;
using static ServiceMind.ServiceDesk.Operations.OperationsData;

namespace ServiceMind.ServiceDesk.Automation;

internal sealed record RecipeEvidence(string Recipe,int Version,string? ArticleId,int? ArticleRevision,string Publisher,string Rationale,long PublishedAt);
internal sealed record ModelDeployment(string Service,int Version,string EvaluationId,string ModelDigest,bool Enabled,string Reviewer,string Rationale,long PublishedAt);
internal sealed record AutomationProposal(string Id,string Service,string IncidentId,int IncidentRevision,string TargetId,int TargetRevision,string GraphFingerprint,
    string SignalCode,string Requester,string Engine,string ModelDigest,int DeploymentVersion,string? Recipe,int? EvidenceVersion,string? ArticleId,int? ArticleRevision,
    double? Score,string Explanation,string State,long CreatedAt,long ExpiresAt);

internal static class AutomationData
{
    internal static void Initialise(Sql sql)=>sql.Write(db=>
    {
        if(sql.IsPostgres)db.Scalar("SELECT pg_advisory_xact_lock(434582148315)");
        return db.Execute("""
            CREATE TABLE IF NOT EXISTS automation_recipe_evidence (
                tenant TEXT NOT NULL,recipe TEXT NOT NULL,version INTEGER NOT NULL,article_id TEXT,article_revision INTEGER,
                publisher TEXT NOT NULL,rationale TEXT NOT NULL,published_at BIGINT NOT NULL,
                PRIMARY KEY(tenant,recipe,version),
                FOREIGN KEY(tenant,article_id,article_revision) REFERENCES desk_knowledge_revisions(tenant,id,revision));
            CREATE TABLE IF NOT EXISTS automation_evaluations (
                tenant TEXT NOT NULL,id TEXT NOT NULL,service TEXT NOT NULL,requester TEXT NOT NULL,model_digest TEXT NOT NULL,
                result TEXT NOT NULL,created_at BIGINT NOT NULL,PRIMARY KEY(tenant,id));
            CREATE INDEX IF NOT EXISTS automation_eval_scope ON automation_evaluations(tenant,service,created_at,id);
            CREATE TABLE IF NOT EXISTS automation_model_deployments (
                tenant TEXT NOT NULL,service TEXT NOT NULL,version INTEGER NOT NULL,evaluation_id TEXT NOT NULL,model_digest TEXT NOT NULL,
                enabled INTEGER NOT NULL,reviewer TEXT NOT NULL,rationale TEXT NOT NULL,published_at BIGINT NOT NULL,
                PRIMARY KEY(tenant,service,version),FOREIGN KEY(tenant,evaluation_id) REFERENCES automation_evaluations(tenant,id));
            CREATE TABLE IF NOT EXISTS automation_proposals (
                tenant TEXT NOT NULL,id TEXT NOT NULL,service TEXT NOT NULL,incident_id TEXT NOT NULL,incident_revision INTEGER NOT NULL,
                target_id TEXT NOT NULL,target_revision INTEGER NOT NULL,graph_fingerprint TEXT NOT NULL,signal_code TEXT NOT NULL,
                requester TEXT NOT NULL,engine TEXT NOT NULL,model_digest TEXT NOT NULL,deployment_version INTEGER NOT NULL,recipe TEXT,
                evidence_version INTEGER,article_id TEXT,article_revision INTEGER,score DOUBLE PRECISION,explanation TEXT NOT NULL,
                state TEXT NOT NULL,created_at BIGINT NOT NULL,expires_at BIGINT NOT NULL,PRIMARY KEY(tenant,id),
                FOREIGN KEY(tenant,incident_id) REFERENCES monitoring_events(tenant,incident_id),
                FOREIGN KEY(tenant,target_id) REFERENCES ops_ci(tenant,id),
                FOREIGN KEY(tenant,recipe,evidence_version) REFERENCES automation_recipe_evidence(tenant,recipe,version));
            CREATE INDEX IF NOT EXISTS automation_proposal_scope ON automation_proposals(tenant,service,created_at,id);
            CREATE TABLE IF NOT EXISTS remediation_proposal_links (
                tenant TEXT NOT NULL,run_id TEXT NOT NULL,proposal_id TEXT NOT NULL,
                PRIMARY KEY(tenant,run_id),UNIQUE(tenant,proposal_id),
                FOREIGN KEY(tenant,run_id) REFERENCES remediation_runs(tenant,id),
                FOREIGN KEY(tenant,proposal_id) REFERENCES automation_proposals(tenant,id));
            """);
    });

    internal static RecipeEvidence? Evidence(Sql.Session db,string tenant,string recipe)=>db.Query("""
        SELECT recipe,version,article_id,article_revision,publisher,rationale,published_at FROM automation_recipe_evidence
        WHERE tenant=$p0 AND recipe=$p1 ORDER BY version DESC LIMIT 1
        """,r=>new RecipeEvidence(r.GetString(0),r.GetInt32(1),NullableString(r,2),Integer(r,3),r.GetString(4),r.GetString(5),r.GetInt64(6)),tenant,recipe).SingleOrDefault();

    internal static bool CitationCurrent(Sql.Session db,string tenant,string service,RecipeEvidence evidence)=>
        evidence.ArticleId is not null&&evidence.ArticleRevision.HasValue&&db.Scalar("""
            SELECT 1 FROM desk_knowledge_revisions WHERE tenant=$p0 AND id=$p1 AND revision=$p2 AND service=$p3
            AND audience='operator' AND published_at IS NOT NULL AND retired_at IS NULL
            """,tenant,evidence.ArticleId,evidence.ArticleRevision,service) is not null;

    internal static ModelDeployment? Deployment(Sql.Session db,string tenant,string service)=>db.Query("""
        SELECT service,version,evaluation_id,model_digest,enabled,reviewer,rationale,published_at FROM automation_model_deployments
        WHERE tenant=$p0 AND service=$p1 ORDER BY version DESC LIMIT 1
        """,r=>new ModelDeployment(r.GetString(0),r.GetInt32(1),r.GetString(2),r.GetString(3),r.GetInt32(4)==1,r.GetString(5),r.GetString(6),r.GetInt64(7)),tenant,service).SingleOrDefault();

    internal const string ProposalColumns="id,service,incident_id,incident_revision,target_id,target_revision,graph_fingerprint,signal_code,requester,engine,model_digest,deployment_version,recipe,evidence_version,article_id,article_revision,score,explanation,state,created_at,expires_at";
    internal static AutomationProposal ProposalRow(DbDataReader r)=>new(r.GetString(0),r.GetString(1),r.GetString(2),r.GetInt32(3),r.GetString(4),r.GetInt32(5),r.GetString(6),r.GetString(7),r.GetString(8),
        r.GetString(9),r.GetString(10),r.GetInt32(11),NullableString(r,12),Integer(r,13),NullableString(r,14),Integer(r,15),r.IsDBNull(16)?null:r.GetDouble(16),r.GetString(17),r.GetString(18),r.GetInt64(19),r.GetInt64(20));
    private static int? Integer(DbDataReader r,int index)=>r.IsDBNull(index)?null:r.GetInt32(index);
    internal static AutomationProposal? Proposal(Sql.Session db,string tenant,string id)=>db.Query("SELECT "+ProposalColumns+" FROM automation_proposals WHERE tenant=$p0 AND id=$p1",
        ProposalRow,tenant,id).SingleOrDefault();

    internal static string? ProposalForRun(Sql.Session db,string tenant,string runId)=>db.Scalar("SELECT proposal_id FROM remediation_proposal_links WHERE tenant=$p0 AND run_id=$p1",tenant,runId) as string;

    internal static bool Current(Sql.Session db,string tenant,AutomationProposal proposal,RemediationAssessment assessment,RecipeModel model)
    {
        if(proposal.State!="recommended"||proposal.Recipe is null||proposal.IncidentId!=assessment.Incident.Id||proposal.IncidentRevision!=assessment.Incident.Revision||
            proposal.TargetId!=assessment.Target.Id||proposal.TargetRevision!=assessment.Target.Revision||proposal.GraphFingerprint!=assessment.Impact.Fingerprint||
            proposal.SignalCode!=assessment.SignalCode||proposal.ModelDigest!=model.Digest||!assessment.Recipes.Any(r=>r.Id==proposal.Recipe))return false;
        var deployment=Deployment(db,tenant,proposal.Service);
        if(proposal.DeploymentVersion!=(deployment?.Version??0)||proposal.Engine!=(model.LearnedEnabled(deployment)?"learned":"rules"))return false;
        var evidence=Evidence(db,tenant,proposal.Recipe);
        return evidence is not null&&evidence.Version==proposal.EvidenceVersion&&evidence.ArticleId==proposal.ArticleId&&
            evidence.ArticleRevision==proposal.ArticleRevision&&CitationCurrent(db,tenant,proposal.Service,evidence);
    }
}
