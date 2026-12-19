using Npgsql;
using ServiceMind.Requests.Domain;
using Sinew.Messaging;
using Sinew.Store.PostgreSql;

namespace ServiceMind.Requests.Persistence.PostgreSql;

/// <summary>
/// The resource outcomes Fulfilment reports. The <c>requests</c> consumer's unit of work joins the Sinew consumer
/// transaction, so the inbox record, the recorded outcome, any case transition and any staged release commit together.
/// </summary>
internal sealed partial class PostgreSqlRequestsStore
{
    public async ValueTask<IRequestsUnitOfWork> JoinAsync(IStoreTransaction? delivery, CancellationToken ct) =>
        delivery is PostgreSqlStoreTransaction joined
            ? new UnitOfWork(joined.Connection, joined.Transaction, messages.Join(joined.Connection, joined.Transaction),
                owned: false)
            : await BeginAsync(ct);

    public async ValueTask<CaseResources> ReadResourcesAsync(string tenant, string id, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var outcomes = await ReadOutcomes(connection, null, tenant, id, ct);
        await using var command = Command(connection, null, """
            SELECT request_id, operation_id, release_key, outcome, recorded_at FROM requests.resource_releases
            WHERE tenant_id = @tenant AND request_id = @request
            ORDER BY recorded_at, operation_id;
            """, ("tenant", tenant), ("request", id));
        await using var reader = await command.ExecuteReaderAsync(ct);
        var releases = new List<ResourceReleaseRecord>();
        while (await reader.ReadAsync(ct))
            releases.Add(new ResourceReleaseRecord(tenant, reader.GetString(0), reader.GetString(1), reader.GetString(2),
                reader.GetString(3), reader.GetFieldValue<DateTimeOffset>(4)));
        return new CaseResources(outcomes, releases);
    }

    private const string OutcomeColumns = """
        request_id, review_revision, operation_id, task, reference, attributable, accepted, reason, release_key,
        recorded_at
        """;

    private static async Task<IReadOnlyList<ResourceOutcomeRecord>> ReadOutcomes(NpgsqlConnection connection,
        NpgsqlTransaction? transaction, string tenant, string id, CancellationToken ct)
    {
        await using var command = Command(connection, transaction, $"""
            SELECT {OutcomeColumns} FROM requests.resource_outcomes
            WHERE tenant_id = @tenant AND request_id = @request
            ORDER BY recorded_at, operation_id;
            """, ("tenant", tenant), ("request", id));
        await using var reader = await command.ExecuteReaderAsync(ct);
        var outcomes = new List<ResourceOutcomeRecord>();
        while (await reader.ReadAsync(ct))
            outcomes.Add(ReadOutcome(tenant, reader));
        return outcomes;
    }

    private static ResourceOutcomeRecord ReadOutcome(string tenant, NpgsqlDataReader reader) =>
        new(tenant, reader.GetString(0), reader.GetInt32(1), reader.GetString(2), reader.GetString(3),
            reader.GetString(4), reader.GetBoolean(5), reader.GetBoolean(6),
            reader.IsDBNull(7) ? null : reader.GetString(7),
            reader.IsDBNull(8) ? null : reader.GetString(8),
            reader.GetFieldValue<DateTimeOffset>(9));

    // One row per task operation Fulfilment reported, accepted or not, and one per release it confirmed.
    private const string OutcomeSchema = """
        CREATE TABLE IF NOT EXISTS requests.resource_outcomes (
            tenant_id       text        NOT NULL,
            operation_id    text        NOT NULL,
            request_id      text        NOT NULL,
            review_revision integer     NOT NULL,
            task            text        NOT NULL,
            reference       text        NOT NULL,
            attributable    boolean     NOT NULL,
            accepted        boolean     NOT NULL,
            reason          text        NULL,
            release_key     text        NULL,
            recorded_at     timestamptz NOT NULL,
            PRIMARY KEY (tenant_id, operation_id),
            FOREIGN KEY (tenant_id, request_id) REFERENCES requests.cases (tenant_id, request_id)
        );
        CREATE INDEX IF NOT EXISTS resource_outcomes_case ON requests.resource_outcomes (tenant_id, request_id);
        CREATE TABLE IF NOT EXISTS requests.resource_releases (
            tenant_id    text        NOT NULL,
            operation_id text        NOT NULL,
            request_id   text        NOT NULL,
            release_key  text        NOT NULL,
            outcome      text        NOT NULL,
            recorded_at  timestamptz NOT NULL,
            PRIMARY KEY (tenant_id, operation_id)
        );
        """;

