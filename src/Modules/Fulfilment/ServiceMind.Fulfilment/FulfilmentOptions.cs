using Npgsql;

namespace ServiceMind.Fulfilment;

/// <summary>How a host configures the Fulfilment module: storage, retries, leases and the instruction consumer.</summary>
public sealed class FulfilmentOptions
{
    /// <summary>The consumer name of the instruction subscription. The inbox keeps one record per message and name.</summary>
    public const string ConsumerName = "fulfilment";

    /// <summary>The Sinew schema that holds the outbox and inbox on PostgreSQL. Default <c>sinew</c>.</summary>
    public string MessagingSchema { get; set; } = "sinew";

    /// <summary>The service name written into the envelopes Fulfilment stages.</summary>
    public string ServiceName { get; set; } = "servicemind-fulfilment";

    /// <summary>The outbox shard count, matching the relay's. Default 1.</summary>
    public int OutboxShards { get; set; } = 1;

    /// <summary>Provider attempts for one task before it stops retrying and needs attention. Default 8.</summary>
    public int MaxAttempts { get; set; } = 8;

    /// <summary>How long a worker holds a task it is working on. A crashed worker's lease expires after this.</summary>
    public TimeSpan LeaseDuration { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>The delay after the first failed attempt. It doubles with each attempt up to <see cref="RetryMaxDelay"/>.</summary>
    public TimeSpan RetryBaseDelay { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>The longest delay between attempts. Default five minutes.</summary>
    public TimeSpan RetryMaxDelay { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>How often a task waiting for training evidence asks Requests again. Default one second.</summary>
    public TimeSpan TrainingRecheck { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>How long the worker sleeps when it found no work. Default 250 milliseconds.</summary>
    public TimeSpan IdleDelay { get; set; } = TimeSpan.FromMilliseconds(250);

    internal string? SqlitePath { get; private set; }

    internal string? PostgreSqlConnectionString { get; private set; }

    internal NpgsqlDataSource? PostgreSqlDataSource { get; private set; }

    /// <summary>Stores jobs, tasks and staged messages in one SQLite file. For the demonstration profile.</summary>
    public FulfilmentOptions UseSqlite(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        SqlitePath = path;
        return this;
    }

    /// <summary>Stores jobs and tasks in the <c>fulfilment</c> schema and stages into Sinew's PostgreSQL outbox.</summary>
    public FulfilmentOptions UsePostgreSql(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        PostgreSqlConnectionString = connectionString;
        return this;
    }

    /// <summary>As <see cref="UsePostgreSql(string)"/>, over a data source the host owns.</summary>
    public FulfilmentOptions UsePostgreSql(NpgsqlDataSource dataSource)
    {
        ArgumentNullException.ThrowIfNull(dataSource);
        PostgreSqlDataSource = dataSource;
        return this;
    }

    internal TimeSpan RetryDelay(int attempts)
    {
        var factor = Math.Pow(2, Math.Clamp(attempts - 1, 0, 30));
        var delay = TimeSpan.FromTicks((long)Math.Min(RetryBaseDelay.Ticks * factor, RetryMaxDelay.Ticks));
        return delay < TimeSpan.Zero ? TimeSpan.Zero : delay;
    }
}
