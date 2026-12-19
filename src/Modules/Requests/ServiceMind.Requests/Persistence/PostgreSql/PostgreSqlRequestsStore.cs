using Npgsql;
using ServiceMind.Requests.Domain;
using Sinew.Messaging;
using Sinew.Store.PostgreSql;

namespace ServiceMind.Requests.Persistence.PostgreSql;

/// <summary>
/// The durable adapter. Business tables live in the <c>requests</c> schema; Sinew's outbox lives in the messaging
/// schema of the same database. Each unit of work is one READ COMMITTED transaction, and Sinew joins it, so the
/// decision and its messages commit together. Concurrency rests on the conditional updates, not on isolation level.
/// </summary>
internal sealed class PostgreSqlRequestsStore : IRequestsStore, IAsyncDisposable
{
    private readonly NpgsqlDataSource dataSource;
    private readonly bool ownsDataSource;
    private readonly TimeProvider time;
    private readonly string messagingSchema;
    private readonly PostgreSqlMessageStore messages;

    public PostgreSqlRequestsStore(NpgsqlDataSource dataSource, bool ownsDataSource, TimeProvider time,
        string messagingSchema)
    {
        this.dataSource = dataSource;
        this.ownsDataSource = ownsDataSource;
        this.time = time;
        this.messagingSchema = messagingSchema;
        messages = new PostgreSqlMessageStore(dataSource, time, new PostgreSqlStoreOptions { Schema = messagingSchema });
    }

    public async ValueTask InitialiseAsync(IReadOnlyCollection<RequestsReviewer> reviewers, CancellationToken ct)
    {
        await PostgreSqlSchema.EnsureAsync(dataSource, messagingSchema, time, ct);
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await Execute(connection, transaction, Schema, ct);
        foreach (var reviewer in reviewers)
        {
            await Execute(connection, transaction, """
                INSERT INTO requests.reviewer_grants (tenant_id, reviewer_id) VALUES (@tenant, @reviewer)
                ON CONFLICT DO NOTHING;
                """, ct, ("tenant", reviewer.Tenant), ("reviewer", reviewer.ReviewerId));
        }

        await transaction.CommitAsync(ct);
    }

    public async ValueTask<(RequestCase? Case, bool Assigned)> ReadAsync(string tenant, string id, string reader,
        CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var found = await Find(connection, null, tenant, id, ct);
        var assigned = await Scalar(connection, null,
            "SELECT 1 FROM requests.reviewer_grants WHERE tenant_id = @tenant AND reviewer_id = @reviewer;", ct,
            ("tenant", tenant), ("reviewer", reader)) is not null;
        return (found, assigned);
    }

