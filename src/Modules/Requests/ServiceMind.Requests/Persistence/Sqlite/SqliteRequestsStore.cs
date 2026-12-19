using System.Globalization;
using Microsoft.Data.Sqlite;
using ServiceMind.Requests.Domain;
using Sinew.Messaging;

namespace ServiceMind.Requests.Persistence.Sqlite;

/// <summary>
/// The reader-lab adapter: one SQLite file, no Docker. Every write runs in a BEGIN IMMEDIATE transaction, so SQLite
/// serialises writers and the conditional updates below never race. Outgoing messages are staged by Sinew into an
/// outbox table in the same file and the same transaction.
/// </summary>
internal sealed partial class SqliteRequestsStore(string path) : IRequestsStore
{
    /// <summary>Raised whenever the table layout changes. A file with another layout is refused, not migrated.</summary>
    public const int SchemaVersion = 3;

    public async ValueTask InitialiseAsync(IReadOnlyCollection<RequestsReviewer> reviewers, CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        await using var connection = await OpenAsync(ct);
        await using var transaction = connection.BeginTransaction(deferred: false);

        var version = Convert.ToInt32(await Scalar(connection, transaction, "PRAGMA user_version;", ct), CultureInfo.InvariantCulture);
        var hasCases = await Scalar(connection, transaction,
            "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'cases';", ct) is not null;
        if (version != SchemaVersion && (version != 0 || hasCases))
            throw new InvalidOperationException(
                $"The SQLite file '{path}' was created by another version of the Requests host. Choose a new --database file.");

        await Execute(connection, transaction, Schema + OutcomeSchema, ct);
        foreach (var reviewer in reviewers)
        {
            await Execute(connection, transaction, """
                INSERT INTO reviewer_grants (tenant_id, reviewer_id) VALUES ($tenant, $reviewer)
                ON CONFLICT DO NOTHING;
                """, ct, ("$tenant", reviewer.Tenant), ("$reviewer", reviewer.ReviewerId));
        }

        await transaction.CommitAsync(ct);
    }

    public async ValueTask<(RequestCase? Case, bool Assigned)> ReadAsync(string tenant, string id, string reader,
        CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        var found = await Find(connection, null, tenant, id, ct);
        var assigned = await HasGrant(connection, null, tenant, reader, ct);
        return (found, assigned);
    }

    public async ValueTask<IRequestsUnitOfWork> BeginAsync(CancellationToken ct)
    {
        var connection = await OpenAsync(ct);
        try
        {
            // IMMEDIATE takes the write lock now, so the reads below see the state the guarded writes apply to.
            var transaction = connection.BeginTransaction(deferred: false);
            return new UnitOfWork(connection, transaction);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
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

    private static async Task<RequestCase?> Find(SqliteConnection connection, SqliteTransaction? transaction,
        string tenant, string id, CancellationToken ct)
    {
        await using var command = Command(connection, transaction, $"""
            SELECT {CaseColumns}
            FROM cases c
            LEFT JOIN revisions r ON r.tenant_id = c.tenant_id AND r.request_id = c.request_id
                AND r.review_revision = c.review_revision
            LEFT JOIN decisions d ON d.tenant_id = c.tenant_id AND d.request_id = c.request_id
            WHERE c.tenant_id = $tenant AND c.request_id = $request;
            """, ("$tenant", tenant), ("$request", id));
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? ReadCase(reader) : null;
    }

    private const string CaseColumns = """
        c.tenant_id, c.request_id, c.requester_id, c.ticket, c.state, c.review_revision, r.duration_days,
        d.decision_id, d.operation_id, r.reuse_database, d.decided_at, c.assigned_reviewer, c.contractor,
        c.candidate_days, c.candidate_source, c.candidate_explanation
        """;

    private static RequestCase ReadCase(SqliteDataReader reader) =>
        new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4),
            reader.GetInt32(5),
            reader.IsDBNull(6) ? null : reader.GetInt32(6),
            reader.IsDBNull(7) ? null : reader.GetString(7),
            reader.IsDBNull(8) ? null : reader.GetString(8),
            !reader.IsDBNull(9) && reader.GetBoolean(9),
            reader.IsDBNull(10) ? null : Instant(reader.GetString(10)),
            reader.IsDBNull(11) ? null : reader.GetString(11),
            reader.GetBoolean(12),
            reader.IsDBNull(14) ? null : new CaseCandidate(reader.IsDBNull(13) ? null : reader.GetInt32(13),
                reader.GetString(14), reader.IsDBNull(15) ? string.Empty : reader.GetString(15)));

