using System.Data.Common;
using System.Text.RegularExpressions;
using ServiceMind.ServiceDesk.Desk;

namespace ServiceMind.ServiceDesk.Knowledge;

public sealed partial class KnowledgeStore
{
    private readonly Sql sql;
    private readonly TimeProvider clock;

    internal KnowledgeStore(Sql sql, TimeProvider clock) => (this.sql, this.clock) = (sql, clock);

    internal void Initialise() => sql.Write(db =>
    {
        if (sql.IsPostgres) db.Scalar("SELECT pg_advisory_xact_lock(434582148305)");
        return db.Execute("""
            CREATE TABLE IF NOT EXISTS desk_knowledge_revisions (
                tenant TEXT NOT NULL, id TEXT NOT NULL, revision INTEGER NOT NULL,
                service TEXT NOT NULL, audience TEXT NOT NULL, title TEXT NOT NULL, guidance TEXT NOT NULL,
                drafted_by TEXT NOT NULL, drafted_at BIGINT NOT NULL, published_by TEXT, published_at BIGINT,
                retired_by TEXT, retired_at BIGINT,
                PRIMARY KEY (tenant,id,revision));
            CREATE UNIQUE INDEX IF NOT EXISTS desk_knowledge_active
                ON desk_knowledge_revisions (tenant,id) WHERE published_at IS NOT NULL AND retired_at IS NULL;
            CREATE TABLE IF NOT EXISTS desk_knowledge_terms (
                tenant TEXT NOT NULL, term TEXT NOT NULL, id TEXT NOT NULL, revision INTEGER NOT NULL,
                weight INTEGER NOT NULL,
                PRIMARY KEY (tenant,term,id,revision),
                FOREIGN KEY (tenant,id,revision) REFERENCES desk_knowledge_revisions(tenant,id,revision));
            """);
    });

    private const string Columns = """
        SELECT id,revision,service,audience,title,guidance,published_at,retired_at FROM desk_knowledge_revisions
        """;
    private const string Visible = """
        tenant=$p0 AND published_at IS NOT NULL AND retired_at IS NULL
        AND (audience='requester' OR ($p1=1 AND service='vpn') OR ($p2=1 AND service='payroll'))
        """;

    internal DemoReply Search(DemoActor actor, string? service, string? query)
    {
        if ((service is not null && !IsService(service)) || query is not { Length: > 0 and <= 200 })
            return DemoReply.Reject(400, "Enter a search phrase of up to 200 characters and choose VPN or payroll as needed.");
        return sql.Read(db => DemoReply.Ok(Rank(db, actor, service, Terms(query), true, 10)
            .Select(match => match.Article).ToArray()));
    }

    internal DemoReply Read(DemoActor actor, string id, int revision) => sql.Read(db =>
        Active(db, actor, id, revision, true) is { } article ? DemoReply.Ok(article) : Hidden());

    internal DemoReply Manage(DemoActor actor)
    {
        if (!actor.IsKnowledgePublisher) return Denied();
        return sql.Read(db => DemoReply.Ok(db.Query(Columns + """
             WHERE tenant=$p0 ORDER BY id,revision DESC
            """, ReadRevision, actor.Tenant).Select(revision => revision.RetiredAt is null
                ? revision : revision with { Guidance = "" }).ToArray()));
    }

    internal DemoReply Draft(DemoActor actor, DraftArticle command)
    {
        if (!actor.IsKnowledgePublisher) return Denied();
        if (!RequestId.IsValid(command.Id) || !IsService(command.Service) ||
            command.Audience is not ("requester" or "operator") ||
            string.IsNullOrWhiteSpace(command.Title) || command.Title.Length > 120 ||
            string.IsNullOrWhiteSpace(command.Guidance) || command.Guidance.Length > 1200)
            return DemoReply.Reject(400, "Supply an article ID, service, audience, title and guidance.");
        return sql.Write(db =>
        {
            var latest = Latest(db, actor.Tenant, command.Id);
            var revision = latest?.Revision ?? 0;
            if (command.ExpectedRevision != revision || (latest is not null && latest.Service != command.Service))
                return Conflict();
            db.Execute("""
                INSERT INTO desk_knowledge_revisions (tenant,id,revision,service,audience,title,guidance,drafted_by,drafted_at)
                VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8)
                """, actor.Tenant, command.Id, revision + 1, command.Service, command.Audience,
                command.Title.Trim(), command.Guidance.Trim(), actor.UserId, Now());
            return DemoReply.Created(Latest(db, actor.Tenant, command.Id)!);
        });
    }