    public async ValueTask<IRequestsUnitOfWork> BeginAsync(CancellationToken ct)
    {
        var connection = await dataSource.OpenConnectionAsync(ct);
        try
        {
            var transaction = await connection.BeginTransactionAsync(ct);
            return new UnitOfWork(connection, transaction, messages.Join(connection, transaction));
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (ownsDataSource)
            await dataSource.DisposeAsync();
    }

    private static async Task<RequestCase?> Find(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        string tenant, string id, CancellationToken ct)
    {
        await using var command = Command(connection, transaction, """
            SELECT c.requester_id, c.ticket, c.state, c.review_revision, r.duration_days, d.decision_id, d.operation_id
            FROM requests.cases c
            LEFT JOIN requests.revisions r ON r.tenant_id = c.tenant_id AND r.request_id = c.request_id
                AND r.review_revision = c.review_revision
            LEFT JOIN requests.decisions d ON d.tenant_id = c.tenant_id AND d.request_id = c.request_id
            WHERE c.tenant_id = @tenant AND c.request_id = @request;
            """, ("tenant", tenant), ("request", id));
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
            return null;
        return new RequestCase(tenant, id, reader.GetString(0), reader.GetString(1), reader.GetString(2),
            reader.GetInt32(3),
            reader.IsDBNull(4) ? null : reader.GetInt32(4),
            reader.IsDBNull(5) ? null : reader.GetString(5),
            reader.IsDBNull(6) ? null : reader.GetString(6));
    }

    private static async Task<int> Execute(NpgsqlConnection connection, NpgsqlTransaction? transaction, string sql,
        CancellationToken ct, params (string Name, object? Value)[] parameters)
    {
        await using var command = Command(connection, transaction, sql, parameters);
        return await command.ExecuteNonQueryAsync(ct);
    }

    private static async Task<object?> Scalar(NpgsqlConnection connection, NpgsqlTransaction? transaction, string sql,
        CancellationToken ct, params (string Name, object? Value)[] parameters)
    {
        await using var command = Command(connection, transaction, sql, parameters);
        return await command.ExecuteScalarAsync(ct);
    }

    private static NpgsqlCommand Command(NpgsqlConnection connection, NpgsqlTransaction? transaction, string sql,
        params (string Name, object? Value)[] parameters)
    {
        var command = new NpgsqlCommand(sql, connection, transaction);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }

    // The advisory lock stops two hosts starting at once from racing on CREATE ... IF NOT EXISTS.
    private const string Schema = """
        SELECT pg_advisory_xact_lock(hashtextextended('servicemind.requests.schema', 0));
        CREATE SCHEMA IF NOT EXISTS requests;
        CREATE TABLE IF NOT EXISTS requests.cases (
            tenant_id       text    NOT NULL,
            request_id      text    NOT NULL,
            requester_id    text    NOT NULL,
            ticket          text    NOT NULL,
            state           text    NOT NULL,
            review_revision integer NOT NULL,
            PRIMARY KEY (tenant_id, request_id)
        );
        CREATE TABLE IF NOT EXISTS requests.revisions (
            tenant_id       text    NOT NULL,
            request_id      text    NOT NULL,
            review_revision integer NOT NULL,
            service         text    NOT NULL,
            duration_days   integer NOT NULL CHECK (duration_days BETWEEN 1 AND 7),
            PRIMARY KEY (tenant_id, request_id, review_revision),
            FOREIGN KEY (tenant_id, request_id) REFERENCES requests.cases (tenant_id, request_id)
        );
        CREATE TABLE IF NOT EXISTS requests.decisions (
            tenant_id       text        NOT NULL,
            request_id      text        NOT NULL,
            review_revision integer     NOT NULL,
            decision_id     text        NOT NULL UNIQUE,
            reviewer_id     text        NOT NULL,
            operation_id    text        NOT NULL UNIQUE,
            decided_at      timestamptz NOT NULL,
            PRIMARY KEY (tenant_id, request_id),
            FOREIGN KEY (tenant_id, request_id, review_revision)
                REFERENCES requests.revisions (tenant_id, request_id, review_revision)
        );
        CREATE TABLE IF NOT EXISTS requests.reviewer_grants (
            tenant_id   text NOT NULL,
            reviewer_id text NOT NULL,
            PRIMARY KEY (tenant_id, reviewer_id)
        );
        CREATE TABLE IF NOT EXISTS requests.approval_receipts (
            tenant_id   text        NOT NULL,
            reviewer_id text        NOT NULL,
            retry_key   text        NOT NULL,
            fingerprint text        NOT NULL,
            request_id  text        NOT NULL,
            decision_id text        NOT NULL REFERENCES requests.decisions (decision_id),
            recorded_at timestamptz NOT NULL,
            expires_at  timestamptz NOT NULL,
            PRIMARY KEY (tenant_id, reviewer_id, retry_key)
        );
        """;

    private sealed class UnitOfWork(NpgsqlConnection connection, NpgsqlTransaction transaction,
        IStoreTransaction messages) : IRequestsUnitOfWork
    {
        public IStoreTransaction Messages => messages;

        public async ValueTask<RequestCase?> FindAsync(string tenant, string id, CancellationToken ct) =>
            await Find(connection, transaction, tenant, id, ct);

        // FOR SHARE holds the grant until commit: a concurrent revocation waits for this decision, or this waits for it.
        public async ValueTask<bool> HoldReviewerGrantAsync(string tenant, string reviewer, CancellationToken ct) =>
            await Scalar(connection, transaction, """
                SELECT 1 FROM requests.reviewer_grants
                WHERE tenant_id = @tenant AND reviewer_id = @reviewer
                FOR SHARE;
                """, ct, ("tenant", tenant), ("reviewer", reviewer)) is not null;

        public async ValueTask<bool> TryCreateAsync(RequestCase created, CancellationToken ct) =>
            await Execute(connection, transaction, """
                INSERT INTO requests.cases (tenant_id, request_id, requester_id, ticket, state, review_revision)
                VALUES (@tenant, @request, @requester, @ticket, @state, 0)
                ON CONFLICT (tenant_id, request_id) DO NOTHING;
                """, ct, ("tenant", created.Tenant), ("request", created.Id), ("requester", created.Requester),
                ("ticket", created.Ticket), ("state", created.State)) == 1;

        public async ValueTask<bool> TryReviseTermsAsync(string tenant, string id, int expected, int days,
            CancellationToken ct)
        {
            if (await Execute(connection, transaction, """
                UPDATE requests.cases
                SET review_revision = @expected + 1, state = 'pending-review'
                WHERE tenant_id = @tenant
                  AND request_id = @request
                  AND state IN ('awaiting-terms', 'pending-review')
                  AND review_revision = @expected;
                """, ct, ("tenant", tenant), ("request", id), ("expected", expected)) != 1)
                return false;

            await Execute(connection, transaction, """
                INSERT INTO requests.revisions (tenant_id, request_id, review_revision, service, duration_days)
                VALUES (@tenant, @request, @expected + 1, @service, @days);
                """, ct, ("tenant", tenant), ("request", id), ("expected", expected),
                ("service", CatalogueTerms.Service), ("days", days));
            return true;
        }

        public async ValueTask<bool> TryApproveAsync(string tenant, string id, int expected, CancellationToken ct) =>
            await Scalar(connection, transaction, """
                UPDATE requests.cases
                SET state = 'approved'
                WHERE tenant_id = @tenant
                  AND request_id = @request
                  AND state = 'pending-review'
                  AND review_revision = @expected
                RETURNING review_revision;
                """, ct, ("tenant", tenant), ("request", id), ("expected", expected)) is not null;

        public async ValueTask InsertDecisionAsync(Decision decision, CancellationToken ct) =>
            await Execute(connection, transaction, """
                INSERT INTO requests.decisions
                    (tenant_id, request_id, review_revision, decision_id, reviewer_id, operation_id, decided_at)
                VALUES (@tenant, @request, @revision, @decision, @reviewer, @operation, @decidedAt);
                """, ct, ("tenant", decision.Tenant), ("request", decision.RequestId), ("revision", decision.Revision),
                ("decision", decision.DecisionId), ("reviewer", decision.ReviewerId),
                ("operation", decision.OperationId), ("decidedAt", decision.DecidedAt));

        public async ValueTask<bool> TryCancelAsync(string tenant, string id, int expected, string seenState,
            CancellationToken ct) =>
            await Execute(connection, transaction, """
                UPDATE requests.cases
                SET state = 'cancelled'
                WHERE tenant_id = @tenant
                  AND request_id = @request
                  AND state = @seen
                  AND review_revision = @expected;
                """, ct, ("tenant", tenant), ("request", id), ("seen", seenState), ("expected", expected)) == 1;

        public async ValueTask<ApprovalReceipt?> FindReceiptAsync(string tenant, string reviewer, string retryKey,
            DateTimeOffset now, CancellationToken ct)
        {
            await using var command = Command(connection, transaction, """
                SELECT fingerprint, request_id, decision_id, recorded_at, expires_at
                FROM requests.approval_receipts
                WHERE tenant_id = @tenant AND reviewer_id = @reviewer AND retry_key = @key AND expires_at > @now;
                """, ("tenant", tenant), ("reviewer", reviewer), ("key", retryKey), ("now", now));
            await using var reader = await command.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct))
                return null;
            return new ApprovalReceipt(tenant, reviewer, retryKey, reader.GetString(0), reader.GetString(1),
                reader.GetString(2), reader.GetFieldValue<DateTimeOffset>(3), reader.GetFieldValue<DateTimeOffset>(4));
        }

