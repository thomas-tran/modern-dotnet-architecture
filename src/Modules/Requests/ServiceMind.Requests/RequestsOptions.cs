using Npgsql;
using ServiceMind.Requests.Domain;

namespace ServiceMind.Requests;

/// <summary>A reviewer grant: <paramref name="ReviewerId"/> may review the cases of <paramref name="Tenant"/>.</summary>
public sealed record RequestsReviewer(string Tenant, string ReviewerId);

/// <summary>The names a host's access policy evaluator needs to admit reviewers.</summary>
public static class RequestsAccess
{
    /// <summary>The Sinew policy approval declares in its <c>[Access]</c> attribute.</summary>
    public const string ReviewPolicy = "Requests.Review";

    /// <summary>The role claim a caller carries when they may review requests in some tenant.</summary>
    public const string ReviewerRole = "requests.reviewer";

    /// <summary>The Sinew policy that recording an internal training completion declares.</summary>
    public const string TrainingPolicy = "Requests.Training";

    /// <summary>The role claim of a training verifier, who records internal course completions.</summary>
    public const string TrainerRole = "requests.trainer";

    /// <summary>The role claim of an operator, who may read every case of their tenant.</summary>
    public const string OperatorRole = "requests.operator";
}

/// <summary>How a host configures the Requests module: one storage engine, reviewer grants and receipt retention.</summary>
public sealed class RequestsOptions
{
    internal string? SqlitePath { get; private set; }

    internal string? PostgreSqlConnectionString { get; private set; }

    internal NpgsqlDataSource? PostgreSqlDataSource { get; private set; }

    /// <summary>Reviewer grants recorded when the module initialises.</summary>
    public IList<RequestsReviewer> Reviewers { get; } = [];

    /// <summary>How long an approval receipt answers a retry with the same Idempotency-Key. One day by default.</summary>
    public TimeSpan ReceiptRetention { get; set; } = TimeSpan.FromDays(1);

    /// <summary>The schema of Sinew's PostgreSQL message store. A relay must read the same schema.</summary>
    public string MessagingSchema { get; set; } = "sinew";

    /// <summary>The service name in each envelope's source, <c>/services/{ServiceName}</c>.</summary>
    public string ServiceName { get; set; } = "servicemind-requests";

    /// <summary>The outbox shard count. It must equal the relay's <c>Shards</c> setting.</summary>
    public int OutboxShards { get; set; } = 1;

    /// <summary>How long a requester's grant lets an agent read their case. Ten minutes by default.</summary>
    public TimeSpan DelegationLifetime { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>How long an evidence challenge can be answered. Two minutes by default.</summary>
    public TimeSpan ChallengeLifetime { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>How long an internal training completion counts as current evidence. One hour by default.</summary>
    public TimeSpan InternalTrainingValidity { get; set; } = TimeSpan.FromHours(1);

    internal DatabaseReusePolicy? DatabaseReuse { get; private set; }

    /// <summary>
    /// Lets the named requesters reuse an existing development database for up to <paramref name="maximumDays"/>.
    /// Without this call every approved case receives a separate database and reuse is refused.
    /// </summary>
    public RequestsOptions AllowDatabaseReuse(int maximumDays, params string[] requesters)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumDays, 1);
        ArgumentNullException.ThrowIfNull(requesters);
        DatabaseReuse = new DatabaseReusePolicy(requesters.ToHashSet(StringComparer.Ordinal), maximumDays);
        return this;
    }

    /// <summary>Stores cases in one SQLite file: the reader labs, with no Docker.</summary>
    public RequestsOptions UseSqlite(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        (SqlitePath, PostgreSqlConnectionString, PostgreSqlDataSource) = (path, null, null);
        return this;
    }

    /// <summary>Stores cases in PostgreSQL. The module creates and disposes its own data source.</summary>
    public RequestsOptions UsePostgreSql(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        (SqlitePath, PostgreSqlConnectionString, PostgreSqlDataSource) = (null, connectionString, null);
        return this;
    }

    /// <summary>Stores cases in PostgreSQL through a data source the caller owns and disposes.</summary>
    public RequestsOptions UsePostgreSql(NpgsqlDataSource dataSource)
    {
        ArgumentNullException.ThrowIfNull(dataSource);
        (SqlitePath, PostgreSqlConnectionString, PostgreSqlDataSource) = (null, null, dataSource);
        return this;
    }
}