    private sealed partial class UnitOfWork
    {
        // FOR UPDATE holds the case row until commit. Under READ COMMITTED each later statement sees what a transaction
        // that held the row before this one committed.
        public async ValueTask<RequestCase?> LockAsync(string tenant, string id, CancellationToken ct) =>
            await Scalar(connection, transaction, """
                SELECT 1 FROM requests.cases WHERE tenant_id = @tenant AND request_id = @request FOR UPDATE;
                """, ct, ("tenant", tenant), ("request", id)) is null
                ? null
                : await Find(connection, transaction, tenant, id, ct);

        public async ValueTask<bool> HasCurrentTrainingAsync(RequestCase saved, DateTimeOffset now,
            CancellationToken ct) =>
            await Scalar(connection, transaction, """
                SELECT 1 FROM requests.evidence_receipts
                WHERE tenant_id = @tenant AND request_id = @request AND review_revision = @revision
                  AND subject_id = @subject AND expires_at > @now;
                """, ct, ("tenant", saved.Tenant), ("request", saved.Id), ("revision", saved.Revision),
                ("subject", saved.Requester), ("now", now)) is not null;

        public async ValueTask<bool> TryMoveAsync(string tenant, string id, int expected, string from, string to,
            CancellationToken ct) =>
            await Execute(connection, transaction, """
                UPDATE requests.cases SET state = @to
                WHERE tenant_id = @tenant AND request_id = @request AND state = @from AND review_revision = @expected;
                """, ct, ("to", to), ("tenant", tenant), ("request", id), ("from", from), ("expected", expected)) == 1;

        public async ValueTask<ResourceOutcomeRecord?> FindOutcomeAsync(string tenant, string operation,
            CancellationToken ct)
        {
            await using var command = Command(connection, transaction, $"""
                SELECT {OutcomeColumns} FROM requests.resource_outcomes
                WHERE tenant_id = @tenant AND operation_id = @operation;
                """, ("tenant", tenant), ("operation", operation));
            await using var reader = await command.ExecuteReaderAsync(ct);
            return await reader.ReadAsync(ct) ? ReadOutcome(tenant, reader) : null;
        }

        public async ValueTask<IReadOnlyList<ResourceOutcomeRecord>> ListOutcomesAsync(string tenant, string id,
            CancellationToken ct) =>
            await ReadOutcomes(connection, transaction, tenant, id, ct);

        public async ValueTask<bool> TryRecordOutcomeAsync(ResourceOutcomeRecord outcome, CancellationToken ct) =>
            await Execute(connection, transaction, """
                INSERT INTO requests.resource_outcomes (tenant_id, operation_id, request_id, review_revision, task,
                    reference, attributable, accepted, reason, release_key, recorded_at)
                VALUES (@tenant, @operation, @request, @revision, @task, @reference, @attributable, @accepted, @reason,
                    @release, @recorded)
                ON CONFLICT (tenant_id, operation_id) DO NOTHING;
                """, ct, ("tenant", outcome.Tenant), ("operation", outcome.OperationId), ("request", outcome.RequestId),
                ("revision", outcome.Revision), ("task", outcome.Task), ("reference", outcome.Reference),
                ("attributable", outcome.Attributable), ("accepted", outcome.Accepted), ("reason", outcome.Reason),
                ("release", outcome.ReleaseKey), ("recorded", outcome.RecordedAt)) == 1;

        public async ValueTask<bool> TryMarkReleaseAsync(string tenant, string operation, string releaseKey,
            CancellationToken ct) =>
            await Execute(connection, transaction, """
                UPDATE requests.resource_outcomes SET release_key = @release
                WHERE tenant_id = @tenant AND operation_id = @operation AND attributable AND release_key IS NULL;
                """, ct, ("release", releaseKey), ("tenant", tenant), ("operation", operation)) == 1;

        public async ValueTask<bool> TryRecordReleaseAsync(ResourceReleaseRecord release, CancellationToken ct) =>
            await Execute(connection, transaction, """
                INSERT INTO requests.resource_releases (tenant_id, operation_id, request_id, release_key, outcome,
                    recorded_at)
                VALUES (@tenant, @operation, @request, @release, @outcome, @recorded)
                ON CONFLICT (tenant_id, operation_id) DO NOTHING;
                """, ct, ("tenant", release.Tenant), ("operation", release.OperationId), ("request", release.RequestId),
                ("release", release.ReleaseKey), ("outcome", release.Outcome), ("recorded", release.RecordedAt)) == 1;
    }
}
