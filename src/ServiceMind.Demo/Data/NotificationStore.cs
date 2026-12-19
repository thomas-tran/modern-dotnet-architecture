namespace ServiceMind.Demo;

/// <summary>The notifications sent about a request, as the notification consumer received them. Phase 3B makes it a module.</summary>
public sealed partial class DemoStore
{
    private const string NotificationSchema = """
        CREATE TABLE IF NOT EXISTS notifications (
            entry TEXT PRIMARY KEY NOT NULL, tenant TEXT NOT NULL, request_id TEXT NOT NULL,
            kind TEXT NOT NULL, detail TEXT NOT NULL, occurred BIGINT NOT NULL);
        CREATE INDEX IF NOT EXISTS notifications_request ON notifications(tenant,request_id,occurred);
        """;

    internal void RecordNotification(HistoryEntry entry) => sql.Write(session => RecordNotification(session, entry));

    /// <summary>Records the notification once. A repeated delivery of the same message changes nothing.</summary>
    internal static int RecordNotification(Sql.Session session, HistoryEntry entry) => session.Execute("""
        INSERT INTO notifications VALUES ($p0,$p1,$p2,$p3,$p4,$p5) ON CONFLICT(entry) DO NOTHING
        """, entry.Entry, entry.Tenant, entry.RequestId, entry.Kind, entry.Detail, entry.Occurred.ToUnixTimeMilliseconds());

    internal IReadOnlyList<object> Notifications(string tenant, string requestId) => sql.Read(session => session.Query("""
        SELECT kind,detail,occurred FROM notifications WHERE tenant=$p0 AND request_id=$p1
        ORDER BY occurred DESC,entry LIMIT 40
        """, row => (object)new { kind = row.GetString(0), detail = row.GetString(1), time = row.GetInt64(2) / 1000 },
        tenant, requestId));
}