    internal DemoReply ChangePublication(DemoActor actor, ChangeArticlePublication command)
    {
        if (!actor.IsKnowledgePublisher) return Denied();
        return sql.Write(db =>
        {
            var revision = db.Query(Columns + " WHERE tenant=$p0 AND id=$p1 AND revision=$p2",
                ReadRevision, actor.Tenant, command.Id, command.Revision).SingleOrDefault();
            if (revision is null) return Hidden();
            if (revision.RetiredAt is not null) return Conflict();
            var now = Now();
            if (command.Withdraw)
            {
                if (revision.PublishedAt is null) return Conflict();
                db.Execute("""
                    UPDATE desk_knowledge_revisions SET retired_by=$p3,retired_at=$p4
                    WHERE tenant=$p0 AND id=$p1 AND revision=$p2
                    """, actor.Tenant, command.Id, command.Revision, actor.UserId, now);
                RemoveInactiveTerms(db, actor.Tenant, command.Id);
                return DemoReply.Ok(new { revision.Id, revision.Revision, retiredAt = now });
            }
            if (Latest(db, actor.Tenant, command.Id)?.Revision != command.Revision) return Conflict();
            if (revision.PublishedAt is not null) return DemoReply.Ok(revision);
            db.Execute("""
                UPDATE desk_knowledge_revisions SET retired_by=$p2,retired_at=$p3
                WHERE tenant=$p0 AND id=$p1 AND published_at IS NOT NULL AND retired_at IS NULL
                """, actor.Tenant, command.Id, actor.UserId, now);
            RemoveInactiveTerms(db, actor.Tenant, command.Id);
            db.Execute("""
                UPDATE desk_knowledge_revisions SET published_by=$p3,published_at=$p4
                WHERE tenant=$p0 AND id=$p1 AND revision=$p2
                """, actor.Tenant, command.Id, command.Revision, actor.UserId, now);
            var titleTerms = Terms(revision.Title).ToHashSet(StringComparer.Ordinal);
            foreach (var term in titleTerms.Concat(Terms(revision.Guidance)).Distinct(StringComparer.Ordinal))
                db.Execute("INSERT INTO desk_knowledge_terms VALUES ($p0,$p1,$p2,$p3,$p4)",
                    actor.Tenant, term, command.Id, command.Revision, titleTerms.Contains(term) ? 3 : 1);
            return DemoReply.Ok(revision with { PublishedAt = now });
        });
    }

    internal static ArticleCitation? Active(Sql.Session db, DemoActor actor, string id, int revision, bool includeOperator)
    {
        var restricted = includeOperator ? DeskAccess.RestrictedServices(actor) : [];
        return db.Query(Columns + " WHERE " + Visible + " AND id=$p3 AND revision=$p4",
            ReadCitation, actor.Tenant, restricted.Contains("vpn"), restricted.Contains("payroll"), id, revision).SingleOrDefault();
    }

