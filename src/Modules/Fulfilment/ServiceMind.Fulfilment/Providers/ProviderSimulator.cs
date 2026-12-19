using Microsoft.Data.Sqlite;
using ServiceMind.Fulfilment.Domain;

namespace ServiceMind.Fulfilment;

/// <summary>One effect the simulator holds, for an operator's ledger.</summary>
public sealed record SimulatedEffect(string Operation, string Kind, string Reference, bool Attributable, bool Released,
    string? ReleaseKey);

/// <summary>
/// The demonstration provider: a SQLite file standing in for the external systems. It keys every effect by operation,
/// reuses Maya's existing repository access and, when the terms say so, her existing database, and releases only the
/// exact resource an operation created.
/// </summary>
public sealed class ProviderSimulator(string file) : IResourceProvider
{
    Task<ProviderResult?> IResourceProvider.Find(TaskWork work, CancellationToken ct) =>
        Task.FromResult(Read(connection => Find(connection, null, work.Task.Operation)));

    Task<ProviderResult> IResourceProvider.Apply(TaskWork work, CancellationToken ct) => Task.FromResult(Write(
        (connection, transaction) =>
        {
            var prior = Find(connection, transaction, work.Task.Operation);
            if (prior is not null) return prior;

            var existing = (work.Request.Requester, work.Task.Kind, work.Request.ReuseDatabase) switch
            {
                ("maya", "repository", _) => "inventory-contributor-maya",
                ("maya", "database", true) => "inventory-development-db-R42",
                _ => null
            };
            var attributable = existing is null && work.Task.Kind != "training";
            var reference = existing ?? $"{work.Task.Kind}-{Guid.NewGuid():N}";
            Execute(connection, transaction, """
                INSERT INTO effects (operation, tenant, request, kind, reference, attributable, released, release_key)
                VALUES ($operation, $tenant, $request, $kind, $reference, $attributable, 0, NULL);
                """, ("$operation", work.Task.Operation), ("$tenant", work.Request.Tenant),
                ("$request", work.Request.Id), ("$kind", work.Task.Kind), ("$reference", reference),
                ("$attributable", attributable));
            return new ProviderResult(work.Task.Operation, reference, attributable, Released: false);
        }));

    Task IResourceProvider.Release(TaskWork work, CancellationToken ct) => Task.FromResult(Write(
        (connection, transaction) =>
        {
            var changed = Execute(connection, transaction, """
                UPDATE effects SET released = 1, release_key = $key
                WHERE operation = $operation AND reference = $reference AND attributable = 1
                AND (released = 0 OR release_key = $key);
                """, ("$operation", work.Task.Operation), ("$reference", work.Task.Reference),
                ("$key", TaskRules.ReleaseKey(work.Task.Operation)));
            return changed == 1 ? changed
                : throw new InvalidDataException("Release must match the original provider operation and exact resource.");
        }));

    /// <summary>Creates the effects table if needed.</summary>
    public void Initialise()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        Write((connection, transaction) => Execute(connection, transaction, """
            CREATE TABLE IF NOT EXISTS effects (
                operation    TEXT    PRIMARY KEY NOT NULL,
                tenant       TEXT    NOT NULL,
                request      TEXT    NOT NULL,
                kind         TEXT    NOT NULL,
                reference    TEXT    NOT NULL,
                attributable INTEGER NOT NULL,
                released     INTEGER NOT NULL,
                release_key  TEXT    UNIQUE
            );
            """));
    }

    /// <summary>The effects held for one request, in the order they were created.</summary>
    public IReadOnlyList<SimulatedEffect> ListEffects(string tenant, string requestId) => Read(connection =>
    {
        using var command = Command(connection, null, """
            SELECT operation, kind, reference, attributable, released, release_key
            FROM effects WHERE tenant = $tenant AND request = $request ORDER BY rowid;
            """, ("$tenant", tenant), ("$request", requestId));
        using var row = command.ExecuteReader();
        var effects = new List<SimulatedEffect>();
        while (row.Read())
            effects.Add(new SimulatedEffect(row.GetString(0), row.GetString(1), row.GetString(2), row.GetInt32(3) != 0,
                row.GetInt32(4) != 0, row.IsDBNull(5) ? null : row.GetString(5)));
        return effects;
    });

    private static ProviderResult? Find(SqliteConnection connection, SqliteTransaction? transaction, string operation)
    {
        using var command = Command(connection, transaction,
            "SELECT reference, attributable, released FROM effects WHERE operation = $operation;",
            ("$operation", operation));
        using var row = command.ExecuteReader();
        return row.Read()
            ? new ProviderResult(operation, row.GetString(0), row.GetInt32(1) != 0, row.GetInt32(2) != 0)
            : null;
    }

    private T Read<T>(Func<SqliteConnection, T> read)
    {
        using var connection = Open();
        return read(connection);
    }

    private T Write<T>(Func<SqliteConnection, SqliteTransaction, T> write)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var result = write(connection, transaction);
        transaction.Commit();
        return result;
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = file, DefaultTimeout = 5
        }.ToString());
        connection.Open();
        return connection;
    }

    private static int Execute(SqliteConnection connection, SqliteTransaction? transaction, string sql,
        params (string Name, object? Value)[] parameters)
    {
        using var command = Command(connection, transaction, sql, parameters);
        return command.ExecuteNonQuery();
    }

    private static SqliteCommand Command(SqliteConnection connection, SqliteTransaction? transaction, string sql,
        params (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }
}
