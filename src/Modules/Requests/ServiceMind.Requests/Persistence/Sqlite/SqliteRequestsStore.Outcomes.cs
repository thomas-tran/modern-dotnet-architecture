using Microsoft.Data.Sqlite;
using ServiceMind.Requests.Domain;
using Sinew.Messaging;

namespace ServiceMind.Requests.Persistence.Sqlite;

/// <summary>
/// The resource outcomes Fulfilment reports. SQLite has no Sinew inbox here, so a repeated delivery is recognised by the
/// outcome already recorded for its operation, and the IMMEDIATE transaction serialises it with every other write.
/// </summary>
internal sealed partial class SqliteRequestsStore
{
    public async ValueTask<IRequestsUnitOfWork> JoinAsync(IStoreTransaction? delivery, CancellationToken ct) =>
        await BeginAsync(ct);

    public async ValueTask<CaseResources> ReadResourcesAsync(string tenant, string id, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        var outcomes = await ReadOutcomes(connection, null, tenant, id, ct);
        await using var command = Command(connection, null, """
            SELECT request_id, operation_id, release_key, outcome, recorded_at FROM resource_releases
            WHERE tenant_id = $tenant AND request_id = $request
            ORDER BY recorded_at, operation_id;
            """, ("$tenant", tenant), ("$request", id));
        await using var reader = await command.ExecuteReaderAsync(ct);
        var releases = new List<ResourceReleaseRecord>();
        while (await reader.ReadAsync(ct))
            releases.Add(new ResourceReleaseRecord(tenant, reader.GetString(0), reader.GetString(1), reader.GetString(2),
                reader.GetString(3), Instant(reader.GetString(4))));
        return new CaseResources(outcomes, releases);
    }

    private const string OutcomeColumns = """
        request_id, review_revision, operation_id, task, reference, attributable, accepted, reason, release_key,
        recorded_at
        """;

    private static async Task<IReadOnlyList<ResourceOutcomeRecord>> ReadOutcomes(SqliteConnection connection,
        SqliteTransaction? transaction, string tenant, string id, CancellationToken ct)
    {
        await using var command = Command(connection, transaction, $"""
            SELECT {OutcomeColumns} FROM resource_outcomes
            WHERE tenant_id = $tenant AND request_id = $request
            ORDER BY recorded_at, operation_id;
            """, ("$tenant", tenant), ("$request", id));
        await using var reader = await command.ExecuteReaderAsync(ct);
        var outcomes = new List<ResourceOutcomeRecord>();
        while (await reader.ReadAsync(ct))
            outcomes.Add(ReadOutcome(tenant, reader));
        return outcomes;
    }

    private static ResourceOutcomeRecord ReadOutcome(string tenant, SqliteDataReader reader) =>
        new(tenant, reader.GetString(0), reader.GetInt32(1), reader.GetString(2), reader.GetString(3),
            reader.GetString(4), reader.GetBoolean(5), reader.GetBoolean(6),
            reader.IsDBNull(7) ? null : reader.GetString(7),
            reader.IsDBNull(8) ? null : reader.GetString(8),
            Instant(reader.GetString(9)));

    // One row per task operation Fulfilment reported, accepted or not, and one per release it confirmed. The layout
    // version is set here, after the last table.
    private const string OutcomeSchema = """
        CREATE TABLE IF NOT EXISTS resource_outcomes (
            tenant_id       TEXT    NOT NULL,
            operation_id    TEXT    NOT NULL,
            request_id      TEXT    NOT NULL,
            review_revision INTEGER NOT NULL,
            task            TEXT    NOT NULL,
            reference       TEXT    NOT NULL,
            attributable    INTEGER NOT NULL,
            accepted        INTEGER NOT NULL,
            reason          TEXT    NULL,
            release_key     TEXT    NULL,
            recorded_at     TEXT    NOT NULL,
            PRIMARY KEY (tenant_id, operation_id),
            FOREIGN KEY (tenant_id, request_id) REFERENCES cases (tenant_id, request_id)
        );
        CREATE INDEX IF NOT EXISTS resource_outcomes_case ON resource_outcomes (tenant_id, request_id);
        CREATE TABLE IF NOT EXISTS resource_releases (
            tenant_id    TEXT NOT NULL,
            operation_id TEXT NOT NULL,
            request_id   TEXT NOT NULL,
            release_key  TEXT NOT NULL,
            outcome      TEXT NOT NULL,
            recorded_at  TEXT NOT NULL,
            PRIMARY KEY (tenant_id, operation_id)
        );
        PRAGMA user_version = 3;
        """;

