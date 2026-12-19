namespace ServiceMind.Demo;

/// <summary>One history line: its idempotency key, the request it belongs to, a kind, a sentence and when it happened.</summary>
internal sealed record HistoryEntry(string Entry, string Tenant, string RequestId, string Kind, string Detail,
    DateTimeOffset Occurred);

/// <summary>The timeline: what happened to a request, as the timeline consumer received it. Phase 3B makes it a module.</summary>
public sealed partial class DemoStore
{
    private const string TimelineSchema = """
        CREATE TABLE IF NOT EXISTS timeline (
            entry TEXT PRIMARY KEY NOT NULL, tenant TEXT NOT NULL, request_id TEXT NOT NULL,
            kind TEXT NOT NULL, detail TEXT NOT NULL, occurred BIGINT NOT NULL);
        CREATE INDEX IF NOT EXISTS timeline_request ON timeline(tenant,request_id,occurred);
        """;

    internal void RecordTimeline(HistoryEntry entry) => sql.Write(session => RecordTimeline(session, entry));

    /// <summary>Records the entry once. A repeated delivery of the same message finds its key and changes nothing.</summary>
    internal static int RecordTimeline(Sql.Session session, HistoryEntry entry) => session.Execute("""
        INSERT INTO timeline VALUES ($p0,$p1,$p2,$p3,$p4,$p5) ON CONFLICT(entry) DO NOTHING
        """, entry.Entry, entry.Tenant, entry.RequestId, entry.Kind, entry.Detail, entry.Occurred.ToUnixTimeMilliseconds());

    internal IReadOnlyList<object> Timeline(string tenant, string requestId) => sql.Read(session => session.Query("""
        SELECT kind,detail,occurred FROM timeline WHERE tenant=$p0 AND request_id=$p1
        ORDER BY occurred DESC,entry LIMIT 40
        """, row => (object)new { kind = row.GetString(0), detail = row.GetString(1), time = row.GetInt64(2) / 1000 },
        tenant, requestId));
}
