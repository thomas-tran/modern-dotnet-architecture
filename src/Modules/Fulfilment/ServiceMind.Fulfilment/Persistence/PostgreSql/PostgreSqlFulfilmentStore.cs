using Npgsql;
using ServiceMind.Fulfilment.Contracts;
using ServiceMind.Fulfilment.Domain;
using ServiceMind.Fulfilment.Persistence.Sqlite;
using Sinew.Messaging;
using Sinew.Store.PostgreSql;

namespace ServiceMind.Fulfilment.Persistence.PostgreSql;

/// <summary>
/// The production adapter: jobs, tasks and task activity in the <c>fulfilment</c> schema, staged resource outcomes in
/// Sinew's outbox in the same database. An instruction is recorded in the consumer's store transaction, so the inbox
/// record and the task rows commit together. Workers lease tasks with <c>FOR UPDATE SKIP LOCKED</c>, so several can run
/// at once.
/// </summary>
internal sealed class PostgreSqlFulfilmentStore : IFulfilmentStore
{
    private const string TaskColumns = """
        tenant_id, request_id, kind, operation_id, state, reference, attributable, detail, needs_training, attempts,
        next_attempt_at, expires_at
        """;

    private const string JobColumns = """
        tenant_id, request_id, allocation, revision, requester, contractor, reuse_database, days, accepted_at,
        cancelled_at
        """;

    private const string Workable = "('queued', 'waiting-training', 'running', 'uncertain', 'release-pending')";

    private readonly NpgsqlDataSource dataSource;
    private readonly bool ownsDataSource;
    private readonly TimeProvider time;
    private readonly FulfilmentOptions options;
    private readonly FulfilmentOutbox outbox;
    private readonly PostgreSqlMessageStore messages;

    public PostgreSqlFulfilmentStore(NpgsqlDataSource dataSource, bool ownsDataSource, TimeProvider time,
        FulfilmentOptions options, FulfilmentOutbox outbox)
    {
        this.dataSource = dataSource;
        this.ownsDataSource = ownsDataSource;
        this.time = time;
        this.options = options;
        this.outbox = outbox;
        messages = new PostgreSqlMessageStore(dataSource, time,
            new PostgreSqlStoreOptions { Schema = options.MessagingSchema });
    }

    public async ValueTask InitialiseAsync(CancellationToken ct)
    {
        await PostgreSqlSchema.EnsureAsync(dataSource, options.MessagingSchema, time, ct);
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        // Hosts that start together would otherwise race on CREATE TABLE IF NOT EXISTS.
        await Execute(connection, transaction, "SELECT pg_advisory_xact_lock(hashtext('servicemind.fulfilment.schema'));", ct);
        await Execute(connection, transaction, Schema, ct);
        await transaction.CommitAsync(ct);
    }

    public async ValueTask<(JobRecord? Job, IReadOnlyList<TaskRecord> Tasks)> ReadJobAsync(string tenant,
        string requestId, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var job = await FindJob(connection, null, tenant, requestId, lockRow: false, ct);
        return job is null ? (null, []) : (job, await Tasks(connection, null, tenant, requestId, ct));
    }

    public ValueTask<bool> AcceptAsync(JobRecord job, IReadOnlyList<TaskRecord> tasks, IStoreTransaction? delivery,
        CancellationToken ct) =>
        InDelivery<bool>(delivery, async (connection, transaction) =>
        {
            await Execute(connection, transaction, $"""
                INSERT INTO fulfilment.jobs ({JobColumns})
                VALUES (@tenant, @request, @allocation, @revision, @requester, @contractor, @reuse, @days, NULL, NULL)
                ON CONFLICT (tenant_id, request_id) DO NOTHING;
                """, ct, JobParameters(job));
            var existing = await FindJob(connection, transaction, job.Tenant, job.RequestId, lockRow: true, ct);
            if (existing!.AcceptedAt is not null)
                return false;

            await Execute(connection, transaction, """
                UPDATE fulfilment.jobs SET requester = @requester, contractor = @contractor, reuse_database = @reuse,
                    days = @days, accepted_at = @accepted
                WHERE tenant_id = @tenant AND request_id = @request;
                """, ct, [.. JobParameters(job), ("accepted", job.AcceptedAt!.Value)]);

            // A cancel instruction that overtook this one leaves the tasks cancelled from the start.
            var cancelled = existing.CancelledAt is not null;
            foreach (var task in tasks)
                await Execute(connection, transaction, $"""
                    INSERT INTO fulfilment.tasks ({TaskColumns}, position)
                    VALUES (@tenant, @request, @kind, @operation, @state, NULL, false, @detail, @training, 0, @next,
                        NULL, @position);
                    """, ct, ("tenant", task.Tenant), ("request", task.RequestId), ("kind", task.Kind),
                    ("operation", task.Operation), ("state", cancelled ? TaskStates.Cancelled : task.State),
                    ("detail", cancelled ? SqliteFulfilmentStore.CancelDetail(TaskStates.Cancelled) : task.Detail),
                    ("training", task.NeedsTraining), ("next", task.NextAttemptAt),
                    ("position", TaskRules.Order(task.Kind)));
            return true;
        }, ct);

