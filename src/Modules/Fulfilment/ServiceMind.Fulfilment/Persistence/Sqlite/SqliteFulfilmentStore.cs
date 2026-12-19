using System.Globalization;
using Microsoft.Data.Sqlite;
using ServiceMind.Fulfilment.Contracts;
using ServiceMind.Fulfilment.Domain;
using Sinew.Messaging;

namespace ServiceMind.Fulfilment.Persistence.Sqlite;

/// <summary>
/// The demonstration adapter: one SQLite file for jobs, tasks, task activity and staged resource outcomes. Every write
/// runs in a BEGIN IMMEDIATE transaction, so SQLite serialises writers; leases still guard every task write, so a second
/// worker could not overwrite a task it does not hold. SQLite has no Sinew inbox here: the instructions are idempotent by
/// key instead.
/// </summary>
internal sealed class SqliteFulfilmentStore(string path, FulfilmentOptions options, FulfilmentOutbox outbox)
    : IFulfilmentStore
{
    /// <summary>Raised whenever the table layout changes. A file with another layout is refused, not migrated.</summary>
    public const int SchemaVersion = 2;

    private const string TaskColumns = """
        tenant_id, request_id, kind, operation_id, state, reference, attributable, detail, needs_training, attempts,
        next_attempt_at, expires_at
        """;

    private const string JobColumns = """
        tenant_id, request_id, allocation, revision, requester, contractor, reuse_database, days, accepted_at,
        cancelled_at
        """;

    public async ValueTask InitialiseAsync(CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        await using var connection = await OpenAsync(ct);
        await using var transaction = connection.BeginTransaction(deferred: false);
        var version = Convert.ToInt32(await Scalar(connection, transaction, "PRAGMA user_version;", ct),
            CultureInfo.InvariantCulture);
        var hasJobs = await Scalar(connection, transaction,
            "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'jobs';", ct) is not null;
        if (version != SchemaVersion && (version != 0 || hasJobs))
            throw new InvalidOperationException(
                $"The SQLite file '{path}' was created by another version of the Fulfilment module. Choose a new file.");
        await Execute(connection, transaction, Schema, ct);
        await transaction.CommitAsync(ct);
    }

    public async ValueTask<(JobRecord? Job, IReadOnlyList<TaskRecord> Tasks)> ReadJobAsync(string tenant,
        string requestId, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        var job = await FindJob(connection, null, tenant, requestId, ct);
        return job is null ? (null, []) : (job, await Tasks(connection, null, tenant, requestId, ct));
    }

    public async ValueTask<bool> AcceptAsync(JobRecord job, IReadOnlyList<TaskRecord> tasks,
        IStoreTransaction? delivery, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var transaction = connection.BeginTransaction(deferred: false);
        var existing = await FindJob(connection, transaction, job.Tenant, job.RequestId, ct);
        if (existing?.AcceptedAt is not null)
            return false;

        if (existing is null)
            await Execute(connection, transaction, $"""
                INSERT INTO jobs ({JobColumns})
                VALUES ($tenant, $request, $allocation, $revision, $requester, $contractor, $reuse, $days, $accepted, NULL);
                """, ct, JobParameters(job));
        else
            await Execute(connection, transaction, """
                UPDATE jobs SET requester = $requester, contractor = $contractor, reuse_database = $reuse,
                    days = $days, accepted_at = $accepted
                WHERE tenant_id = $tenant AND request_id = $request AND accepted_at IS NULL;
                """, ct, JobParameters(job));

        // A cancel instruction that overtook this one leaves the tasks cancelled from the start.
        var cancelled = existing?.CancelledAt is not null;
        foreach (var task in tasks)
            await Execute(connection, transaction, $"""
                INSERT INTO tasks ({TaskColumns}, position)
                VALUES ($tenant, $request, $kind, $operation, $state, NULL, 0, $detail, $training, 0, $next, NULL,
                    $position);
                """, ct, ("$tenant", task.Tenant), ("$request", task.RequestId), ("$kind", task.Kind),
                ("$operation", task.Operation), ("$state", cancelled ? TaskStates.Cancelled : task.State),
                ("$detail", cancelled ? "The request was cancelled before this task started." : task.Detail),
                ("$training", task.NeedsTraining), ("$next", Stamp(task.NextAttemptAt)),
                ("$position", TaskRules.Order(task.Kind)));
        await transaction.CommitAsync(ct);
        return true;
    }

    public async ValueTask<bool> CancelAsync(JobRecord tombstone, IStoreTransaction? delivery, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var transaction = connection.BeginTransaction(deferred: false);
        var job = await FindJob(connection, transaction, tombstone.Tenant, tombstone.RequestId, ct);
        if (job?.CancelledAt is not null)
            return false;

        if (job is null)
        {
            await Execute(connection, transaction, $"""
                INSERT INTO jobs ({JobColumns})
                VALUES ($tenant, $request, $allocation, $revision, $requester, $contractor, $reuse, $days, NULL,
                    $cancelled);
                """, ct, [.. JobParameters(tombstone), ("$cancelled", Stamp(tombstone.CancelledAt!.Value))]);
        }
        else
        {
            await Execute(connection, transaction,
                "UPDATE jobs SET cancelled_at = $cancelled WHERE tenant_id = $tenant AND request_id = $request;", ct,
                ("$cancelled", Stamp(tombstone.CancelledAt!.Value)), ("$tenant", job.Tenant),
                ("$request", job.RequestId));
            foreach (var task in await Tasks(connection, transaction, job.Tenant, job.RequestId, ct))
            {
                if (TaskRules.OnCancel(task.State, task.Kind, task.Attributable) is not { } next)
                    continue;
                await Execute(connection, transaction, """
                    UPDATE tasks SET state = $state, detail = $detail, next_attempt_at = $now
                    WHERE operation_id = $operation;
                    """, ct, ("$state", next), ("$detail", CancelDetail(next)),
                    ("$now", Stamp(tombstone.CancelledAt!.Value)), ("$operation", task.Operation));
            }
        }

        await transaction.CommitAsync(ct);
        return true;
    }

    public async ValueTask<ReleaseVerdict> ReleaseAsync(ReleaseRequest release, DateTimeOffset now,
        IStoreTransaction? delivery, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var transaction = connection.BeginTransaction(deferred: false);
        var found = await QueryTasks(connection, transaction, "WHERE tenant_id = $tenant AND operation_id = $operation",
            ct, ("$tenant", release.Tenant), ("$operation", release.Operation));
        var verdict = TaskRules.OnRelease(found.Count == 0 ? null : found[0], release.RequestId, release.Reference,
            release.ReleaseKey);
        if (verdict == ReleaseVerdict.Release)
            await Execute(connection, transaction, """
                UPDATE tasks SET state = 'release-pending', detail = $detail, next_attempt_at = $now, expires_at = NULL
                WHERE operation_id = $operation AND state = 'ready';
                """, ct, ("$detail", ReleaseDetail), ("$now", Stamp(now)), ("$operation", release.Operation));
        await transaction.CommitAsync(ct);
        return verdict;
    }

    public async ValueTask<IReadOnlyList<FulfilmentActivity>> ReadActivityAsync(string tenant, string requestId,
        CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var command = Command(connection, null, """
            SELECT activity, kind, operation_id, detail, occurred_at FROM task_activity
            WHERE tenant_id = $tenant AND request_id = $request
            ORDER BY sequence DESC LIMIT 40;
            """, ("$tenant", tenant), ("$request", requestId));
        await using var row = await command.ExecuteReaderAsync(ct);
        var activities = new List<FulfilmentActivity>();
        while (await row.ReadAsync(ct))
            activities.Add(new FulfilmentActivity(row.GetString(0), row.GetString(1), row.GetString(2), row.GetString(3),
                Instant(row.GetString(4))));
        return activities;
    }

    public async ValueTask<TaskLease?> TryLeaseAsync(string owner, DateTimeOffset now, DateTimeOffset until,
        CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var transaction = connection.BeginTransaction(deferred: false);
        var operation = (string?)await Scalar(connection, transaction, """
            SELECT t.operation_id FROM tasks t
            JOIN jobs j ON j.tenant_id = t.tenant_id AND j.request_id = t.request_id
            WHERE t.state IN ('queued', 'waiting-training', 'running', 'uncertain', 'release-pending')
              AND t.next_attempt_at <= $now
              AND (t.leased_until IS NULL OR t.leased_until <= $now)
            ORDER BY CASE t.state WHEN 'release-pending' THEN 0 WHEN 'uncertain' THEN 1 WHEN 'running' THEN 1 ELSE 2 END,
                j.accepted_at, j.request_id, t.position
            LIMIT 1;
            """, ct, ("$now", Stamp(now)));
        if (operation is null)
            return null;

        await Execute(connection, transaction, """
            UPDATE tasks SET lease_owner = $owner, leased_until = $until WHERE operation_id = $operation;
            """, ct, ("$owner", owner), ("$until", Stamp(until)), ("$operation", operation));
        var lease = await Lease(connection, transaction, operation, owner, until, ct);
        await transaction.CommitAsync(ct);
        return lease;
    }

    public async ValueTask<TaskLease?> BeginAttemptAsync(TaskLease lease, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var transaction = connection.BeginTransaction(deferred: false);
        var changed = await Execute(connection, transaction, """
            UPDATE tasks SET attempts = attempts + 1,
                state = CASE WHEN state IN ('queued', 'waiting-training') THEN 'running' ELSE state END,
                detail = CASE WHEN state IN ('queued', 'waiting-training') THEN NULL ELSE detail END
            WHERE operation_id = $operation AND lease_owner = $owner
              AND state IN ('queued', 'waiting-training', 'running', 'uncertain', 'release-pending');
            """, ct, ("$operation", lease.Task.Operation), ("$owner", lease.Owner));
        var current = changed == 1
            ? await Lease(connection, transaction, lease.Task.Operation, lease.Owner, lease.Until, ct)
            : null;
        await transaction.CommitAsync(ct);
        return current;
    }

    public async ValueTask<bool> CompleteAsync(TaskLease lease, TaskOutcome outcome, DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var transaction = connection.BeginTransaction(deferred: false);
        var current = await Lease(connection, transaction, lease.Task.Operation, lease.Owner, lease.Until, ct);
        if (current is null)
            return false;

        var change = TaskSettlement.Settle(current.Job, current.Task, outcome, now, options);
        if (change is null)
        {
            await Execute(connection, transaction, """
                UPDATE tasks SET lease_owner = NULL, leased_until = NULL WHERE operation_id = $operation;
                """, ct, ("$operation", lease.Task.Operation));
        }
        else
        {
            await Execute(connection, transaction, """
                UPDATE tasks SET state = $state, detail = $detail, reference = $reference,
                    attributable = $attributable, next_attempt_at = $next, expires_at = $expires,
                    lease_owner = NULL, leased_until = NULL
                WHERE operation_id = $operation;
                """, ct, ("$state", change.State), ("$detail", change.Detail), ("$reference", change.Reference),
                ("$attributable", change.Attributable), ("$next", Stamp(change.NextAttemptAt)),
                ("$expires", change.ExpiresAt is { } expires ? Stamp(expires) : null),
                ("$operation", lease.Task.Operation));
            await RecordActivity(connection, transaction, current.Task, change, now, ct);
            await outbox.StageAsync(new SqliteOutboxTransaction(connection, transaction), current.Job, current.Task,
                change, ct);
        }

        await transaction.CommitAsync(ct);
        return true;
    }

    public async ValueTask<bool> ExpireNextAsync(DateTimeOffset now, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var transaction = connection.BeginTransaction(deferred: false);
        var due = await QueryTasks(connection, transaction, """
            WHERE state = 'ready' AND attributable = 1 AND expires_at IS NOT NULL AND expires_at <= $now
            ORDER BY expires_at, operation_id LIMIT 1
            """, ct, ("$now", Stamp(now)));
        if (due.Count == 0)
            return false;

        var task = due[0];
        var change = new TaskTransition(TaskStates.ReleasePending, "The temporary database expired.", task.Reference,
            task.Attributable, now, null, FulfilmentActivities.DatabaseExpired,
            "The database expired. Fulfilment will release the original resource.");
        await Execute(connection, transaction, """
            UPDATE tasks SET state = $state, detail = $detail, next_attempt_at = $now, expires_at = NULL
            WHERE operation_id = $operation AND state = 'ready';
            """, ct, ("$state", change.State), ("$detail", change.Detail), ("$now", Stamp(now)),
            ("$operation", task.Operation));
        await RecordActivity(connection, transaction, task, change, now, ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    public async ValueTask<bool> AdvanceExpiryAsync(string tenant, string requestId, DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        return await Execute(connection, null, """
            UPDATE tasks SET expires_at = $now
            WHERE tenant_id = $tenant AND request_id = $request AND kind = 'database' AND state = 'ready'
              AND attributable = 1 AND expires_at IS NOT NULL;
            """, ct, ("$now", Stamp(now)), ("$tenant", tenant), ("$request", requestId)) == 1;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>The detail of a created resource Requests asked Fulfilment to release.</summary>
    internal const string ReleaseDetail = "Requests asked for the release of the resource this operation created.";

    internal static string CancelDetail(string state) => state == TaskStates.Cancelled
        ? "The request was cancelled before this task started."
        : "The request was cancelled. Shared access or the existing resource remains available.";

    // The activity a transition reports, in the transaction that records the transition.
    private static async Task RecordActivity(SqliteConnection connection, SqliteTransaction transaction,
        TaskRecord task, TaskTransition change, DateTimeOffset now, CancellationToken ct)
    {
        if (change.Activity is null)
            return;
        await Execute(connection, transaction, """
            INSERT INTO task_activity (tenant_id, request_id, operation_id, kind, activity, detail, occurred_at)
            VALUES ($tenant, $request, $operation, $kind, $activity, $detail, $occurred);
            """, ct, ("$tenant", task.Tenant), ("$request", task.RequestId), ("$operation", task.Operation),
            ("$kind", task.Kind), ("$activity", change.Activity),
            ("$detail", change.ActivityDetail ?? change.Detail ?? string.Empty), ("$occurred", Stamp(now)));
    }

    private async Task<TaskLease?> Lease(SqliteConnection connection, SqliteTransaction transaction, string operation,
        string owner, DateTimeOffset until, CancellationToken ct)
    {
        var held = await Scalar(connection, transaction,
            "SELECT 1 FROM tasks WHERE operation_id = $operation AND lease_owner = $owner;", ct,
            ("$operation", operation), ("$owner", owner)) is not null;
        if (!held)
            return null;
        var task = (await QueryTasks(connection, transaction, "WHERE operation_id = $operation", ct,
            ("$operation", operation)))[0];
        var job = await FindJob(connection, transaction, task.Tenant, task.RequestId, ct);
        return new TaskLease(job!, task, owner, until);
    }

    private static (string, object?)[] JobParameters(JobRecord job) =>
    [
        ("$tenant", job.Tenant), ("$request", job.RequestId), ("$allocation", job.Allocation),
        ("$revision", job.Revision), ("$requester", job.Requester), ("$contractor", job.Contractor),
        ("$reuse", job.ReuseDatabase), ("$days", job.Days),
        ("$accepted", job.AcceptedAt is { } accepted ? Stamp(accepted) : null)
    ];

    private static async Task<JobRecord?> FindJob(SqliteConnection connection, SqliteTransaction? transaction,
        string tenant, string requestId, CancellationToken ct)
    {
        await using var command = Command(connection, transaction,
            $"SELECT {JobColumns} FROM jobs WHERE tenant_id = $tenant AND request_id = $request;",
            ("$tenant", tenant), ("$request", requestId));
        await using var row = await command.ExecuteReaderAsync(ct);
        if (!await row.ReadAsync(ct))
            return null;
        return new JobRecord(row.GetString(0), row.GetString(1), row.GetString(2), row.GetInt32(3), row.GetString(4),
            row.GetInt32(5) != 0, row.GetInt32(6) != 0, row.GetInt32(7), OptionalInstant(row, 8),
            OptionalInstant(row, 9));
    }

    private static Task<IReadOnlyList<TaskRecord>> Tasks(SqliteConnection connection, SqliteTransaction? transaction,
        string tenant, string requestId, CancellationToken ct) =>
        QueryTasks(connection, transaction, "WHERE tenant_id = $tenant AND request_id = $request ORDER BY position", ct,
            ("$tenant", tenant), ("$request", requestId));

    private static async Task<IReadOnlyList<TaskRecord>> QueryTasks(SqliteConnection connection,
        SqliteTransaction? transaction, string where, CancellationToken ct,
        params (string Name, object? Value)[] parameters)
    {
        await using var command = Command(connection, transaction, $"SELECT {TaskColumns} FROM tasks {where};",
            parameters);
        await using var row = await command.ExecuteReaderAsync(ct);
        var tasks = new List<TaskRecord>();
        while (await row.ReadAsync(ct))
            tasks.Add(new TaskRecord(row.GetString(0), row.GetString(1), row.GetString(2), row.GetString(3),
                row.GetString(4), row.IsDBNull(5) ? null : row.GetString(5), row.GetInt32(6) != 0,
                row.IsDBNull(7) ? null : row.GetString(7), row.GetInt32(8) != 0, row.GetInt32(9),
                Instant(row.GetString(10)), OptionalInstant(row, 11)));
        return tasks;
    }

    private async Task<SqliteConnection> OpenAsync(CancellationToken ct)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, ForeignKeys = true, DefaultTimeout = 5
        }.ToString());
        await connection.OpenAsync(ct);
        return connection;
    }

    internal static async Task<int> Execute(SqliteConnection connection, SqliteTransaction? transaction, string sql,
        CancellationToken ct, params (string Name, object? Value)[] parameters)
    {
        await using var command = Command(connection, transaction, sql, parameters);
        return await command.ExecuteNonQueryAsync(ct);
    }

    private static async Task<object?> Scalar(SqliteConnection connection, SqliteTransaction? transaction, string sql,
        CancellationToken ct, params (string Name, object? Value)[] parameters)
    {
        await using var command = Command(connection, transaction, sql, parameters);
        return await command.ExecuteScalarAsync(ct);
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

    // UTC instants as fixed-width ISO 8601 text, so string comparison in SQL orders them correctly.
    internal static string Stamp(DateTimeOffset value) =>
        value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture);

    private static DateTimeOffset Instant(string value) =>
        DateTimeOffset.Parse(value, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

    private static DateTimeOffset? OptionalInstant(SqliteDataReader row, int column) =>
        row.IsDBNull(column) ? null : Instant(row.GetString(column));

    private const string Schema = """
        CREATE TABLE IF NOT EXISTS jobs (
            tenant_id      TEXT    NOT NULL,
            request_id     TEXT    NOT NULL,
            allocation     TEXT    NOT NULL,
            revision       INTEGER NOT NULL,
            requester      TEXT    NOT NULL,
            contractor     INTEGER NOT NULL,
            reuse_database INTEGER NOT NULL,
            days           INTEGER NOT NULL,
            accepted_at    TEXT    NULL,
            cancelled_at   TEXT    NULL,
            PRIMARY KEY (tenant_id, request_id)
        );
        CREATE TABLE IF NOT EXISTS tasks (
            operation_id    TEXT    PRIMARY KEY NOT NULL,
            tenant_id       TEXT    NOT NULL,
            request_id      TEXT    NOT NULL,
            kind            TEXT    NOT NULL,
            position        INTEGER NOT NULL,
            state           TEXT    NOT NULL,
            reference       TEXT    NULL,
            attributable    INTEGER NOT NULL,
            detail          TEXT    NULL,
            needs_training  INTEGER NOT NULL,
            attempts        INTEGER NOT NULL,
            next_attempt_at TEXT    NOT NULL,
            lease_owner     TEXT    NULL,
            leased_until    TEXT    NULL,
            expires_at      TEXT    NULL,
            UNIQUE (tenant_id, request_id, kind),
            FOREIGN KEY (tenant_id, request_id) REFERENCES jobs (tenant_id, request_id)
        );
        CREATE INDEX IF NOT EXISTS tasks_due ON tasks (state, next_attempt_at);
        CREATE TABLE IF NOT EXISTS task_activity (
            sequence     INTEGER PRIMARY KEY AUTOINCREMENT,
            tenant_id    TEXT    NOT NULL,
            request_id   TEXT    NOT NULL,
            operation_id TEXT    NOT NULL REFERENCES tasks (operation_id),
            kind         TEXT    NOT NULL,
            activity     TEXT    NOT NULL,
            detail       TEXT    NOT NULL,
            occurred_at  TEXT    NOT NULL
        );
        CREATE INDEX IF NOT EXISTS task_activity_request ON task_activity (tenant_id, request_id, sequence);
        -- The columns of Sinew's PostgreSQL outbox that staging writes. The demonstration host relays from here.
        CREATE TABLE IF NOT EXISTS outbox (
            sequence         INTEGER PRIMARY KEY AUTOINCREMENT,
            message_id       TEXT    NOT NULL,
            tenant           TEXT    NOT NULL DEFAULT '',
            message_type     TEXT    NOT NULL,
            contract_version INTEGER NOT NULL,
            destination      TEXT    NOT NULL,
            topic            TEXT    NULL,
            ordering_key     TEXT    NULL,
            shard            INTEGER NOT NULL,
            envelope         BLOB    NOT NULL,
            payload          BLOB    NOT NULL,
            payload_hash     BLOB    NOT NULL,
            due_at           TEXT    NOT NULL,
            UNIQUE (tenant, message_id)
        );
        PRAGMA user_version = 2;
        """;
}
