using ServiceMind.ServiceDesk.Desk;

namespace ServiceMind.ServiceDesk.Knowledge;

public sealed class AnalystCopilot
{
    private readonly Sql sql;
    private readonly TimeProvider clock;
    private readonly CopilotRanker ranker;

    internal AnalystCopilot(Sql sql, TimeProvider clock, CopilotRanker ranker) =>
        (this.sql, this.clock, this.ranker) = (sql, clock, ranker);

    internal static void Initialise(Sql sql) => sql.Write(db =>
    {
        if (sql.IsPostgres) db.Scalar("SELECT pg_advisory_xact_lock(434582148306)");
        return db.Execute("""
            CREATE TABLE IF NOT EXISTS desk_copilot_drafts (
                tenant TEXT NOT NULL, id TEXT NOT NULL, incident_id TEXT NOT NULL, incident_revision INTEGER NOT NULL,
                operator_id TEXT NOT NULL, audience TEXT NOT NULL, article_id TEXT NOT NULL, article_revision INTEGER NOT NULL,
                engine TEXT NOT NULL, created_at BIGINT NOT NULL,
                PRIMARY KEY (tenant,id),
                FOREIGN KEY (tenant,incident_id) REFERENCES desk_incidents(tenant,id),
                FOREIGN KEY (tenant,article_id,article_revision) REFERENCES desk_knowledge_revisions(tenant,id,revision));
            """);
    });

    internal async Task<DemoReply> Suggest(DemoActor actor, SuggestCopilot command, CancellationToken ct)
    {
        if (!DeskAccess.AnySupport(actor)) return Denied();
        if (command.Audience is not ("requester" or "operator"))
            return DemoReply.Reject(400, "Choose operator or requester as the draft audience.");
        var includeOperator = command.Audience == "operator";
        var snapshot = sql.Read(db =>
        {
            var incident = IncidentStore.Load(db, actor.Tenant, command.IncidentId);
            if (incident is null || !DeskAccess.CanHandle(actor, incident.Queue))
                return ((Incident?)null, Array.Empty<ArticleMatch>());
            if (incident.Revision != command.ExpectedRevision || incident.State != "open")
                return (incident, Array.Empty<ArticleMatch>());
            // The caller chooses the incident, but only saved symptoms determine matches.
            var terms = KnowledgeStore.Terms(incident.Symptoms).Where(term => term != incident.Service).ToArray();
            return (incident, KnowledgeStore.Rank(db, actor, incident.Service, terms, includeOperator, 4));
        });
        var (original, shortlist) = snapshot;
        if (original is null) return Hidden();
        if (original.Revision != command.ExpectedRevision || original.State != "open") return Changed();
        if (shortlist.Length == 0)
            return DemoReply.Ok(new { state = "no-evidence", message = "No active article matches this incident and audience. Continue manual triage." });

        var (citation, engine) = await ranker.Select(original.Service, shortlist, ct);
        ct.ThrowIfCancellationRequested();
        return sql.Write(db =>
        {
            var incident = IncidentStore.Load(db, actor.Tenant, command.IncidentId);
            if (incident is null || !DeskAccess.CanHandle(actor, incident.Queue)) return Hidden();
            var source = KnowledgeStore.Active(db, actor, citation.Id, citation.Revision, includeOperator);
            if (incident.Revision != original.Revision || source is null) return Changed();
            var draft = new CopilotDraft(Guid.NewGuid().ToString("N"), incident.Revision, command.Audience,
                source.Id, source.Revision, engine, clock.GetUtcNow().ToUnixTimeSeconds());
            db.Execute("INSERT INTO desk_copilot_drafts VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8,$p9)",
                actor.Tenant, draft.Id, incident.Id, draft.IncidentRevision, actor.UserId, draft.Audience, draft.ArticleId,
                draft.ArticleRevision, draft.Engine, draft.CreatedAt);
            return DemoReply.Created(View(draft, incident, source));
        });
    }

    internal DemoReply Read(DemoActor actor, ReadCopilot command)
    {
        if (!DeskAccess.AnySupport(actor)) return Denied();
        return sql.Read(db =>
        {
            var draft = db.Query("""
                SELECT id,incident_revision,audience,article_id,article_revision,engine,created_at
                FROM desk_copilot_drafts WHERE tenant=$p0 AND incident_id=$p1 AND id=$p2 AND operator_id=$p3
                """, row => new CopilotDraft(row.GetString(0), row.GetInt32(1), row.GetString(2), row.GetString(3),
                row.GetInt32(4), row.GetString(5), row.GetInt64(6)), actor.Tenant, command.IncidentId,
                command.DraftId, actor.UserId).SingleOrDefault();
            if (draft is null) return Hidden();
            var incident = IncidentStore.Load(db, actor.Tenant, command.IncidentId);
            if (incident is null || !DeskAccess.CanHandle(actor, incident.Queue)) return Hidden();
            var source = KnowledgeStore.Active(db, actor, draft.ArticleId, draft.ArticleRevision, draft.Audience == "operator");
            return incident.Revision == draft.IncidentRevision && source is not null
                ? DemoReply.Ok(View(draft, incident, source)) : Changed();
        });
    }

    private static object View(CopilotDraft draft, Incident incident, ArticleCitation source) => new
    {
        state = "review-required", draft.Id, draft.IncidentRevision, draft.Audience, draft.Engine, draft.CreatedAt,
        triage = draft.Audience == "operator" ? new { incident.Service, incident.Queue, incident.Priority } : null,
        recommendation = source.Guidance, citation = source
    };

    private static DemoReply Denied() => DemoReply.Reject(403, "Only service desk operators can use the analyst copilot.");
    private static DemoReply Hidden() => DemoReply.Reject(404, "Incident or draft not found.");
    private static DemoReply Changed() => DemoReply.Reject(409, "The incident revision or cited article changed. Request a new draft.");

    private sealed record CopilotDraft(string Id, int IncidentRevision, string Audience, string ArticleId,
        int ArticleRevision, string Engine, long CreatedAt);
}
