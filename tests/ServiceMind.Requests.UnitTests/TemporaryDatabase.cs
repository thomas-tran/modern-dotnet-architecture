using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ServiceMind.Requests.UnitTests;

internal sealed record DecisionRow(string Tenant, string RequestId, int Revision, string DecisionId, string Reviewer,
    string OperationId, string DecidedAt);

/// <summary>One staged message: its routing columns, its CloudEvents envelope and its JSON payload.</summary>
internal sealed record OutboxRow(string Tenant, string MessageType, int Version, string Destination,
    string? OrderingKey, JsonElement Envelope, JsonElement Payload);

internal sealed record OutcomeRow(string Operation, string Task, string Reference, bool Attributable, bool Accepted,
    string? Reason, string? ReleaseKey, int Revision);

internal sealed record ReceiptRow(string Reviewer, string RetryKey, string RequestId, string DecisionId,
    string RecordedAt, string ExpiresAt);

/// <summary>
/// A SQLite file in its own temporary folder. The tests read the file directly, through their own unpooled
/// connections, to see exactly what the module committed. Disposing it clears the connection pools, which would
/// otherwise keep the file open on Windows, and deletes the folder.
/// </summary>
internal sealed class TemporaryDatabase : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), $"servicemind-requests-{Guid.NewGuid():N}");

    public string FilePath => Path.Combine(folder, "requests.db");

    public IReadOnlyList<DecisionRow> Decisions(string requestId) => Query("""
        SELECT tenant_id, request_id, review_revision, decision_id, reviewer_id, operation_id, decided_at
        FROM decisions WHERE request_id = $id ORDER BY rowid;
        """, requestId,
        row => new DecisionRow(row.GetString(0), row.GetString(1), row.GetInt32(2), row.GetString(3),
            row.GetString(4), row.GetString(5), row.GetString(6)));

    /// <summary>The messages staged for a case, in staging order. Every Requests message is keyed by its case ID.</summary>
    public IReadOnlyList<OutboxRow> Outbox(string requestId) => Query("""
        SELECT tenant, message_type, contract_version, destination, ordering_key, envelope, payload
        FROM outbox WHERE ordering_key = $id ORDER BY sequence;
        """, requestId,
        row => new OutboxRow(row.GetString(0), row.GetString(1), row.GetInt32(2), row.GetString(3),
            row.IsDBNull(4) ? null : row.GetString(4), Json(row.GetFieldValue<byte[]>(5)),
            Json(row.GetFieldValue<byte[]>(6))));

    public IReadOnlyList<(int Revision, string Service, int Days)> Revisions(string requestId) => Query("""
        SELECT review_revision, service, duration_days FROM revisions WHERE request_id = $id ORDER BY review_revision;
        """, requestId,
        row => (row.GetInt32(0), row.GetString(1), row.GetInt32(2)));

    public IReadOnlyList<(string Tenant, string Requester, string State)> Cases(string requestId) => Query("""
        SELECT tenant_id, requester_id, state FROM cases WHERE request_id = $id ORDER BY tenant_id;
        """, requestId,
        row => (row.GetString(0), row.GetString(1), row.GetString(2)));

    public IReadOnlyList<ReceiptRow> Receipts(string requestId) => Query("""
        SELECT reviewer_id, retry_key, request_id, decision_id, recorded_at, expires_at
        FROM approval_receipts WHERE request_id = $id ORDER BY rowid;
        """, requestId,
        row => new ReceiptRow(row.GetString(0), row.GetString(1), row.GetString(2), row.GetString(3),
            row.GetString(4), row.GetString(5)));

    /// <summary>The provider outcomes Requests recorded for a case, oldest first.</summary>
    public IReadOnlyList<OutcomeRow> Outcomes(string requestId) => Query("""
        SELECT operation_id, task, reference, attributable, accepted, reason, release_key, review_revision
        FROM resource_outcomes WHERE request_id = $id ORDER BY rowid;
        """, requestId,
        row => new OutcomeRow(row.GetString(0), row.GetString(1), row.GetString(2), row.GetBoolean(3),
            row.GetBoolean(4), row.IsDBNull(5) ? null : row.GetString(5), row.IsDBNull(6) ? null : row.GetString(6),
            row.GetInt32(7)));

    /// <summary>The releases Fulfilment confirmed for a case.</summary>
    public IReadOnlyList<(string Operation, string ReleaseKey, string Outcome)> Releases(string requestId) => Query("""
        SELECT operation_id, release_key, outcome FROM resource_releases WHERE request_id = $id ORDER BY rowid;
        """, requestId,
        row => (row.GetString(0), row.GetString(1), row.GetString(2)));

    /// <summary>The wire name and message ID of each message staged for a case, in staging order.</summary>
    public IReadOnlyList<(string MessageType, string MessageId)> MessageIds(string requestId) => Query("""
        SELECT message_type, message_id FROM outbox WHERE ordering_key = $id ORDER BY sequence;
        """, requestId,
        row => (row.GetString(0), row.GetString(1)));

    /// <summary>Records training evidence for a case revision directly, valid until <paramref name="expiresAt"/>.</summary>
    public void RecordEvidence(string requestId, int revision, string subject, DateTimeOffset acceptedAt,
        DateTimeOffset expiresAt) =>
        Execute($"""
            INSERT INTO evidence_receipts (tenant_id, request_id, review_revision, subject_id, source, accepted_at,
                expires_at)
            VALUES ('inventory', '{requestId}', {revision}, '{subject}', 'test',
                '{Persistence.Sqlite.SqliteRequestsStore.Stamp(acceptedAt)}',
                '{Persistence.Sqlite.SqliteRequestsStore.Stamp(expiresAt)}');
            """);

    /// <summary>Runs test-only SQL, such as a trigger that makes one write fail.</summary>
    public void Execute(string sql)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }

    private static JsonElement Json(byte[] utf8)
    {
        using var document = JsonDocument.Parse(utf8);
        return document.RootElement.Clone();
    }

    private List<T> Query<T>(string sql, string requestId, Func<SqliteDataReader, T> read)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("$id", requestId);
        using var reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read())
            rows.Add(read(reader));
        return rows;
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = FilePath, Mode = SqliteOpenMode.ReadWrite, Pooling = false
        }.ToString());
        connection.Open();
        return connection;
    }
}
