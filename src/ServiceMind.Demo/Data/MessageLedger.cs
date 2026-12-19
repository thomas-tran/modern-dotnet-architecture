using Npgsql;

namespace ServiceMind.Demo;

/// <summary>One line of the operator's message ledger: a staged message, its kind, and one recipient's delivery.</summary>
internal sealed record LedgerEntry(string Id, string Kind, bool Relayed, string? Recipient, bool Completed);

/// <summary>The messages the modules staged for one request and what became of them.</summary>
internal interface IMessageLedger
{
    IReadOnlyList<LedgerEntry> Read(string tenant, string requestId);
}

/// <summary>The demo profile: both module outbox files, joined with the local relay's bookkeeping.</summary>
internal sealed class LocalMessageLedger(DemoStore relay, IReadOnlyList<(string Source, Sql Outbox)> sources) : IMessageLedger
{
    public IReadOnlyList<LedgerEntry> Read(string tenant, string requestId)
    {
        var entries = new List<LedgerEntry>();
        foreach (var (source, outbox) in sources)
            foreach (var row in DemoStore.ReadOutbox(outbox, tenant, requestId))
            {
                var kind = MessageRoutes.Kind(row.MessageType);
                var deliveries = relay.Relayed(source, row.Sequence);
                if (deliveries is not { Count: > 0 })
                    entries.Add(new(row.MessageId, kind, deliveries is not null, null, false));
                else
                    entries.AddRange(deliveries.Select(item =>
                        new LedgerEntry(row.MessageId, kind, true, item.Recipient, item.Completed)));
            }
        return entries;
    }
}

/// <summary>
/// Integration and production: Sinew's PostgreSQL outbox, where status 1 means the relay sent the row, and its inbox,
/// which has one record for each consumer that handled the message.
/// </summary>
internal sealed class SinewMessageLedger(NpgsqlDataSource database) : IMessageLedger
{
    private readonly Sql sql = new(database);

    public IReadOnlyList<LedgerEntry> Read(string tenant, string requestId) => sql.Read(session => session.Query("""
        SELECT o.message_id,o.message_type,o.status,i.consumer
        FROM servicemind_messages.outbox o
        LEFT JOIN servicemind_messages.inbox i ON i.tenant=o.tenant AND i.message_id=o.message_id
        WHERE o.tenant=$p0 AND o.ordering_key=$p1
        ORDER BY o.sequence NULLS LAST,o.due_at,i.consumer
        """, row => new LedgerEntry(row.GetString(0), MessageRoutes.Kind(row.GetString(1)),
        row.GetInt16(2) == 1, row.IsDBNull(3) ? null : row.GetString(3), !row.IsDBNull(3)), tenant, requestId));
}