    public ValueTask<bool> CancelAsync(JobRecord tombstone, IStoreTransaction? delivery, CancellationToken ct) =>
        InDelivery<bool>(delivery, async (connection, transaction) =>
        {
            var cancelledAt = tombstone.CancelledAt!.Value;
            await Execute(connection, transaction, $"""
                INSERT INTO fulfilment.jobs ({JobColumns})
                VALUES (@tenant, @request, @allocation, @revision, @requester, @contractor, @reuse, @days, NULL, NULL)
                ON CONFLICT (tenant_id, request_id) DO NOTHING;
                """, ct, JobParameters(tombstone));
            var job = await FindJob(connection, transaction, tombstone.Tenant, tombstone.RequestId, lockRow: true, ct);
            if (job!.CancelledAt is not null)
                return false;

            await Execute(connection, transaction, """
                UPDATE fulfilment.jobs SET cancelled_at = @cancelled
                WHERE tenant_id = @tenant AND request_id = @request;
                """, ct, ("cancelled", cancelledAt), ("tenant", job.Tenant), ("request", job.RequestId));
            foreach (var task in await Tasks(connection, transaction, job.Tenant, job.RequestId, ct))
            {
                if (TaskRules.OnCancel(task.State, task.Kind, task.Attributable) is not { } next)
                    continue;
                await Execute(connection, transaction, """
                    UPDATE fulfilment.tasks SET state = @state, detail = @detail, next_attempt_at = @now
                    WHERE operation_id = @operation;
                    """, ct, ("state", next), ("detail", SqliteFulfilmentStore.CancelDetail(next)),
                    ("now", cancelledAt), ("operation", task.Operation));
            }

            return true;
        }, ct);

    public ValueTask<ReleaseVerdict> ReleaseAsync(ReleaseRequest release, DateTimeOffset now,
        IStoreTransaction? delivery, CancellationToken ct) =>
        InDelivery(delivery, async (connection, transaction) =>
        {
            // Lock the job first, as the worker and the cancel consumer do, so this decision sees a settled task.
            if (await FindJob(connection, transaction, release.Tenant, release.RequestId, lockRow: true, ct) is null)
                return ReleaseVerdict.Mismatch;
            var found = await QueryTasks(connection, transaction,
                "WHERE tenant_id = @tenant AND operation_id = @operation", ct, ("tenant", release.Tenant),
                ("operation", release.Operation));
            var verdict = TaskRules.OnRelease(found.Count == 0 ? null : found[0], release.RequestId,
                release.Reference, release.ReleaseKey);
            if (verdict != ReleaseVerdict.Release)
                return verdict;
            var changed = await Execute(connection, transaction, """
                UPDATE fulfilment.tasks SET state = 'release-pending', detail = @detail, next_attempt_at = @now,
                    expires_at = NULL
                WHERE operation_id = @operation AND state = 'ready';
                """, ct, ("detail", SqliteFulfilmentStore.ReleaseDetail), ("now", now), ("operation", release.Operation));
            return changed == 1 ? ReleaseVerdict.Release : ReleaseVerdict.Repeat;
        }, ct);

    public async ValueTask<IReadOnlyList<FulfilmentActivity>> ReadActivityAsync(string tenant, string requestId,
        CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = Command(connection, null, """
            SELECT activity, kind, operation_id, detail, occurred_at FROM fulfilment.task_activity
            WHERE tenant_id = @tenant AND request_id = @request
            ORDER BY sequence DESC LIMIT 40;
            """, ("tenant", tenant), ("request", requestId));
        await using var row = await command.ExecuteReaderAsync(ct);
        var activities = new List<FulfilmentActivity>();
        while (await row.ReadAsync(ct))
            activities.Add(new FulfilmentActivity(row.GetString(0), row.GetString(1), row.GetString(2), row.GetString(3),
                row.GetFieldValue<DateTimeOffset>(4)));
        return activities;
    }

