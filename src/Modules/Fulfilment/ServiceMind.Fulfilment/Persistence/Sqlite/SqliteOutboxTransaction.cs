using Microsoft.Data.Sqlite;
using Sinew.Messaging;

namespace ServiceMind.Fulfilment.Persistence.Sqlite;

/// <summary>
/// Sinew 1.0.0 ships no SQLite message store, so this adapter gives Sinew's <see cref="MessageStager"/> a transaction
/// view over the SQLite connection and transaction that already hold the task change. Staging is one more INSERT in
/// that transaction: the row commits or rolls back with the task change. Like a joined PostgreSQL transaction, committing
/// or disposing this view does nothing; the unit of work owns the transaction.
/// </summary>
internal sealed class SqliteOutboxTransaction(SqliteConnection connection, SqliteTransaction transaction)
    : IStoreTransaction
{
    public async ValueTask StageAsync(OutboxMessage message, CancellationToken ct) =>
        await SqliteFulfilmentStore.Execute(connection, transaction, """
            INSERT INTO outbox (message_id, tenant, message_type, contract_version, destination, topic,
                ordering_key, shard, envelope, payload, payload_hash, due_at)
            VALUES ($id, $tenant, $type, $version, $destination, $topic, $key, $shard, $envelope, $payload,
                $hash, $due);
            """, ct, ("$id", message.MessageId), ("$tenant", message.Tenant ?? string.Empty),
            ("$type", message.MessageType), ("$version", message.ContractVersion),
            ("$destination", message.Destination), ("$topic", message.Topic), ("$key", message.OrderingKey),
            ("$shard", message.Shard), ("$envelope", message.Envelope.ToArray()),
            ("$payload", message.Payload.ToArray()), ("$hash", message.PayloadHash.ToArray()),
            ("$due", SqliteFulfilmentStore.Stamp(message.DueAt)));

    public async ValueTask<bool> CancelStagedAsync(string messageId, string? tenant, CancellationToken ct) =>
        await SqliteFulfilmentStore.Execute(connection, transaction,
            "DELETE FROM outbox WHERE message_id = $id AND tenant = $tenant;",
            ct, ("$id", messageId), ("$tenant", tenant ?? string.Empty)) == 1;

    // The worker only stages here. Inbox and saga state belong to consumers, which this file never hosts.
    public ValueTask<InboxOutcome> RecordInboxAsync(InboxEntry entry, CancellationToken ct) =>
        throw new NotSupportedException(StagingOnly);

    public ValueTask<SagaRecord?> LoadSagaAsync(SagaKey key, CancellationToken ct) =>
        throw new NotSupportedException(StagingOnly);

    public ValueTask InsertSagaAsync(SagaRecord record, CancellationToken ct) =>
        throw new NotSupportedException(StagingOnly);

    public ValueTask UpdateSagaAsync(SagaRecord record, int expectedVersion, CancellationToken ct) =>
        throw new NotSupportedException(StagingOnly);

    public ValueTask CommitAsync(CancellationToken ct) => ValueTask.CompletedTask;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private const string StagingOnly = "The Fulfilment SQLite outbox only stages messages.";
}