    private sealed partial class UnitOfWork
    {
        // The IMMEDIATE transaction already holds the write lock, so reading the case is enough.
        public async ValueTask<RequestCase?> LockAsync(string tenant, string id, CancellationToken ct) =>
            await Find(connection, transaction, tenant, id, ct);

        public async ValueTask<bool> HasCurrentTrainingAsync(RequestCase saved, DateTimeOffset now,
            CancellationToken ct) =>
            await Scalar(connection, transaction, """
                SELECT 1 FROM evidence_receipts
                WHERE tenant_id = $tenant AND request_id = $request AND review_revision = $revision
                  AND subject_id = $subject AND expires_at > $now;
                """, ct, ("$tenant", saved.Tenant), ("$request", saved.Id), ("$revision", saved.Revision),
                ("$subject", saved.Requester), ("$now", Stamp(now))) is not null;

        public async ValueTask<bool> TryMoveAsync(string tenant, string id, int expected, string from, string to,
            CancellationToken ct) =>
            await Execute(connection, transaction, """
                UPDATE cases SET state = $to
                WHERE tenant_id = $tenant AND request_id = $request AND state = $from AND review_revision = $expected;
                """, ct, ("$to", to), ("$tenant", tenant), ("$request", id), ("$from", from),
                ("$expected", expected)) == 1;

        public async ValueTask<ResourceOutcomeRecord?> FindOutcomeAsync(string tenant, string operation,
            CancellationToken ct)
        {
            await using var command = Command(connection, transaction, $"""
                SELECT {OutcomeColumns} FROM resource_outcomes
                WHERE tenant_id = $tenant AND operation_id = $operation;
                """, ("$tenant", tenant), ("$operation", operation));
            await using var reader = await command.ExecuteReaderAsync(ct);
            return await reader.ReadAsync(ct) ? ReadOutcome(tenant, reader) : null;
        }

        public async ValueTask<IReadOnlyList<ResourceOutcomeRecord>> ListOutcomesAsync(string tenant, string id,
            CancellationToken ct) =>
            await ReadOutcomes(connection, transaction, tenant, id, ct);

        public async ValueTask<bool> TryRecordOutcomeAsync(ResourceOutcomeRecord outcome, CancellationToken ct) =>
            await Execute(connection, transaction, """
                INSERT INTO resource_outcomes (tenant_id, operation_id, request_id, review_revision, task, reference,
                    attributable, accepted, reason, release_key, recorded_at)
                VALUES ($tenant, $operation, $request, $revision, $task, $reference, $attributable, $accepted, $reason,
                    $release, $recorded)
                ON CONFLICT (tenant_id, operation_id) DO NOTHING;
                """, ct, ("$tenant", outcome.Tenant), ("$operation", outcome.OperationId),
                ("$request", outcome.RequestId), ("$revision", outcome.Revision), ("$task", outcome.Task),
                ("$reference", outcome.Reference), ("$attributable", outcome.Attributable),
                ("$accepted", outcome.Accepted), ("$reason", outcome.Reason), ("$release", outcome.ReleaseKey),
                ("$recorded", Stamp(outcome.RecordedAt))) == 1;

        public async ValueTask<bool> TryMarkReleaseAsync(string tenant, string operation, string releaseKey,
            CancellationToken ct) =>
            await Execute(connection, transaction, """
                UPDATE resource_outcomes SET release_key = $release
                WHERE tenant_id = $tenant AND operation_id = $operation AND attributable = 1 AND release_key IS NULL;
                """, ct, ("$release", releaseKey), ("$tenant", tenant), ("$operation", operation)) == 1;

        public async ValueTask<bool> TryRecordReleaseAsync(ResourceReleaseRecord release, CancellationToken ct) =>
            await Execute(connection, transaction, """
                INSERT INTO resource_releases (tenant_id, operation_id, request_id, release_key, outcome, recorded_at)
                VALUES ($tenant, $operation, $request, $release, $outcome, $recorded)
                ON CONFLICT (tenant_id, operation_id) DO NOTHING;
                """, ct, ("$tenant", release.Tenant), ("$operation", release.OperationId),
                ("$request", release.RequestId), ("$release", release.ReleaseKey), ("$outcome", release.Outcome),
                ("$recorded", Stamp(release.RecordedAt))) == 1;
    }
}