    private static async Task<IReadOnlyList<RequestCase>> Query(SqliteConnection connection, string where,
        CancellationToken ct, params (string Name, object? Value)[] parameters)
    {
        await using var command = Command(connection, null, $"""
            SELECT {CaseColumns}
            FROM cases c
            LEFT JOIN revisions r ON r.tenant_id = c.tenant_id AND r.request_id = c.request_id
                AND r.review_revision = c.review_revision
            LEFT JOIN decisions d ON d.tenant_id = c.tenant_id AND d.request_id = c.request_id
            WHERE {where}
            ORDER BY c.rowid DESC;
            """, parameters);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var found = new List<RequestCase>();
        while (await reader.ReadAsync(ct))
            found.Add(ReadCase(reader));
        return found;
    }

    public async ValueTask<IReadOnlyList<RequestCase>> ListAsync(string tenant, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        return await Query(connection, "c.tenant_id = $tenant", ct, ("$tenant", tenant));
    }

    public async ValueTask<bool> IsReviewerAsync(string tenant, string reviewer, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        return await HasGrant(connection, null, tenant, reviewer, ct);
    }

    public async ValueTask<CaseStatus> ReadStatusAsync(RequestCase saved, string? agent, DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        var training = await Scalar(connection, null, """
            SELECT 1 FROM evidence_receipts
            WHERE tenant_id = $tenant AND request_id = $request AND review_revision = $revision
              AND subject_id = $subject AND expires_at > $now;
            """, ct, ("$tenant", saved.Tenant), ("$request", saved.Id), ("$revision", saved.Revision),
            ("$subject", saved.Requester), ("$now", Stamp(now))) is not null;
        var delegated = agent is not null && await Scalar(connection, null, """
            SELECT 1 FROM delegations
            WHERE tenant_id = $tenant AND request_id = $request AND agent_id = $agent
              AND requester_id = $requester AND revoked = 0 AND expires_at > $now;
            """, ct, ("$tenant", saved.Tenant), ("$request", saved.Id), ("$agent", agent),
            ("$requester", saved.Requester), ("$now", Stamp(now))) is not null;
        return new CaseStatus(training, delegated);
    }

    public async ValueTask<IReadOnlyList<RequestCase>> ListAwaitingTrainingAsync(DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        return await Query(connection, """
            c.state = 'approved' AND c.contractor = 0
            AND NOT EXISTS (SELECT 1 FROM evidence_receipts e
                WHERE e.tenant_id = c.tenant_id AND e.request_id = c.request_id
                  AND e.review_revision = c.review_revision AND e.expires_at > $now)
            """, ct, ("$now", Stamp(now)));
    }

    private static async Task<bool> HasGrant(SqliteConnection connection, SqliteTransaction? transaction,
        string tenant, string reviewer, CancellationToken ct) =>
        await Scalar(connection, transaction,
            "SELECT 1 FROM reviewer_grants WHERE tenant_id = $tenant AND reviewer_id = $reviewer;", ct,
            ("$tenant", tenant), ("$reviewer", reviewer)) is not null;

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
        DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

