using ServiceMind.ServiceDesk.Knowledge;
using ServiceMind.ServiceDesk.Operations;
using static ServiceMind.ServiceDesk.Operations.OperationsData;

namespace ServiceMind.ServiceDesk.MajorIncidents;

public sealed class MajorDiagnosis
{
    private readonly Sql sql;
    private readonly CopilotRanker ranker;
    internal MajorDiagnosis(Sql sql,CopilotRanker ranker)=>(this.sql,this.ranker)=(sql,ranker);

    internal async Task<DemoReply> Suggest(DemoActor actor,ReadMajorDiagnosis command,CancellationToken ct)
    {
        if(!Any(actor)) return Denied();
        var initial=sql.Read(db=>Snapshot(db,actor,command.Id));
        if(initial is null) return Hidden();
        if(initial.Item.Revision!=command.ExpectedRevision) return Conflict();
        if(initial.Matches.Length==0) return DemoReply.Ok(View(initial,null,"rules"));
        var (article,engine)=await ranker.Select(initial.Item.Service,initial.Matches,ct);
        ct.ThrowIfCancellationRequested();
        return sql.Read(db=>
        {
            var current=Snapshot(db,actor,command.Id);
            if(current is null) return Hidden();
            var source=KnowledgeStore.Active(db,actor,article.Id,article.Revision,true);
            if(current.Item.Revision!=initial.Item.Revision || current.Fingerprint!=initial.Fingerprint || source is null) return Conflict();
            return DemoReply.Ok(View(current,source,engine));
        });
    }

    private static DiagnosisSnapshot? Snapshot(Sql.Session db,DemoActor actor,string id)
    {
        var item=MajorData.Load(db,actor.Tenant,id);
        if(item is null || !CanAccess(actor,item.Service)) return null;
        var all=MajorData.Links(db,actor.Tenant,id);
        var links=all.Where(l=>MajorData.VisibleLink(l,item)).ToArray();
        var terms=KnowledgeStore.Terms(item.Title+" "+string.Join(" ",links.Select(l=>l.Symptoms))).Where(t=>t!=item.Service).ToArray();
        var matches=KnowledgeStore.Rank(db,actor,item.Service,terms,true,4);
        return new(item,links,all.Count-links.Length,Fingerprint(all),matches);
    }

    private static object View(DiagnosisSnapshot snapshot,ArticleCitation? citation,string engine)
    {
        var verified=snapshot.Links.Count(l=>l.State=="verified" && l.VerifiedAt is not null);
        var pending=snapshot.Links.Count(l=>l.Priority=="p1" && l.AcknowledgedAt is null);
        return new
        {
            state=citation is null?"no-evidence":"review-required",engine,majorRevision=snapshot.Item.Revision,
            evidence=snapshot.Links.Select(l=>new { l.Id,l.Revision,l.Priority,l.State,l.VerifiedAt,l.AcknowledgedAt }),
            summary=$"{snapshot.Links.Length} visible linked incidents, {verified} verified recoveries, {pending} unacknowledged critical alerts, {snapshot.Unavailable} unavailable links.",
            recommendation=citation?.Guidance??"No active knowledge matches the saved symptoms. Investigate manually and record verified diagnosis.",
            citation
        };
    }

    private sealed record DiagnosisSnapshot(MajorIncident Item,LinkedIncident[] Links,int Unavailable,string Fingerprint,ArticleMatch[] Matches);
}
