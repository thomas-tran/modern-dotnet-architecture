using Npgsql;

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
