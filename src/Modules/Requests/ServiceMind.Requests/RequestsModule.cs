using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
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
        services.AddSinew();
        services.AddRequestsFeaturesModule();
        return services;
    }

    /// <summary>Creates the tables if needed and records the configured reviewer grants. Call once before serving.</summary>
    public static Task InitialiseRequestsModuleAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        var options = services.GetRequiredService<RequestsOptions>();
        return services.GetRequiredService<IRequestsStore>().InitialiseAsync(options.Reviewers.ToArray(), ct).AsTask();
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
            .AddContract(RequestsContractsJson.Default.CancelOperationV1, RequestsDestinations.Fulfilment, m => m.RequestId);
    }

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