    public async ValueTask<TaskLease?> TryLeaseAsync(string owner, DateTimeOffset now, DateTimeOffset until,
        CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        var operation = (string?)await Scalar(connection, transaction, $"""
            WITH next AS (
                SELECT t.operation_id FROM fulfilment.tasks t
                JOIN fulfilment.jobs j ON j.tenant_id = t.tenant_id AND j.request_id = t.request_id
                WHERE t.state IN {Workable}
                  AND t.next_attempt_at <= @now
                  AND (t.leased_until IS NULL OR t.leased_until <= @now)
                ORDER BY CASE t.state WHEN 'release-pending' THEN 0 WHEN 'uncertain' THEN 1 WHEN 'running' THEN 1
                    ELSE 2 END, j.accepted_at, j.request_id, t.position
                LIMIT 1
                FOR UPDATE OF t SKIP LOCKED)
            UPDATE fulfilment.tasks t SET lease_owner = @owner, leased_until = @until
            FROM next WHERE t.operation_id = next.operation_id
            RETURNING t.operation_id;
            """, ct, ("now", now), ("owner", owner), ("until", until));
        var lease = operation is null ? null : await Lease(connection, transaction, operation, owner, until, ct);
        await transaction.CommitAsync(ct);
        return lease;
    }

    public async ValueTask<TaskLease?> BeginAttemptAsync(TaskLease lease, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        var changed = await Execute(connection, transaction, $"""
            UPDATE fulfilment.tasks SET attempts = attempts + 1,
                state = CASE WHEN state IN ('queued', 'waiting-training') THEN 'running' ELSE state END,
                detail = CASE WHEN state IN ('queued', 'waiting-training') THEN NULL ELSE detail END
            WHERE operation_id = @operation AND lease_owner = @owner AND state IN {Workable};
            """, ct, ("operation", lease.Task.Operation), ("owner", lease.Owner));
        var current = changed == 1
            ? await Lease(connection, transaction, lease.Task.Operation, lease.Owner, lease.Until, ct)
            : null;
        await transaction.CommitAsync(ct);
        return current;
    }

    public async ValueTask<bool> CompleteAsync(TaskLease lease, TaskOutcome outcome, DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        // Lock the job first, as the cancel consumer does, so a cancellation is either before or after this outcome.
        await FindJob(connection, transaction, lease.Job.Tenant, lease.Job.RequestId, lockRow: true, ct);
        var current = await Lease(connection, transaction, lease.Task.Operation, lease.Owner, lease.Until, ct);
        if (current is null)
            return false;

        var change = TaskSettlement.Settle(current.Job, current.Task, outcome, now, options);
        if (change is null)
        {
            await Execute(connection, transaction,
                "UPDATE fulfilment.tasks SET lease_owner = NULL, leased_until = NULL WHERE operation_id = @operation;",
                ct, ("operation", lease.Task.Operation));
        }
        else
        {
            await Execute(connection, transaction, """
                UPDATE fulfilment.tasks SET state = @state, detail = @detail, reference = @reference,
                    attributable = @attributable, next_attempt_at = @next, expires_at = @expires,
                    lease_owner = NULL, leased_until = NULL
                WHERE operation_id = @operation;
                """, ct, ("state", change.State), ("detail", change.Detail), ("reference", change.Reference),
                ("attributable", change.Attributable), ("next", change.NextAttemptAt),
                ("expires", change.ExpiresAt), ("operation", lease.Task.Operation));
            await RecordActivity(connection, transaction, current.Task, change, now, ct);
            await outbox.StageAsync(messages.Join(connection, transaction), current.Job, current.Task, change, ct);
        }

        await transaction.CommitAsync(ct);
        return true;
    }