    private const string Schema = """
        CREATE TABLE IF NOT EXISTS cases (
            tenant_id       TEXT    NOT NULL,
            request_id      TEXT    NOT NULL,
            requester_id    TEXT    NOT NULL,
            ticket          TEXT    NOT NULL,
            state           TEXT    NOT NULL,
            review_revision INTEGER NOT NULL,
            -- Recorded at intake: the reviewer the case goes to (NULL for any granted reviewer), whether the
            -- requester is a contractor, and the duration the intake analysis suggested.
            assigned_reviewer     TEXT    NULL,
            contractor            INTEGER NOT NULL DEFAULT 0,
            candidate_days        INTEGER NULL,
            candidate_source      TEXT    NULL,
            candidate_explanation TEXT    NULL,
            PRIMARY KEY (tenant_id, request_id)
        );
        CREATE TABLE IF NOT EXISTS revisions (
            tenant_id       TEXT    NOT NULL,
            request_id      TEXT    NOT NULL,
            review_revision INTEGER NOT NULL,
            service         TEXT    NOT NULL,
            duration_days   INTEGER NOT NULL CHECK (duration_days BETWEEN 1 AND 7),
            reuse_database  INTEGER NOT NULL DEFAULT 0,
            PRIMARY KEY (tenant_id, request_id, review_revision),
            FOREIGN KEY (tenant_id, request_id) REFERENCES cases (tenant_id, request_id)
        );
        CREATE TABLE IF NOT EXISTS decisions (
            tenant_id       TEXT    NOT NULL,
            request_id      TEXT    NOT NULL,
            review_revision INTEGER NOT NULL,
            decision_id     TEXT    NOT NULL UNIQUE,
            reviewer_id     TEXT    NOT NULL,
            operation_id    TEXT    NOT NULL UNIQUE,
            decided_at      TEXT    NOT NULL,
            PRIMARY KEY (tenant_id, request_id),
            FOREIGN KEY (tenant_id, request_id, review_revision)
                REFERENCES revisions (tenant_id, request_id, review_revision)
        );
        CREATE TABLE IF NOT EXISTS reviewer_grants (
            tenant_id   TEXT NOT NULL,
            reviewer_id TEXT NOT NULL,
            PRIMARY KEY (tenant_id, reviewer_id)
        );
        CREATE TABLE IF NOT EXISTS approval_receipts (
            tenant_id   TEXT NOT NULL,
            reviewer_id TEXT NOT NULL,
            retry_key   TEXT NOT NULL,
            fingerprint TEXT NOT NULL,
            request_id  TEXT NOT NULL,
            decision_id TEXT NOT NULL REFERENCES decisions (decision_id),
            recorded_at TEXT NOT NULL,
            expires_at  TEXT NOT NULL,
            PRIMARY KEY (tenant_id, reviewer_id, retry_key)
        );
        CREATE TABLE IF NOT EXISTS delegations (
            tenant_id    TEXT    NOT NULL,
            request_id   TEXT    NOT NULL,
            agent_id     TEXT    NOT NULL,
            requester_id TEXT    NOT NULL,
            expires_at   TEXT    NOT NULL,
            revoked      INTEGER NOT NULL,
            PRIMARY KEY (tenant_id, request_id, agent_id),
            FOREIGN KEY (tenant_id, request_id) REFERENCES cases (tenant_id, request_id)
        );
        CREATE TABLE IF NOT EXISTS evidence_challenges (
            tenant_id       TEXT    NOT NULL,
            nonce           TEXT    NOT NULL,
            request_id      TEXT    NOT NULL,
            requester_id    TEXT    NOT NULL,
            review_revision INTEGER NOT NULL,
            expires_at      TEXT    NOT NULL,
            consumed_at     TEXT    NULL,
            PRIMARY KEY (tenant_id, nonce),
            FOREIGN KEY (tenant_id, request_id) REFERENCES cases (tenant_id, request_id)
        );
        CREATE TABLE IF NOT EXISTS evidence_receipts (
            tenant_id       TEXT    NOT NULL,
            request_id      TEXT    NOT NULL,
            review_revision INTEGER NOT NULL,
            subject_id      TEXT    NOT NULL,
            source          TEXT    NOT NULL,
            accepted_at     TEXT    NOT NULL,
            expires_at      TEXT    NOT NULL,
            PRIMARY KEY (tenant_id, request_id, review_revision),
            FOREIGN KEY (tenant_id, request_id) REFERENCES cases (tenant_id, request_id)
        );
        -- The columns of Sinew's PostgreSQL outbox that staging writes. In the reader lab it is the evidence that the
        -- messages were staged with the decision; the demonstration host's local relay reads it.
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
        """;

    private sealed partial class UnitOfWork(SqliteConnection connection, SqliteTransaction transaction) : IRequestsUnitOfWork
    {
        public IStoreTransaction Messages { get; } = new SqliteOutboxTransaction(connection, transaction);

        public async ValueTask<RequestCase?> FindAsync(string tenant, string id, CancellationToken ct) =>
            await Find(connection, transaction, tenant, id, ct);

        // The IMMEDIATE transaction already excludes other writers, so no row lock is needed.
        public async ValueTask<bool> HoldReviewerGrantAsync(string tenant, string reviewer, CancellationToken ct) =>
            await HasGrant(connection, transaction, tenant, reviewer, ct);

        public async ValueTask<bool> TryCreateAsync(RequestCase created, CancellationToken ct) =>
            await Execute(connection, transaction, """
                INSERT INTO cases (tenant_id, request_id, requester_id, ticket, state, review_revision,
                    assigned_reviewer, contractor, candidate_days, candidate_source, candidate_explanation)
                VALUES ($tenant, $request, $requester, $ticket, $state, 0, $reviewer, $contractor, $days, $source,
                    $explanation)
                ON CONFLICT (tenant_id, request_id) DO NOTHING;
                """, ct, ("$tenant", created.Tenant), ("$request", created.Id), ("$requester", created.Requester),
                ("$ticket", created.Ticket), ("$state", created.State), ("$reviewer", created.AssignedReviewer),
                ("$contractor", created.Contractor), ("$days", created.Candidate?.Days),
                ("$source", created.Candidate?.Source), ("$explanation", created.Candidate?.Explanation)) == 1;

