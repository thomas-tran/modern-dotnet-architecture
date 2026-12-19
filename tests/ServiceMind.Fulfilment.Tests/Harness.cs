using System.Security.Claims;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using ServiceMind.Fulfilment.Consumers;
using ServiceMind.Fulfilment.Persistence;
using ServiceMind.Fulfilment.Persistence.Sqlite;
using ServiceMind.Fulfilment.Worker;
using ServiceMind.Requests.Contracts;
using Sinew;
using Sinew.Messaging;
using Sinew.Store.PostgreSql;

namespace ServiceMind.Fulfilment.Tests;

/// <summary>The workload caller Sinew sets for a delivery to the fulfilment consumer.</summary>
internal sealed record Delivery(string Tenant, string Consumer = FulfilmentOptions.ConsumerName) : ICallerContext
{
    public CallerKind Kind => CallerKind.Workload;

    public string? UserId => null;

    public string? ServiceId => "consumer:" + Consumer;

    public DateTimeOffset? Deadline => null;

    public string? ActingFor => null;

    public IReadOnlyList<Claim> Claims => [];
}

/// <summary>Requests' answers, set by each test.</summary>
internal sealed class StubRequests : IRequestsReader
{
    public bool Approved { get; set; } = true;

    public bool Contractor { get; set; }

    public bool TrainingCurrent { get; set; }

    public ValueTask<RequestStartFacts?> CheckStartAsync(string tenant, string requestId, int revision,
        CancellationToken ct) =>
        ValueTask.FromResult<RequestStartFacts?>(
            new RequestStartFacts(Approved, "maya", Contractor, false, 3, TrainingCurrent));
}

/// <summary>An in-memory provider keyed by operation, with scripted failures and lost replies.</summary>
internal sealed class ScriptedProvider : IResourceProvider
{
    private readonly Dictionary<string, ProviderResult> effects = [];

    public int Applies { get; private set; }

    public int Releases { get; private set; }

    /// <summary>Runs while the provider call is in flight, before it answers: for example, a cancellation arriving.</summary>
    public Func<TaskWork, Task>? DuringApply { get; set; }

    public int FailNext { get; set; }

    /// <summary>Task kinds whose every call fails.</summary>
    public HashSet<string> Broken { get; } = [];

    public bool LoseNextReply { get; set; }

    public HashSet<string> Shared { get; } = ["repository"];

    public Task<ProviderResult?> Find(TaskWork work, CancellationToken ct)
    {
        Fail(work);
        return Task.FromResult(effects.GetValueOrDefault(work.Task.Operation));
    }

    public async Task<ProviderResult> Apply(TaskWork work, CancellationToken ct)
    {
        Fail(work);
        Applies++;
        var attributable = !Shared.Contains(work.Task.Kind) && work.Task.Kind != "training";
        var result = new ProviderResult(work.Task.Operation, $"{work.Task.Kind}-{Applies}", attributable, false);
        effects[work.Task.Operation] = result;
        if (DuringApply is { } during)
            await during(work);
        if (LoseNextReply)
        {
            LoseNextReply = false;
            throw new ProviderReplyLostException();
        }

        return result;
    }

    public Task Release(TaskWork work, CancellationToken ct)
    {
        Fail(work);
        var held = effects[work.Task.Operation];
        if (held.Reference != work.Task.Reference)
            throw new InvalidDataException("Release must name the exact resource.");
        Releases++;
        effects[work.Task.Operation] = held with { Released = true };
        return Task.CompletedTask;
    }

    private void Fail(TaskWork work)
    {
        if (Broken.Contains(work.Task.Kind))
            throw new HttpRequestException("The provider is unavailable.");
        if (FailNext <= 0)
            return;
        FailNext--;
        throw new HttpRequestException("The provider is unavailable.");
    }
}

/// <summary>A message the module staged: its wire name, its message ID and its payload.</summary>
internal sealed record Staged(string Type, string Id, JsonElement Payload);

/// <summary>One engine: how to configure the module, how to read what it staged and how to stage beside it.</summary>
public abstract class Engine : IAsyncDisposable
{
    internal abstract void Configure(FulfilmentOptions options);

    /// <summary>The messages staged so far, in staging order.</summary>
    internal abstract Task<IReadOnlyList<Staged>> MessagesAsync(CancellationToken ct);

    /// <summary>Runs <paramref name="stage"/> in its own committed transaction on the module's outbox.</summary>
    internal abstract Task StageAsync(Func<IStoreTransaction, ValueTask> stage, CancellationToken ct);

    public abstract ValueTask DisposeAsync();

    private protected static Staged Read(string type, string id, byte[] payload) =>
        new(type, id, JsonDocument.Parse(payload).RootElement.Clone());
}

public sealed class SqliteEngine : Engine
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), $"servicemind-fulfilment-{Guid.NewGuid():N}");

    private string FilePath => Path.Combine(folder, "fulfilment.db");

    internal override void Configure(FulfilmentOptions options) => options.UseSqlite(FilePath);

    internal override async Task<IReadOnlyList<Staged>> MessagesAsync(CancellationToken ct)
    {
        await using var connection = new SqliteConnection($"Data Source={FilePath}");
        await connection.OpenAsync(ct);
        await using var command = new SqliteCommand(
            "SELECT message_type, message_id, payload FROM outbox ORDER BY sequence;", connection);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var messages = new List<Staged>();
        while (await reader.ReadAsync(ct))
            messages.Add(Read(reader.GetString(0), reader.GetString(1), (byte[])reader[2]));
        return messages;
    }

    internal override async Task StageAsync(Func<IStoreTransaction, ValueTask> stage, CancellationToken ct)
    {
        await using var connection = new SqliteConnection($"Data Source={FilePath}");
        await connection.OpenAsync(ct);
        await using var transaction = connection.BeginTransaction(deferred: false);
        await stage(new SqliteOutboxTransaction(connection, transaction));
        await transaction.CommitAsync(ct);
    }

    public override ValueTask DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
        return ValueTask.CompletedTask;
    }
}

