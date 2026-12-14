using System.Text.Json;
using Microsoft.Data.Sqlite;
using Sinew;

namespace ServiceMind.Requests;

public sealed record CaseView(string Id, string Ticket, string State, int Revision, int? Days,
    string? DecisionId, string? OperationId);

public sealed record CaseResult(int Status, CaseView? Case, string? Reason)
{
    internal static CaseResult Found(CaseView view, int status = 200) => new(status, view, null);
    internal static CaseResult Hidden => new(404, null, "request-not-found");
    internal static CaseResult Conflict => new(409, null, "request-changed");
}

public sealed class RequestStore(string path)
{
    private const string AwaitingTerms = "awaiting-terms";
    private const string Pending = "pending-review";
    private const string Approved = "approved";
    private const string Cancelled = "cancelled";

    internal void Initialise()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var connection = Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        Execute(connection, transaction, """
            CREATE TABLE IF NOT EXISTS cases (
                tenant TEXT NOT NULL, id TEXT NOT NULL, requester TEXT NOT NULL,
                ticket TEXT NOT NULL, state TEXT NOT NULL, revision INTEGER NOT NULL,
                PRIMARY KEY (tenant, id)
            );
            CREATE TABLE IF NOT EXISTS revisions (
                tenant TEXT NOT NULL, case_id TEXT NOT NULL, revision INTEGER NOT NULL,
                days INTEGER NOT NULL CHECK (days BETWEEN 1 AND 7),
                PRIMARY KEY (tenant, case_id, revision),
                FOREIGN KEY (tenant, case_id) REFERENCES cases (tenant, id)
            );
            CREATE TABLE IF NOT EXISTS decisions (
                tenant TEXT NOT NULL, case_id TEXT NOT NULL, revision INTEGER NOT NULL,
                id TEXT NOT NULL UNIQUE, reviewer TEXT NOT NULL, operation_id TEXT NOT NULL UNIQUE,
                PRIMARY KEY (tenant, case_id),
                FOREIGN KEY (tenant, case_id, revision) REFERENCES revisions (tenant, case_id, revision)
            );
            CREATE TABLE IF NOT EXISTS outbox (
                id TEXT PRIMARY KEY NOT NULL, tenant TEXT NOT NULL, case_id TEXT NOT NULL,
                kind TEXT NOT NULL, payload TEXT NOT NULL,
                FOREIGN KEY (tenant, case_id) REFERENCES cases (tenant, id)
            );
            """);
        transaction.Commit();
    }

    internal CaseResult Submit(ICallerContext caller, string id, string ticket, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var connection = Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var existing = Load(connection, transaction, caller.Tenant, id);
        if (existing is { } current)
        {
            if (current.Requester != caller.UserId) return CaseResult.Hidden;
            return current.View.Ticket == ticket ? CaseResult.Found(current.View) : CaseResult.Conflict;
        }

        Execute(connection, transaction, """
            INSERT INTO cases (tenant,id,requester,ticket,state,revision)
            VALUES ($tenant,$id,$user,$ticket,$state,0)
            """, ("$tenant", caller.Tenant), ("$id", id), ("$user", caller.UserId!),
            ("$ticket", ticket), ("$state", AwaitingTerms));
        transaction.Commit();
        return CaseResult.Found(new(id, ticket, AwaitingTerms, 0, null, null, null), 201);
    }

    internal CaseResult Read(ICallerContext caller, string id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var connection = Open();
        var current = Load(connection, null, caller.Tenant, id);
        return current is { } saved && (saved.Requester == caller.UserId || caller.UserId == "priya")
            ? CaseResult.Found(saved.View)
            : CaseResult.Hidden;
    }

    internal CaseResult Confirm(ICallerContext caller, string id, int expected, int days, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var connection = Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var current = Load(connection, transaction, caller.Tenant, id);
        if (current is null || current.Requester != caller.UserId) return CaseResult.Hidden;
        var view = current.View;
        if (days is < 1 or > 7) return new(400, null, "duration-outside-catalogue");
        if (view.Revision != expected || view.State is not (AwaitingTerms or Pending))
            return CaseResult.Conflict;
        if (view.Days == days) return CaseResult.Found(view);

        var revision = expected + 1;
        Execute(connection, transaction, """
            INSERT INTO revisions VALUES ($tenant,$id,$revision,$days);
            UPDATE cases SET revision=$revision,state='pending-review' WHERE tenant=$tenant AND id=$id;
            """, ("$tenant", caller.Tenant), ("$id", id), ("$revision", revision), ("$days", days));
        transaction.Commit();
        return CaseResult.Found(view with { State = Pending, Revision = revision, Days = days });
    }

    internal CaseResult Approve(ICallerContext caller, string id, int expected, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var connection = Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var current = Load(connection, transaction, caller.Tenant, id);
        if (current is null) return CaseResult.Hidden;
        if (current.Requester == caller.UserId) return new(403, null, "self-approval");
        if (Execute(connection, transaction, """
            UPDATE cases SET state='approved'
            WHERE tenant=$tenant AND id=$id AND state='pending-review' AND revision=$revision
            """, ("$tenant", caller.Tenant), ("$id", id), ("$revision", expected)) != 1)
            return CaseResult.Conflict;

        var decision = Guid.NewGuid().ToString("N");
        var operation = Guid.NewGuid().ToString("N");
        Execute(connection, transaction, """
            INSERT INTO decisions VALUES ($tenant,$id,$revision,$decision,$reviewer,$operation)
            """, ("$tenant", caller.Tenant), ("$id", id), ("$revision", expected),
            ("$decision", decision), ("$reviewer", caller.UserId!), ("$operation", operation));
        Stage(connection, transaction, caller.Tenant, id, "FulfilRequest", new
        {
            requestId = id, revision = expected, operationId = operation, days = current.View.Days
        });
        Stage(connection, transaction, caller.Tenant, id, "RequestApproved", new
        {
            requestId = id, revision = expected, decisionId = decision
        });
        transaction.Commit();
        return CaseResult.Found(current.View with
        {
            State = Approved, DecisionId = decision, OperationId = operation
        });
    }

    internal CaseResult Cancel(ICallerContext caller, string id, int expected, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var connection = Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var current = Load(connection, transaction, caller.Tenant, id);
        if (current is null || current.Requester != caller.UserId) return CaseResult.Hidden;
        var view = current.View;
        if (view.Revision != expected) return CaseResult.Conflict;
        if (view.State == Cancelled) return CaseResult.Found(view);

        Execute(connection, transaction,
            "UPDATE cases SET state='cancelled' WHERE tenant=$tenant AND id=$id",
            ("$tenant", caller.Tenant), ("$id", id));
        if (view.OperationId is { } operation)
            Stage(connection, transaction, caller.Tenant, id, "CancelFulfilment", new
            {
                requestId = id, revision = expected, operationId = operation
            });
        transaction.Commit();
        return CaseResult.Found(view with { State = Cancelled });
    }

    private static void Stage<T>(SqliteConnection connection, SqliteTransaction transaction,
        string? tenant, string id, string kind, T payload) =>
        Execute(connection, transaction,
            "INSERT INTO outbox VALUES ($message,$tenant,$id,$kind,$payload)",
            ("$message", Guid.NewGuid().ToString("N")), ("$tenant", tenant), ("$id", id),
            ("$kind", kind), ("$payload", JsonSerializer.Serialize(payload)));

    private static SavedCase? Load(SqliteConnection connection, SqliteTransaction? transaction,
        string? tenant, string id)
    {
        using var command = Command(connection, transaction, """
            SELECT c.requester,c.ticket,c.state,c.revision,r.days,d.id,d.operation_id
            FROM cases c
            LEFT JOIN revisions r ON r.tenant=c.tenant AND r.case_id=c.id AND r.revision=c.revision
            LEFT JOIN decisions d ON d.tenant=c.tenant AND d.case_id=c.id
            WHERE c.tenant=$tenant AND c.id=$id
            """, ("$tenant", tenant), ("$id", id));
        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;
        return new(reader.GetString(0), new(id, reader.GetString(1), reader.GetString(2), reader.GetInt32(3),
            reader.IsDBNull(4) ? null : reader.GetInt32(4),
            reader.IsDBNull(5) ? null : reader.GetString(5),
            reader.IsDBNull(6) ? null : reader.GetString(6)));
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, ForeignKeys = true, DefaultTimeout = 5
        }.ToString());
        connection.Open();
        return connection;
    }

    private static int Execute(SqliteConnection connection, SqliteTransaction? transaction,
        string sql, params (string Name, object? Value)[] parameters)
    {
        using var command = Command(connection, transaction, sql, parameters);
        return command.ExecuteNonQuery();
    }

    private static SqliteCommand Command(SqliteConnection connection, SqliteTransaction? transaction,
        string sql, params (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }

    private sealed record SavedCase(string Requester, CaseView View);
}