    public async ValueTask<bool> ExpireNextAsync(DateTimeOffset now, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        var due = await QueryTasks(connection, transaction, """
            WHERE state = 'ready' AND attributable AND expires_at IS NOT NULL AND expires_at <= @now
            ORDER BY expires_at, operation_id LIMIT 1 FOR UPDATE SKIP LOCKED
            """, ct, ("now", now));
        if (due.Count == 0)
            return false;

        var task = due[0];
        var change = new TaskTransition(TaskStates.ReleasePending, "The temporary database expired.", task.Reference,
            task.Attributable, now, null, FulfilmentActivities.DatabaseExpired,
            "The database expired. Fulfilment will release the original resource.");
        await Execute(connection, transaction, """
            UPDATE fulfilment.tasks SET state = @state, detail = @detail, next_attempt_at = @now, expires_at = NULL
            WHERE operation_id = @operation AND state = 'ready';
            """, ct, ("state", change.State), ("detail", change.Detail), ("now", now), ("operation", task.Operation));
        await RecordActivity(connection, transaction, task, change, now, ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    public async ValueTask<bool> AdvanceExpiryAsync(string tenant, string requestId, DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        return await Execute(connection, null, """
            UPDATE fulfilment.tasks SET expires_at = @now
            WHERE tenant_id = @tenant AND request_id = @request AND kind = 'database' AND state = 'ready'
              AND attributable AND expires_at IS NOT NULL;
            """, ct, ("now", now), ("tenant", tenant), ("request", requestId)) == 1;
    }

    public async ValueTask DisposeAsync()
    {
        if (ownsDataSource)
            await dataSource.DisposeAsync();
    }

    /// <summary>
    /// Runs <paramref name="work"/> in the consumer's PostgreSQL store transaction when there is one, so the inbox
    /// record commits with it; otherwise in a transaction of its own, relying on the instruction being idempotent.
    /// </summary>
    private async ValueTask<T> InDelivery<T>(IStoreTransaction? delivery,
        Func<NpgsqlConnection, NpgsqlTransaction, Task<T>> work, CancellationToken ct)
    {
        if (delivery is PostgreSqlStoreTransaction joined)
            return await work(joined.Connection, joined.Transaction);

        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        var changed = await work(connection, transaction);
        await transaction.CommitAsync(ct);
        return changed;
    }

    // The activity a transition reports, in the transaction that records the transition.
    private static async Task RecordActivity(NpgsqlConnection connection, NpgsqlTransaction transaction,
        TaskRecord task, TaskTransition change, DateTimeOffset now, CancellationToken ct)
    {
        if (change.Activity is null)
            return;
        await Execute(connection, transaction, """
            INSERT INTO fulfilment.task_activity (tenant_id, request_id, operation_id, kind, activity, detail, occurred_at)
            VALUES (@tenant, @request, @operation, @kind, @activity, @detail, @occurred);
            """, ct, ("tenant", task.Tenant), ("request", task.RequestId), ("operation", task.Operation),
            ("kind", task.Kind), ("activity", change.Activity),
            ("detail", change.ActivityDetail ?? change.Detail ?? string.Empty), ("occurred", now));
    }

    private async Task<TaskLease?> Lease(NpgsqlConnection connection, NpgsqlTransaction transaction,
        string operation, string owner, DateTimeOffset until, CancellationToken ct)
    {
        var tasks = await QueryTasks(connection, transaction,
            "WHERE operation_id = @operation AND lease_owner = @owner", ct, ("operation", operation),
            ("owner", owner));
        if (tasks.Count == 0)
            return null;
        var job = await FindJob(connection, transaction, tasks[0].Tenant, tasks[0].RequestId, lockRow: false, ct);
        return new TaskLease(job!, tasks[0], owner, until);
    }

    private static (string, object?)[] JobParameters(JobRecord job) =>
    [
        ("tenant", job.Tenant), ("request", job.RequestId), ("allocation", job.Allocation),
        ("revision", job.Revision), ("requester", job.Requester), ("contractor", job.Contractor),
        ("reuse", job.ReuseDatabase), ("days", job.Days)
    ];

    private static async Task<JobRecord?> FindJob(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        string tenant, string requestId, bool lockRow, CancellationToken ct)
    {
        await using var command = Command(connection, transaction, $"""
            SELECT {JobColumns} FROM fulfilment.jobs WHERE tenant_id = @tenant AND request_id = @request
            {(lockRow ? "FOR UPDATE" : string.Empty)};
            """, ("tenant", tenant), ("request", requestId));
        await using var row = await command.ExecuteReaderAsync(ct);
        if (!await row.ReadAsync(ct))
            return null;
        return new JobRecord(row.GetString(0), row.GetString(1), row.GetString(2), row.GetInt32(3), row.GetString(4),
            row.GetBoolean(5), row.GetBoolean(6), row.GetInt32(7), OptionalInstant(row, 8), OptionalInstant(row, 9));
    }

    private static Task<IReadOnlyList<TaskRecord>> Tasks(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        string tenant, string requestId, CancellationToken ct) =>
        QueryTasks(connection, transaction,
            "WHERE tenant_id = @tenant AND request_id = @request ORDER BY position", ct, ("tenant", tenant),
            ("request", requestId));

    private static async Task<IReadOnlyList<TaskRecord>> QueryTasks(NpgsqlConnection connection,
        NpgsqlTransaction? transaction, string where, CancellationToken ct,
        params (string Name, object? Value)[] parameters)
    {
        await using var command = Command(connection, transaction,
            $"SELECT {TaskColumns} FROM fulfilment.tasks {where};", parameters);
        await using var row = await command.ExecuteReaderAsync(ct);
        var tasks = new List<TaskRecord>();
        while (await row.ReadAsync(ct))
            tasks.Add(new TaskRecord(row.GetString(0), row.GetString(1), row.GetString(2), row.GetString(3),
                row.GetString(4), row.IsDBNull(5) ? null : row.GetString(5), row.GetBoolean(6),
                row.IsDBNull(7) ? null : row.GetString(7), row.GetBoolean(8), row.GetInt32(9),
                row.GetFieldValue<DateTimeOffset>(10), OptionalInstant(row, 11)));
        return tasks;
    }

    private static DateTimeOffset? OptionalInstant(NpgsqlDataReader row, int column) =>
        row.IsDBNull(column) ? null : row.GetFieldValue<DateTimeOffset>(column);

    private static async Task<int> Execute(NpgsqlConnection connection, NpgsqlTransaction? transaction, string sql,
        CancellationToken ct, params (string Name, object? Value)[] parameters)
    {
        await using var command = Command(connection, transaction, sql, parameters);
        return await command.ExecuteNonQueryAsync(ct);
    }

    private static async Task<object?> Scalar(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        string sql, CancellationToken ct, params (string Name, object? Value)[] parameters)
    {
        await using var command = Command(connection, transaction, sql, parameters);
        return await command.ExecuteScalarAsync(ct);
    }

    private static NpgsqlCommand Command(NpgsqlConnection connection, NpgsqlTransaction? transaction, string sql,
        params (string Name, object? Value)[] parameters)
    {
        var command = new NpgsqlCommand(sql, connection, transaction);
        foreach (var (name, value) in parameters)
            command.Parameters.Add(value switch
            {
                // An untyped null takes its type from the column or expression it meets.
                null => new NpgsqlParameter { ParameterName = name, Value = DBNull.Value },
                DateTimeOffset instant => new NpgsqlParameter<DateTimeOffset>(name, instant.ToUniversalTime()),
                _ => new NpgsqlParameter(name, value)
            });
        return command;
    }

    private const string Schema = """
        CREATE SCHEMA IF NOT EXISTS fulfilment;
        CREATE TABLE IF NOT EXISTS fulfilment.jobs (
            tenant_id      text        NOT NULL,
            request_id     text        NOT NULL,
            allocation     text        NOT NULL,
            revision       integer     NOT NULL,
            requester      text        NOT NULL,
            contractor     boolean     NOT NULL,
            reuse_database boolean     NOT NULL,
            days           integer     NOT NULL,
            accepted_at    timestamptz NULL,
            cancelled_at   timestamptz NULL,
            PRIMARY KEY (tenant_id, request_id)
        );
        CREATE TABLE IF NOT EXISTS fulfilment.tasks (
            operation_id    text        PRIMARY KEY,
            tenant_id       text        NOT NULL,
            request_id      text        NOT NULL,
            kind            text        NOT NULL,
            position        integer     NOT NULL,
            state           text        NOT NULL,
            reference       text        NULL,
            attributable    boolean     NOT NULL,
            detail          text        NULL,
            needs_training  boolean     NOT NULL,
            attempts        integer     NOT NULL,
            next_attempt_at timestamptz NOT NULL,
            lease_owner     text        NULL,
            leased_until    timestamptz NULL,
            expires_at      timestamptz NULL,
            UNIQUE (tenant_id, request_id, kind),
            FOREIGN KEY (tenant_id, request_id) REFERENCES fulfilment.jobs (tenant_id, request_id)
        );
        CREATE INDEX IF NOT EXISTS tasks_due ON fulfilment.tasks (state, next_attempt_at);
        CREATE TABLE IF NOT EXISTS fulfilment.task_activity (
            sequence     bigint      GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            tenant_id    text        NOT NULL,
            request_id   text        NOT NULL,
            operation_id text        NOT NULL REFERENCES fulfilment.tasks (operation_id),
            kind         text        NOT NULL,
            activity     text        NOT NULL,
            detail       text        NOT NULL,
            occurred_at  timestamptz NOT NULL
        );
        CREATE INDEX IF NOT EXISTS task_activity_request ON fulfilment.task_activity (tenant_id, request_id, sequence);
        """;
}
