using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ServiceMind.Requests.UnitTests;

internal sealed record DecisionRow(string Tenant, string RequestId, int Revision, string DecisionId, string Reviewer,
    string OperationId, string DecidedAt);

/// <summary>One staged message: its routing columns, its CloudEvents envelope and its JSON payload.</summary>
internal sealed record OutboxRow(string Tenant, string MessageType, int Version, string Destination,
    string? OrderingKey, JsonElement Envelope, JsonElement Payload);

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