        // A concurrent insert of the same key waits for the first transaction; once it commits, this one inserts nothing.
        public async ValueTask<bool> TryRecordReceiptAsync(ApprovalReceipt receipt, CancellationToken ct) =>
            await Execute(connection, transaction, """
                INSERT INTO requests.approval_receipts AS receipts
                    (tenant_id, reviewer_id, retry_key, fingerprint, request_id, decision_id, recorded_at, expires_at)
                VALUES (@tenant, @reviewer, @key, @fingerprint, @request, @decision, @recordedAt, @expiresAt)
                ON CONFLICT (tenant_id, reviewer_id, retry_key) DO UPDATE
                SET fingerprint = excluded.fingerprint, request_id = excluded.request_id,
                    decision_id = excluded.decision_id, recorded_at = excluded.recorded_at,
                    expires_at = excluded.expires_at
                WHERE receipts.expires_at <= excluded.recorded_at;
                """, ct, ("tenant", receipt.Tenant), ("reviewer", receipt.ReviewerId), ("key", receipt.RetryKey),
                ("fingerprint", receipt.Fingerprint), ("request", receipt.RequestId),
                ("decision", receipt.DecisionId), ("recordedAt", receipt.RecordedAt),
                ("expiresAt", receipt.ExpiresAt)) == 1;

        public async ValueTask CommitAsync(CancellationToken ct) => await transaction.CommitAsync(ct);

        public async ValueTask DisposeAsync()
        {
            await transaction.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}
