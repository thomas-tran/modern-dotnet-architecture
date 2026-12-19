using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using ServiceMind.Fulfilment.Contracts;
using ServiceMind.Requests.Consumers;
using ServiceMind.Requests.Contracts;
using ServiceMind.Requests.Features;
using ServiceMind.Requests.Persistence;
using ServiceMind.Requests.Persistence.PostgreSql;
using ServiceMind.Requests.Persistence.Sqlite;
using Sinew;
using Sinew.Messaging;

namespace ServiceMind.Requests;

/// <summary>
/// The only public entry points of the Requests module. A host adds the module, initialises its storage once at start,
/// maps its endpoints and supplies the caller context. Other modules use ServiceMind.Requests.Contracts.
/// </summary>
public static class RequestsModule
{
    /// <summary>Registers the Requests handlers, their storage adapter and the outbox stager.</summary>
    public static IServiceCollection AddRequestsModule(this IServiceCollection services, Action<RequestsOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var options = new RequestsOptions();
        configure(options);
        if (options.ReceiptRetention <= TimeSpan.Zero)
            throw new InvalidOperationException("Receipt retention must be positive.");

        services.AddSingleton(options);
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<RequestsOutbox>();
        services.AddSingleton<IRequestsStore>(provider => CreateStore(options, provider.GetRequiredService<TimeProvider>()));
        services.TryAddSingleton<IRequesterProfiles, DefaultRequesterProfiles>();
        services.TryAddSingleton<ITrainingAssignments, AssumedTrainingAssignments>();
        services.TryAddSingleton<IEvidenceVerifier, NoEvidenceVerifier>();
        services.AddSingleton<IRequestsReader, RequestsReader>();
        services.AddScoped(provider => new RequestsOperations(provider.GetRequiredService<IDispatcher>(),
            provider.GetRequiredService<IRequestsStore>(), provider.GetRequiredService<ICallerContextAccessor>(),
            provider.GetRequiredService<TimeProvider>()));
        services.AddSinew();
        services.AddRequestsFeaturesModule();
        // A host without a Sinew consumer host, such as the demonstration profile's relay, delivers the outcomes here.
        services.AddScoped<IEventHandler<ResourceProvisionedV1>>(provider => provider.GetRequiredService<ResourceOutcomes>());
        services.AddScoped<IEventHandler<ResourceReleasedV1>>(provider => provider.GetRequiredService<ResourceOutcomes>());
        return services;
    }

    /// <summary>Creates the tables if needed and records the configured reviewer grants. Call once before serving.</summary>
    public static Task InitialiseRequestsModuleAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        var options = services.GetRequiredService<RequestsOptions>();
        return services.GetRequiredService<IRequestsStore>().InitialiseAsync(options.Reviewers.ToArray(), ct).AsTask();
    }

    /// <summary>
    /// Runs the training completion poller in this host. Register an <see cref="ITrainingCompletionSource"/> and, when
    /// Fulfilment assigns the course, an <see cref="ITrainingAssignments"/>. Only the host that holds the learning
    /// system's credentials should call this.
    /// </summary>
    public static IServiceCollection AddRequestsTrainingPoller(this IServiceCollection services)
    {
        services.AddHostedService<TrainingCompletionPoller>();
        return services;
    }

    /// <summary>Maps the five operations under <c>/requests</c>. The host adds its caller adapter to the returned group.</summary>
    public static RouteGroupBuilder MapRequestsEndpoints(this IEndpointRouteBuilder endpoints) =>
        RequestsEndpoints.Map(endpoints);

    /// <summary>Registers the Requests wire contracts with a Sinew messaging host that relays or consumes them.</summary>
    public static SinewMessagingBuilder AddRequestsContracts(this SinewMessagingBuilder messaging)
    {
        ArgumentNullException.ThrowIfNull(messaging);
        return messaging
            .AddContract(RequestsContractsJson.Default.FulfilRequestV1, RequestsDestinations.Fulfilment, m => m.RequestId)
            .AddContract(RequestsContractsJson.Default.RequestApprovedV1, RequestsDestinations.Approvals, m => m.RequestId)
            .AddContract(RequestsContractsJson.Default.CancelOperationV1, RequestsDestinations.Fulfilment, m => m.RequestId)
            .AddContract(RequestsContractsJson.Default.ReleaseResourceV1, RequestsDestinations.Fulfilment, m => m.RequestId);
    }

    /// <summary>
    /// Subscribes the <c>requests</c> consumer to Fulfilment's resource outcomes on
    /// <see cref="FulfilmentDestinations.ResourceOutcomes"/>. The host registers their contracts with
    /// <c>AddFulfilmentContracts</c>. With the message store, each outcome's inbox record commits with its effect.
    /// </summary>
    public static SinewMessagingBuilder SubscribeResourceOutcomes(this SinewMessagingBuilder messaging,
        Action<SubscriptionOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(messaging);
        return messaging.Subscribe(FulfilmentDestinations.ResourceOutcomes, ResourceOutcomes.ConsumerName, configure);
    }

    /// <summary>The name of the consumer that receives the resource outcomes.</summary>
    public const string OutcomesConsumer = ResourceOutcomes.ConsumerName;

    private static IRequestsStore CreateStore(RequestsOptions options, TimeProvider time)
    {
        if (options.SqlitePath is { } path)
            return new SqliteRequestsStore(path);
        if (options.PostgreSqlDataSource is { } shared)
            return new PostgreSqlRequestsStore(shared, ownsDataSource: false, time, options.MessagingSchema);
        if (options.PostgreSqlConnectionString is { } connectionString)
            return new PostgreSqlRequestsStore(NpgsqlDataSource.Create(connectionString), ownsDataSource: true, time,
                options.MessagingSchema);
        throw new InvalidOperationException("Configure the Requests module with UseSqlite or UsePostgreSql.");
    }
}