        public async ValueTask<bool> TryReviseTermsAsync(string tenant, string id, int expected, int days,
            bool reuse, CancellationToken ct)
        {
            if (await Execute(connection, transaction, """
                UPDATE cases
                SET review_revision = $expected + 1, state = 'pending-review'
                WHERE tenant_id = $tenant
                  AND request_id = $request
                  AND state IN ('awaiting-terms', 'pending-review')
                  AND review_revision = $expected;
                """, ct, ("$tenant", tenant), ("$request", id), ("$expected", expected)) != 1)
                return false;

            await Execute(connection, transaction, """
                INSERT INTO revisions (tenant_id, request_id, review_revision, service, duration_days, reuse_database)
                VALUES ($tenant, $request, $expected + 1, $service, $days, $reuse);
                """, ct, ("$tenant", tenant), ("$request", id), ("$expected", expected),
                ("$service", CatalogueTerms.Service), ("$days", days), ("$reuse", reuse));
            return true;
        }

        public async ValueTask<bool> TryApproveAsync(string tenant, string id, int expected, CancellationToken ct) =>
            await Scalar(connection, transaction, """
                UPDATE cases
                SET state = 'approved'
                WHERE tenant_id = $tenant
                  AND request_id = $request
                  AND state = 'pending-review'
                  AND review_revision = $expected
                RETURNING review_revision;
                """, ct, ("$tenant", tenant), ("$request", id), ("$expected", expected)) is not null;

        public async ValueTask InsertDecisionAsync(Decision decision, CancellationToken ct) =>
            await Execute(connection, transaction, """
                INSERT INTO decisions
                    (tenant_id, request_id, review_revision, decision_id, reviewer_id, operation_id, decided_at)
                VALUES ($tenant, $request, $revision, $decision, $reviewer, $operation, $decidedAt);
                """, ct, ("$tenant", decision.Tenant), ("$request", decision.RequestId), ("$revision", decision.Revision),
                ("$decision", decision.DecisionId), ("$reviewer", decision.ReviewerId),
                ("$operation", decision.OperationId), ("$decidedAt", Stamp(decision.DecidedAt)));

        public async ValueTask<bool> TryCancelAsync(string tenant, string id, int expected, string seenState,
            CancellationToken ct) =>
            await Execute(connection, transaction, """
                UPDATE cases
                SET state = 'cancelled'
                WHERE tenant_id = $tenant
                  AND request_id = $request
                  AND state = $seen
                  AND review_revision = $expected;
                """, ct, ("$tenant", tenant), ("$request", id), ("$seen", seenState), ("$expected", expected)) == 1;

