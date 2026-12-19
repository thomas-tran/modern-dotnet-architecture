using ServiceMind.ServiceDesk.Knowledge;
using static ServiceMind.ServiceDesk.Operations.OperationsData;

namespace ServiceMind.ServiceDesk.Operations;

public sealed class OperationsAdvice
{
    private readonly Sql sql;
    private readonly CopilotRanker ranker;
    internal OperationsAdvice(Sql sql,CopilotRanker ranker) => (this.sql,this.ranker) = (sql,ranker);

    internal async Task<DemoReply> Suggest(DemoActor actor, ReadOperationsAdvice query,CancellationToken ct)
    {
        if (!Any(actor)) return Denied();
        var original = sql.Read(db => Snapshot(db,actor,query));
        if (original is null) return Hidden();
        if (original.Revision != query.ExpectedRevision) return Conflict();
        if (original.Matches.Length == 0) return DemoReply.Ok(new { state="no-evidence", message="No active knowledge matches this record. Continue human investigation.", original.Impact });
        var (citation,engine) = await ranker.Select(original.Service,original.Matches,ct);
        ct.ThrowIfCancellationRequested();
        return sql.Read(db =>
        {
            var current = Snapshot(db,actor,query);
            if (current is null) return Hidden();
            var source = KnowledgeStore.Active(db,actor,citation.Id,citation.Revision,true);
            if (source is null || current.Revision != original.Revision || current.Impact?.Fingerprint != original.Impact?.Fingerprint) return Conflict();
            return DemoReply.Ok(new { state="review-required", engine, recordRevision=current.Revision,
                recommendation=source.Guidance, citation=source, current.Impact });
        });
    }

    private static AdviceSnapshot? Snapshot(Sql.Session db,DemoActor actor,ReadOperationsAdvice query)
    {
        string service, text;
        int revision;
        ChangeImpact? impact = null;
        switch (query.Kind)
        {
            case "problem" when ProblemStore.Load(db,actor.Tenant,query.Id) is { } problem && CanAccess(actor,problem.Service):
                (service,text,revision) = (problem.Service,problem.Title+" "+problem.Cause+" "+problem.Workaround,problem.Revision);
                break;
            case "change" when ChangeStore.Load(db,actor.Tenant,query.Id) is { } change && CanAccess(actor,change.Service):
                (service,text,revision) = (change.Service,change.Title+" "+change.Plan+" "+change.Rollback,change.Revision);
                impact = CmdbStore.Assess(CmdbStore.AssessmentGraph(db,actor.Tenant,service),change.CiId);
                break;
            case "ci" when CmdbStore.Load(db,actor.Tenant,query.Id) is { } ci && CanAccess(actor,ci.Service):
                (service,text,revision) = (ci.Service,ci.Name,ci.Revision);
                impact = CmdbStore.Assess(CmdbStore.AssessmentGraph(db,actor.Tenant,service),ci.Id);
                break;
            default: return null;
        }
        var matches = KnowledgeStore.Rank(db,actor,service,KnowledgeStore.Terms(text).Where(t=>t!=service).ToArray(),true,4);
        return new(service,revision,matches,impact is null?null:CmdbStore.VisibleImpact(actor,impact));
    }

    private sealed record AdviceSnapshot(string Service,int Revision,ArticleMatch[] Matches,ChangeImpact? Impact);
}
