using Microsoft.Data.Sqlite;
using Npgsql;

namespace ServiceMind.Requests.IntegrationTests;

/// <summary>One storage engine under test: how to configure the module and how to read back what committed.</summary>
public abstract class Engine : IAsyncDisposable
{
    internal abstract void Configure(RequestsOptions options);

    /// <summary>The case's state, decision count, receipt count and staged message types in staging order.</summary>
    internal abstract Task<Committed> ReadAsync(string id, CancellationToken ct);

    /// <summary>Makes every receipt insert fail: the last write of an approval, after both messages are staged.</summary>
    internal abstract Task FailReceiptsAsync(CancellationToken ct);

    /// <summary>Makes staging of one message type fail.</summary>
    internal abstract Task FailStagingAsync(string messageType, CancellationToken ct);

    public abstract ValueTask DisposeAsync();
}

internal sealed record Committed(string State, int Revision, int Decisions, int Receipts, IReadOnlyList<string> Outbox);

/// <summary>A SQLite file in its own temporary folder. Runs without Docker.</summary>
public sealed class SqliteEngine : Engine
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), $"servicemind-requests-it-{Guid.NewGuid():N}");

    private string FilePath => Path.Combine(folder, "requests.db");

    internal override void Configure(RequestsOptions options) => options.UseSqlite(FilePath);

    internal override async Task<Committed> ReadAsync(string id, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        var (state, revision) = await CaseAsync(connection, id, ct);
        return new Committed(state, revision,
            await CountAsync(connection, "SELECT count(*) FROM decisions WHERE request_id = $id;", id, ct),
            await CountAsync(connection, "SELECT count(*) FROM approval_receipts WHERE request_id = $id;", id, ct),
            await TypesAsync(connection, id, ct));
    }

    internal override Task FailReceiptsAsync(CancellationToken ct) => ExecuteAsync("""
        CREATE TRIGGER fail_receipt BEFORE INSERT ON approval_receipts
        BEGIN SELECT RAISE(ABORT, 'receipt store unavailable'); END;
        """, ct);

    internal override Task FailStagingAsync(string messageType, CancellationToken ct) => ExecuteAsync($"""
        CREATE TRIGGER fail_staging BEFORE INSERT ON outbox WHEN NEW.message_type = '{messageType}'
        BEGIN SELECT RAISE(ABORT, 'outbox unavailable'); END;
        """, ct);

    public override ValueTask DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
        return ValueTask.CompletedTask;
    }

    private async Task ExecuteAsync(string sql, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var command = new SqliteCommand(sql, connection);
        await command.ExecuteNonQueryAsync(ct);
    }

    private async Task<SqliteConnection> OpenAsync(CancellationToken ct)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = FilePath, Mode = SqliteOpenMode.ReadWrite, Pooling = false
        }.ToString());
        await connection.OpenAsync(ct);
        return connection;
    }

    private static async Task<(string, int)> CaseAsync(SqliteConnection connection, string id, CancellationToken ct)
    {
        await using var command = new SqliteCommand(
            "SELECT state, review_revision FROM cases WHERE request_id = $id;", connection);
        command.Parameters.AddWithValue("$id", id);
        await using var reader = await command.ExecuteReaderAsync(ct);
        Assert.True(await reader.ReadAsync(ct), $"Case {id} was not saved.");
        return (reader.GetString(0), reader.GetInt32(1));
    }

    private static async Task<int> CountAsync(SqliteConnection connection, string sql, string id, CancellationToken ct)
    {
        await using var command = new SqliteCommand(sql, connection);
        command.Parameters.AddWithValue("$id", id);
        return Convert.ToInt32(await command.ExecuteScalarAsync(ct), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static async Task<IReadOnlyList<string>> TypesAsync(SqliteConnection connection, string id,
        CancellationToken ct)
    {
        await using var command = new SqliteCommand(
            "SELECT message_type FROM outbox WHERE ordering_key = $id ORDER BY sequence;", connection);
        command.Parameters.AddWithValue("$id", id);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var types = new List<string>();
        while (await reader.ReadAsync(ct))
            types.Add(reader.GetString(0));
        return types;
    }
}

/// <summary>A fresh database in the shared PostgreSQL container. Staged rows land in Sinew's own outbox table.</summary>
public sealed class PostgreSqlEngine(string connectionString) : Engine
{
    private readonly NpgsqlDataSource dataSource = NpgsqlDataSource.Create(connectionString);

    internal override void Configure(RequestsOptions options) => options.UsePostgreSql(dataSource);

    internal override async Task<Committed> ReadAsync(string id, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand("""
            SELECT c.state, c.review_revision,
                (SELECT count(*) FROM requests.decisions d WHERE d.request_id = c.request_id),
                (SELECT count(*) FROM requests.approval_receipts r WHERE r.request_id = c.request_id),
                ARRAY(SELECT o.message_type FROM sinew.outbox o WHERE o.ordering_key = c.request_id
                      ORDER BY o.sequence)
            FROM requests.cases c WHERE c.request_id = @id;
            """, connection);
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync(ct);
        Assert.True(await reader.ReadAsync(ct), $"Case {id} was not saved.");
        return new Committed(reader.GetString(0), reader.GetInt32(1), (int)reader.GetInt64(2), (int)reader.GetInt64(3),
            reader.GetFieldValue<string[]>(4));
    }

    internal override Task FailReceiptsAsync(CancellationToken ct) => ExecuteAsync("""
        CREATE FUNCTION requests.fail_write() RETURNS trigger LANGUAGE plpgsql
        AS $$ BEGIN RAISE EXCEPTION 'store unavailable'; END $$;
        CREATE TRIGGER fail_receipt BEFORE INSERT ON requests.approval_receipts
        FOR EACH ROW EXECUTE FUNCTION requests.fail_write();
        """, ct);

    internal override Task FailStagingAsync(string messageType, CancellationToken ct) => ExecuteAsync($"""
        CREATE FUNCTION requests.fail_write() RETURNS trigger LANGUAGE plpgsql
        AS $$ BEGIN RAISE EXCEPTION 'outbox unavailable'; END $$;
        CREATE TRIGGER fail_staging BEFORE INSERT ON sinew.outbox
        FOR EACH ROW WHEN (NEW.message_type = '{messageType}') EXECUTE FUNCTION requests.fail_write();
        """, ct);

    /// <summary>Runs a query against the test database, for engine-specific assertions.</summary>
    internal async Task<T> ScalarAsync<T>(string sql, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync(ct))!;
    }

    public override async ValueTask DisposeAsync() => await dataSource.DisposeAsync();

    private async Task ExecuteAsync(string sql, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(ct);
    }
}
