using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using ServiceMind.Fulfilment.Contracts;
using ServiceMind.Fulfilment.Persistence;
using ServiceMind.Fulfilment.Persistence.PostgreSql;
using ServiceMind.Fulfilment.Persistence.Sqlite;
using ServiceMind.Fulfilment.Providers;
using ServiceMind.Fulfilment.Worker;
using ServiceMind.Requests.Contracts;
using Sinew;
using Sinew.Messaging;

namespace ServiceMind.Fulfilment;

/// <summary>
/// The only public entry points of the Fulfilment module. A host adds the module where the instruction consumer or the
/// reader runs, initialises its storage once, and adds the worker only where provider credentials live. Other modules
/// use ServiceMind.Fulfilment.Contracts.
/// </summary>
public static class FulfilmentModule
{
    /// <summary>
    /// Registers the instruction consumer's handlers, the storage adapter, the outbox stager and
    /// <see cref="IFulfilmentReader"/>. The host must also register <see cref="IRequestsReader"/>, normally by adding the
    /// Requests module.
    /// </summary>
    public static IServiceCollection AddFulfilmentModule(this IServiceCollection services,
        Action<FulfilmentOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var options = new FulfilmentOptions();
        configure(options);
        if (options.MaxAttempts < 1)
            throw new InvalidOperationException("Fulfilment needs at least one provider attempt.");
        if (options.LeaseDuration <= TimeSpan.Zero)
            throw new InvalidOperationException("The task lease must be positive.");

        services.AddSingleton(options);
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<FulfilmentOutbox>();
        services.AddSingleton<IFulfilmentStore>(provider => CreateStore(options,
            provider.GetRequiredService<TimeProvider>(), provider.GetRequiredService<FulfilmentOutbox>()));
        services.AddSingleton<IFulfilmentReader, FulfilmentReader>();
        services.AddSingleton(provider => new FulfilmentOperations(provider.GetRequiredService<IFulfilmentStore>(),
            provider.GetRequiredService<TimeProvider>()));
        services.TryAddSingleton<IProviderWorkGate, OpenProviderWorkGate>();
        services.AddSinew();
        services.AddFulfilmentFeaturesModule();
        return services;
    }

    /// <summary>Creates the tables if needed. Call once before the consumer or the worker starts.</summary>
    public static Task InitialiseFulfilmentModuleAsync(this IServiceProvider services, CancellationToken ct = default) =>
        services.GetRequiredService<IFulfilmentStore>().InitialiseAsync(ct).AsTask();

    /// <summary>
    /// Runs the task worker in this host with the provider <paramref name="provider"/> creates. Only the host that holds
    /// provider credentials calls this.
    /// </summary>
    public static IServiceCollection AddFulfilmentWorker(this IServiceCollection services,
        Func<IServiceProvider, IResourceProvider> provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        services.AddSingleton(provider);
        services.AddHostedService<FulfilmentWorker>();
        return services;
    }

    /// <summary>
    /// Registers the Fulfilment wire contracts, the resource outcomes on
    /// <see cref="FulfilmentDestinations.ResourceOutcomes"/>, with a Sinew messaging host that relays or consumes them.
    /// </summary>
    public static SinewMessagingBuilder AddFulfilmentContracts(this SinewMessagingBuilder messaging)
    {
        ArgumentNullException.ThrowIfNull(messaging);
        return messaging
            .AddContract(FulfilmentContractsJson.Default.ResourceProvisionedV1, FulfilmentDestinations.ResourceOutcomes,
                message => message.RequestId)
            .AddContract(FulfilmentContractsJson.Default.ResourceReleasedV1, FulfilmentDestinations.ResourceOutcomes,
                message => message.RequestId);
    }

    /// <summary>
    /// Subscribes the instruction consumer to the Requests instructions: fulfil, cancel and release. Pass
    /// <paramref name="useMessageStore"/> false only where the host has no Sinew store: the instructions are idempotent by
    /// key.
    /// </summary>
    public static SinewMessagingBuilder SubscribeFulfilmentInstructions(this SinewMessagingBuilder messaging,
        bool useMessageStore = true, Action<SubscriptionOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(messaging);
        return messaging.Subscribe(RequestsDestinations.Fulfilment, FulfilmentOptions.ConsumerName, subscription =>
        {
            subscription.UseMessageStore = useMessageStore;
            if (!useMessageStore)
                subscription.Dedupe = DedupeStrategies.HandlerIsIdempotent;
            configure?.Invoke(subscription);
        });
    }

    private static IFulfilmentStore CreateStore(FulfilmentOptions options, TimeProvider time, FulfilmentOutbox outbox)
    {
        if (options.SqlitePath is { } path)
            return new SqliteFulfilmentStore(path, options, outbox);
        if (options.PostgreSqlDataSource is { } shared)
            return new PostgreSqlFulfilmentStore(shared, ownsDataSource: false, time, options, outbox);
        if (options.PostgreSqlConnectionString is { } connectionString)
            return new PostgreSqlFulfilmentStore(NpgsqlDataSource.Create(connectionString), ownsDataSource: true, time,
                options, outbox);
        throw new InvalidOperationException("Configure the Fulfilment module with UseSqlite or UsePostgreSql.");
    }
}

/// <summary>Operator actions on Fulfilment that a host exposes behind its own authorisation.</summary>
public sealed class FulfilmentOperations
{
    private readonly IFulfilmentStore store;
    private readonly TimeProvider time;

    internal FulfilmentOperations(IFulfilmentStore store, TimeProvider time)
    {
        this.store = store;
        this.time = time;
    }

    /// <summary>Makes the request's created database due for release now. False when it has none that is ready.</summary>
    public async ValueTask<bool> AdvanceDatabaseExpiryAsync(string tenant, string requestId, CancellationToken ct) =>
        await store.AdvanceExpiryAsync(tenant, requestId, time.GetUtcNow(), ct);
}

/// <summary>The resource providers the module ships. The host picks one for its profile.</summary>
public static class FulfilmentProviders
{
    /// <summary>The demonstration simulator over a SQLite file. Call <see cref="ProviderSimulator.Initialise"/> first.</summary>
    public static ProviderSimulator Simulator(string file) => new(file);

    /// <summary>
    /// The integration profile's providers: the loopback provisioner fixture and the Moodle fixture. The result also
    /// reports course completion.
    /// </summary>
    public static IResourceProvider Integration(IConfiguration configuration) =>
        new IntegrationResourceProvider(configuration);

    /// <summary>
    /// The production providers: GitHub, Entra, Azure Virtual Desktop, Azure Database for PostgreSQL and Moodle, with the
    /// worker's managed identity. The result also reports course completion.
    /// </summary>
    public static IResourceProvider Azure(IConfiguration configuration) => new AzureResourceProvider(configuration);

    /// <summary>
    /// The HTTP provisioner, for deployments that delegate provisioning to one service. With
    /// <paramref name="integration"/> it accepts the loopback fixture over plain HTTP and sends no token.
    /// </summary>
    public static IResourceProvider HttpProvisioner(IConfiguration configuration, bool integration) =>
        new HttpResourceProvider(configuration, integration);
}
