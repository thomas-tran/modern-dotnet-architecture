namespace ServiceMind.Demo;

/// <summary>A staged message as a module outbox holds it, with the columns the local relay needs.</summary>
internal sealed record OutboxRow(long Sequence, string MessageId, string Tenant, string MessageType, string RequestId,
    byte[] Payload);

/// <summary>A delivery the local relay still owes one recipient.</summary>
internal sealed record PendingDelivery(long Delivery, string Recipient, string Tenant, string MessageType, byte[] Payload);

/// <summary>
/// The demo profile's relay bookkeeping. Sinew 1.0.0 has no SQLite store, so the demo host relays the module outboxes
/// itself: it copies each staged row once, records one delivery per recipient, and marks it complete when the
/// recipient handled it. Production uses Sinew's relay, inbox and broker instead.
/// </summary>
public sealed partial class DemoStore
{
    /// <summary>Rows staged in a module outbox after <paramref name="after"/>, in commit order.</summary>
    internal static List<OutboxRow> ReadOutbox(Sql module, long after) => module.Read(session => session.Query("""
        SELECT sequence,message_id,tenant,message_type,COALESCE(ordering_key,''),payload FROM outbox
        WHERE sequence>$p0 ORDER BY sequence LIMIT 24
        """, row => new OutboxRow(row.GetInt64(0), row.GetString(1), row.GetString(2), row.GetString(3),
        row.GetString(4), (byte[])row.GetValue(5)), after));

    /// <summary>The rows a module outbox holds for one request, oldest first.</summary>
    internal static List<OutboxRow> ReadOutbox(Sql module, string tenant, string requestId) => module.Read(session =>
        session.Query("""
            SELECT sequence,message_id,tenant,message_type,COALESCE(ordering_key,''),payload FROM outbox
            WHERE tenant=$p0 AND ordering_key=$p1 ORDER BY sequence
            """, row => new OutboxRow(row.GetInt64(0), row.GetString(1), row.GetString(2), row.GetString(3),
            row.GetString(4), (byte[])row.GetValue(5)), tenant, requestId));

    internal long RelayedThrough(string source) => sql.Read(session =>
        session.Scalar("SELECT MAX(sequence) FROM relay_messages WHERE source=$p0", source) is { } last
            ? Convert.ToInt64(last, System.Globalization.CultureInfo.InvariantCulture) : 0);

    /// <summary>Copies the row once and records a delivery for each recipient, in one transaction.</summary>
    internal void RecordRelayed(string source, OutboxRow row, IReadOnlyList<string> recipients) => sql.Write(session =>
    {
        if (session.Execute("""
            INSERT INTO relay_messages VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7) ON CONFLICT(source,sequence) DO NOTHING
            """, source, row.Sequence, row.MessageId, row.Tenant, row.RequestId, row.MessageType, row.Payload, Now) == 0)
            return 0;
        foreach (var recipient in recipients)
            session.Execute("INSERT INTO relay_deliveries(source,sequence,recipient) VALUES ($p0,$p1,$p2)",
                source, row.Sequence, recipient);
        return recipients.Count;
    });

    internal PendingDelivery? NextDelivery(bool holdTimeline) => sql.Read(session => session.Query("""
        SELECT d.delivery,d.recipient,m.tenant,m.message_type,m.payload
        FROM relay_deliveries d JOIN relay_messages m ON m.source=d.source AND m.sequence=d.sequence
        WHERE d.completed IS NULL AND d.due<=$p0 AND ($p1=0 OR d.recipient<>'timeline')
        ORDER BY d.delivery LIMIT 1
        """, row => new PendingDelivery(row.GetInt64(0), row.GetString(1), row.GetString(2), row.GetString(3),
        (byte[])row.GetValue(4)), Now, holdTimeline).SingleOrDefault());

    internal void CompleteDelivery(long delivery) => sql.Write(session =>
        session.Execute("UPDATE relay_deliveries SET completed=$p1 WHERE delivery=$p0", delivery, Now));

    /// <summary>Holds a failed delivery back, doubling the wait up to half a minute, so later deliveries are not blocked.</summary>
    internal void RetryDelivery(long delivery) => sql.Write(session => session.Execute("""
        UPDATE relay_deliveries SET attempts=attempts+1,
            due=$p1+CASE WHEN attempts>=5 THEN 30 ELSE (1<<attempts) END
        WHERE delivery=$p0
        """, delivery, Now));

    /// <summary>What the relay did with one message: whether it was copied, and each recipient's delivery.</summary>
    internal List<(string Recipient, bool Completed)>? Relayed(string source, long sequence) => sql.Read(session =>
    {
        if (session.Scalar("SELECT 1 FROM relay_messages WHERE source=$p0 AND sequence=$p1", source, sequence) is null)
            return null;
        return session.Query("""
            SELECT recipient,completed FROM relay_deliveries WHERE source=$p0 AND sequence=$p1 ORDER BY recipient
            """, row => (row.GetString(0), !row.IsDBNull(1)), source, sequence);
    });
}