public sealed class PostgreSqlEngine(string connectionString) : Engine
{
    public NpgsqlDataSource DataSource { get; } = NpgsqlDataSource.Create(connectionString);

    internal override void Configure(FulfilmentOptions options) => options.UsePostgreSql(DataSource);

    internal override async Task<IReadOnlyList<Staged>> MessagesAsync(CancellationToken ct)
    {
        await using var connection = await DataSource.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand(
            "SELECT message_type, message_id, payload FROM sinew.outbox ORDER BY sequence;", connection);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var messages = new List<Staged>();
        while (await reader.ReadAsync(ct))
            messages.Add(Read(reader.GetString(0), reader.GetString(1), (byte[])reader[2]));
        return messages;
    }

    internal override async Task StageAsync(Func<IStoreTransaction, ValueTask> stage, CancellationToken ct)
    {
        var store = new PostgreSqlMessageStore(DataSource, TimeProvider.System, new PostgreSqlStoreOptions());
        await using var connection = await DataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await stage(store.Join(connection, transaction));
        await transaction.CommitAsync(ct);
    }

    public override async ValueTask DisposeAsync() => await DataSource.DisposeAsync();
}

/// <summary>The module wired as a worker host wires it, with a fake clock, a scripted provider and stub Requests.</summary>
internal sealed class FulfilmentHost : IAsyncDisposable
{
    private readonly ServiceProvider services;

    private FulfilmentHost(ServiceProvider services) => this.services = services;

    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 19, 9, 30, 0, TimeSpan.Zero));

    public ScriptedProvider Provider { get; } = new();

    public StubRequests Requests { get; } = new();

    public IServiceProvider Services => services;

    public static async Task<FulfilmentHost> StartAsync(Engine engine, CancellationToken ct,
        Action<FulfilmentOptions>? configure = null)
    {
        FulfilmentHost? host = null;
        var collection = new ServiceCollection();
        collection.AddLogging();
        collection.AddSingleton<TimeProvider>(_ => host!.Time);
        collection.AddSingleton<IRequestsReader>(_ => host!.Requests);
        collection.AddSingleton<IResourceProvider>(_ => host!.Provider);
        // A Sinew messaging host registers this; the consumer reads the delivery transaction from it.
        collection.AddScoped<StoreTransactionAccessor>();
        collection.AddFulfilmentModule(options =>
        {
            engine.Configure(options);
            options.MaxAttempts = 3;
            configure?.Invoke(options);
        });
        host = new FulfilmentHost(collection.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true }));
        await host.services.InitialiseFulfilmentModuleAsync(ct);
        return host;
    }

    public FulfilmentWorker Worker() => new(services.GetRequiredService<IFulfilmentStore>(), Provider, Requests,
        services.GetRequiredService<IProviderWorkGate>(), services.GetRequiredService<FulfilmentOptions>(), Time,
        NullLogger<FulfilmentWorker>.Instance);

    public Task DeliverAsync<T>(T message, IStoreTransaction? transaction = null, string tenant = "inventory")
        where T : IEvent => DeliverAsync(message, new Delivery(tenant), transaction);

    public async Task DeliverAsync<T>(T message, ICallerContext caller, IStoreTransaction? transaction = null)
        where T : IEvent
    {
        await using var scope = services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<ICallerContextAccessor>().Set(caller);
        using var joined = transaction is null
            ? null
            : scope.ServiceProvider.GetRequiredService<StoreTransactionAccessor>().Use(transaction);
        // Sinew registers the handler as its concrete type and routes the event to it; call it the same way.
        var handler = (IEventHandler<T>)(object)scope.ServiceProvider.GetRequiredService<FulfilmentInstructions>();
        await handler.HandleAsync(message, TestContext.Current.CancellationToken);
    }

    /// <summary>Runs the worker until it finds nothing to do, at most <paramref name="limit"/> steps.</summary>
    public async Task<int> DrainAsync(int limit = 50)
    {
        var worker = Worker();
        var steps = 0;
        while (steps < limit && await worker.RunOnceAsync(TestContext.Current.CancellationToken))
            steps++;
        return steps;
    }

    public async Task<Contracts.FulfilmentJob> JobAsync(string id = "R42") =>
        (await services.GetRequiredService<Contracts.IFulfilmentReader>()
            .ReadJobAsync("inventory", id, TestContext.Current.CancellationToken))!;

    public async Task<Dictionary<string, string>> StatesAsync(string id = "R42") =>
        (await JobAsync(id)).Tasks.ToDictionary(task => task.Kind, task => task.State);

    public async Task<Contracts.FulfilmentTask> TaskAsync(string kind, string id = "R42") =>
        (await JobAsync(id)).Tasks.Single(task => task.Kind == kind);

    /// <summary>The activities recorded so far, oldest first.</summary>
    public async Task<IReadOnlyList<string>> ActivitiesAsync(string id = "R42") =>
        [
            .. (await services.GetRequiredService<Contracts.IFulfilmentReader>()
                .ReadActivityAsync("inventory", id, TestContext.Current.CancellationToken))
                .Reverse().Select(item => item.Activity)
        ];

    public async ValueTask DisposeAsync() => await services.DisposeAsync();
}