        public async ValueTask<ApprovalReceipt?> FindReceiptAsync(string tenant, string reviewer, string retryKey,
            DateTimeOffset now, CancellationToken ct)
        {
            await using var command = Command(connection, transaction, """
                SELECT fingerprint, request_id, decision_id, recorded_at, expires_at
                FROM approval_receipts
                WHERE tenant_id = $tenant AND reviewer_id = $reviewer AND retry_key = $key AND expires_at > $now;
                """, ("$tenant", tenant), ("$reviewer", reviewer), ("$key", retryKey), ("$now", Stamp(now)));
            await using var reader = await command.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct))
                return null;
            return new ApprovalReceipt(tenant, reviewer, retryKey, reader.GetString(0), reader.GetString(1),
                reader.GetString(2), Instant(reader.GetString(3)), Instant(reader.GetString(4)));
        }

        // An expired receipt gives its key back; an unexpired one keeps it.
        public async ValueTask<bool> TryRecordReceiptAsync(ApprovalReceipt receipt, CancellationToken ct) =>
            await Execute(connection, transaction, """
                INSERT INTO approval_receipts
                    (tenant_id, reviewer_id, retry_key, fingerprint, request_id, decision_id, recorded_at, expires_at)
                VALUES ($tenant, $reviewer, $key, $fingerprint, $request, $decision, $recordedAt, $expiresAt)
                ON CONFLICT (tenant_id, reviewer_id, retry_key) DO UPDATE
                SET fingerprint = excluded.fingerprint, request_id = excluded.request_id,
                    decision_id = excluded.decision_id, recorded_at = excluded.recorded_at,
                    expires_at = excluded.expires_at
                WHERE approval_receipts.expires_at <= excluded.recorded_at;
                """, ct, ("$tenant", receipt.Tenant), ("$reviewer", receipt.ReviewerId), ("$key", receipt.RetryKey),
                ("$fingerprint", receipt.Fingerprint), ("$request", receipt.RequestId),
                ("$decision", receipt.DecisionId), ("$recordedAt", Stamp(receipt.RecordedAt)),
                ("$expiresAt", Stamp(receipt.ExpiresAt))) == 1;

        public async ValueTask SetDelegationAsync(RequestCase saved, string agent, DateTimeOffset expiresAt,
            bool revoked, CancellationToken ct) =>
            await Execute(connection, transaction, """
                INSERT INTO delegations (tenant_id, request_id, agent_id, requester_id, expires_at, revoked)
                VALUES ($tenant, $request, $agent, $requester, $expires, $revoked)
                ON CONFLICT (tenant_id, request_id, agent_id) DO UPDATE
                SET requester_id = excluded.requester_id, expires_at = excluded.expires_at, revoked = excluded.revoked;
                """, ct, ("$tenant", saved.Tenant), ("$request", saved.Id), ("$agent", agent),
                ("$requester", saved.Requester), ("$expires", Stamp(expiresAt)), ("$revoked", revoked));

        public async ValueTask InsertChallengeAsync(EvidenceChallenge challenge, CancellationToken ct) =>
            await Execute(connection, transaction, """
                INSERT INTO evidence_challenges
                    (tenant_id, nonce, request_id, requester_id, review_revision, expires_at)
                VALUES ($tenant, $nonce, $request, $requester, $revision, $expires);
                """, ct, ("$tenant", challenge.Tenant), ("$nonce", challenge.Nonce), ("$request", challenge.RequestId),
                ("$requester", challenge.Requester), ("$revision", challenge.Revision),
                ("$expires", Stamp(challenge.ExpiresAt)));

        public async ValueTask<EvidenceChallenge?> FindChallengeAsync(RequestCase saved, string nonce,
            DateTimeOffset now, CancellationToken ct)
        {
            await using var command = Command(connection, transaction, """
                SELECT expires_at FROM evidence_challenges
                WHERE tenant_id = $tenant AND nonce = $nonce AND request_id = $request AND requester_id = $requester
                  AND review_revision = $revision AND expires_at > $now AND consumed_at IS NULL;
                """, ("$tenant", saved.Tenant), ("$nonce", nonce), ("$request", saved.Id),
                ("$requester", saved.Requester), ("$revision", saved.Revision), ("$now", Stamp(now)));
            var expires = await command.ExecuteScalarAsync(ct);
            return expires is string text
                ? new EvidenceChallenge(saved.Tenant, saved.Id, nonce, saved.Revision, saved.Requester, Instant(text))
                : null;
        }

        public async ValueTask<bool> TryConsumeChallengeAsync(string tenant, string nonce, DateTimeOffset now,
            CancellationToken ct) =>
            await Execute(connection, transaction, """
                UPDATE evidence_challenges SET consumed_at = $now
                WHERE tenant_id = $tenant AND nonce = $nonce AND consumed_at IS NULL AND expires_at > $now;
                """, ct, ("$tenant", tenant), ("$nonce", nonce), ("$now", Stamp(now))) == 1;

        public async ValueTask RecordEvidenceAsync(EvidenceReceipt receipt, CancellationToken ct) =>
            await Execute(connection, transaction, """
                INSERT INTO evidence_receipts
                    (tenant_id, request_id, review_revision, subject_id, source, accepted_at, expires_at)
                VALUES ($tenant, $request, $revision, $subject, $source, $accepted, $expires)
                ON CONFLICT (tenant_id, request_id, review_revision) DO UPDATE
                SET subject_id = excluded.subject_id, source = excluded.source,
                    accepted_at = excluded.accepted_at, expires_at = excluded.expires_at;
                """, ct, ("$tenant", receipt.Tenant), ("$request", receipt.RequestId), ("$revision", receipt.Revision),
                ("$subject", receipt.Subject), ("$source", receipt.Source), ("$accepted", Stamp(receipt.AcceptedAt)),
                ("$expires", Stamp(receipt.ExpiresAt)));

        public async ValueTask CommitAsync(CancellationToken ct) => await transaction.CommitAsync(ct);

        public async ValueTask DisposeAsync()
        {
            await transaction.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}