    internal static ArticleMatch[] Rank(Sql.Session db, DemoActor actor, string? service, string[] terms,
        bool includeOperator, int limit)
    {
        if (terms.Length == 0) return [];
        var queryTerms = terms.Take(32).ToArray();
        var values = string.Join(",", queryTerms.Select((_, i) => $"$p{i + 5}"));
        var restricted = includeOperator ? DeskAccess.RestrictedServices(actor) : [];
        var articles = db.Query("""
             WITH ranked AS (
                 SELECT t.tenant,t.id,t.revision,SUM(t.weight) AS score
                 FROM desk_knowledge_terms t
                 JOIN desk_knowledge_revisions USING (tenant,id,revision)
                 WHERE
            """ + " " + Visible + """
                 AND ($p3='' OR service=$p3) AND t.term IN (
            """ + values + """
            )
                 GROUP BY t.tenant,t.id,t.revision
             )
            """ + " " + Columns + """
             JOIN ranked USING (tenant,id,revision)
             ORDER BY ranked.score DESC,id LIMIT $p4
            """, ReadCitation, [actor.Tenant, restricted.Contains("vpn"), restricted.Contains("payroll"), service ?? "", limit, ..queryTerms]);
        return articles.Select(article =>
        {
            var title = Terms(article.Title).ToHashSet(StringComparer.Ordinal);
            var guidance = Terms(article.Guidance).ToHashSet(StringComparer.Ordinal);
            var hits = queryTerms.Where(term => title.Contains(term) || guidance.Contains(term)).ToArray();
            return new ArticleMatch(article, hits.Length, hits.Sum(term => title.Contains(term) ? 3 : 1));
        }).ToArray();
    }

    private static void RemoveInactiveTerms(Sql.Session db, string tenant, string id) =>
        db.Execute("""
            DELETE FROM desk_knowledge_terms WHERE tenant=$p0 AND id=$p1 AND revision IN (
                SELECT revision FROM desk_knowledge_revisions WHERE tenant=$p0 AND id=$p1 AND retired_at IS NOT NULL)
            """, tenant, id);

    internal static string[] Terms(string input) => Words().Matches(input.ToLowerInvariant())
        .Select(match => match.Value).Where(term => !CommonWords.Contains(term)).Distinct(StringComparer.Ordinal).ToArray();

    private static readonly HashSet<string> CommonWords = new(StringComparer.Ordinal)
    {
        "and", "are", "can", "for", "getting", "has", "have", "how", "need", "please", "that", "the",
        "this", "was", "were", "what", "when", "with", "you", "your"
    };

    [GeneratedRegex(@"[\p{L}\p{Nd}]{2,}")]
    private static partial Regex Words();

    private long Now() => clock.GetUtcNow().ToUnixTimeSeconds();
    private static ArticleCitation ReadCitation(DbDataReader r) => new(r.GetString(0), r.GetInt32(1), r.GetString(2),
        r.GetString(3), r.GetString(4), r.GetString(5), r.GetInt64(6));
    private static ArticleRevision ReadRevision(DbDataReader r) => new(r.GetString(0), r.GetInt32(1), r.GetString(2),
        r.GetString(3), r.GetString(4), r.GetString(5), r.IsDBNull(6) ? null : r.GetInt64(6),
        r.IsDBNull(7) ? null : r.GetInt64(7));
    private static ArticleRevision? Latest(Sql.Session db, string tenant, string id) => db.Query(
        Columns + " WHERE tenant=$p0 AND id=$p1 ORDER BY revision DESC LIMIT 1", ReadRevision, tenant, id).SingleOrDefault();
    private static bool IsService(string? service) => service is "vpn" or "payroll";
    private static DemoReply Hidden() => DemoReply.Reject(404, "Article revision is unavailable.");
    private static DemoReply Denied() => DemoReply.Reject(403, "A knowledge publisher must manage articles.");
    private static DemoReply Conflict() => DemoReply.Reject(409, "The article revision or publication changed. Refresh and review.");
}

internal sealed record ArticleCitation(string Id, int Revision, string Service, string Audience,
    string Title, string Guidance, long PublishedAt)
{
    public string Url => $"/api/knowledge/articles/{Id}/revisions/{Revision}";
}

internal sealed record ArticleRevision(string Id, int Revision, string Service, string Audience,
    string Title, string Guidance, long? PublishedAt, long? RetiredAt);
internal sealed record ArticleMatch(ArticleCitation Article, int MatchedTerms, int Score);
