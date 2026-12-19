using Azure.Identity;
using Npgsql;
using ServiceMind.Fulfilment;
using ServiceMind.Fulfilment.Contracts;
using ServiceMind.Requests;
using ServiceMind.Requests.Contracts;
using Sinew.Messaging;
using Sinew.Store.PostgreSql;
using Sinew.Transport.AzureServiceBus;
using Sinew.Transport.RabbitMq;

namespace ServiceMind.Demo;

/// <summary>
/// The worker's messaging in the integration and production profiles. Requests and Fulfilment stage their messages in
/// Sinew's PostgreSQL outbox in the same transaction as their own rows; Sinew's relay sends them, and each consumer
/// handles a message once, recorded in its inbox in the same transaction as its effect.
/// </summary>
internal static class BrokerMessaging
{
    public const string Schema = "servicemind_messages";
    // RabbitMQ entity names. A shared broker keeps them apart from other applications' queues and exchanges.
    private const string FulfilmentQueue = "servicemind-fulfilment";
    private const string ApprovalsFanOut = "servicemind-approvals";
    private const string ResourceOutcomesFanOut = "servicemind-resource-outcomes";

    public static void AddProductionMessaging(this IServiceCollection services, NpgsqlDataSource database,
        IConfiguration config, bool integration)
    {
        var azure = config["ServiceMind:ServiceBusNamespace"];
        var rabbit = config.GetConnectionString("RabbitMq");
        if (string.IsNullOrWhiteSpace(azure) == string.IsNullOrWhiteSpace(rabbit))
            throw new InvalidOperationException("Configure exactly one ServiceMind message transport.");
        // Registered before Sinew's host, so it starts before the relay. See FanOutQueues.
        if (string.IsNullOrWhiteSpace(azure)) services.AddHostedService<FanOutQueues>();
        services.AddSinewMessaging(messaging =>
        {
            messaging.ServiceName = "servicemind";
            messaging.UsePostgreSql(database, options => options.Schema = Schema);
            if (!string.IsNullOrWhiteSpace(azure))
            {
                var identity = config["ServiceMind:ManagedIdentityClientId"];
                var credential = string.IsNullOrWhiteSpace(identity)
                    ? new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned)
                    : new ManagedIdentityCredential(ManagedIdentityId.FromUserAssignedClientId(identity));
                messaging.UseAzureServiceBus(azure, credential, options =>
                {
                    // Entities named as infra/azure/messaging.bicep provisions them: the fulfilment queue, the approvals
                    // topic with the notifications and timeline subscriptions, and the resource-outcomes topic with the
                    // requests subscription.
                    options.Topology = ServiceBusTopologyMode.ExistingUnchecked;
                    options.Queue(RequestsDestinations.Fulfilment);
                    options.Topic(RequestsDestinations.Approvals);
                    options.Topic(FulfilmentDestinations.ResourceOutcomes);
                    options.Subscription(RequestsDestinations.Approvals, MessageRoutes.Timeline);
                    options.Subscription(RequestsDestinations.Approvals, MessageRoutes.Notifications);
                    options.Subscription(FulfilmentDestinations.ResourceOutcomes, MessageRoutes.Requests);
                });
            }
            else
            {
                if (!integration && !rabbit!.StartsWith("amqps://", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("The production RabbitMQ connection must use TLS.");
                messaging.UseRabbitMq(new Uri(rabbit!), options =>
                {
                    options.QueueType = integration ? RabbitMqQueueType.Classic : RabbitMqQueueType.Quorum;
                    options.Topology = integration ? RabbitMqTopologyMode.CreateMissing : RabbitMqTopologyMode.Existing;
                    // Fulfilment's instructions have one consumer. Approvals and resource outcomes are published: each
                    // consumer reads its own queue bound to the exchange.
                    options.Queue(RequestsDestinations.Fulfilment, FulfilmentQueue);
                    options.Exchange(RequestsDestinations.Approvals, ApprovalsFanOut);
                    options.Exchange(FulfilmentDestinations.ResourceOutcomes, ResourceOutcomesFanOut);
                });
            }

            messaging.AddRequestsContracts();
            messaging.AddFulfilmentContracts();
            messaging.SubscribeFulfilmentInstructions(configure: ConfigureSubscription);
            messaging.Subscribe(RequestsDestinations.Approvals, MessageRoutes.Timeline, ConfigureSubscription);
            messaging.Subscribe(RequestsDestinations.Approvals, MessageRoutes.Notifications, ConfigureSubscription);
            messaging.SubscribeResourceOutcomes(ConfigureSubscription);
            messaging.UseHost();
        });
    }

    private static void ConfigureSubscription(SubscriptionOptions options)
    {
        options.MaxInFlight = 4;
        options.QuarantineRejected = true;
    }

    /// <summary>
    /// RabbitMQ drops a message published to a fan-out exchange that has no queue bound yet, and Sinew starts its relay
    /// before its receivers. An approval or resource outcome staged before the worker's first start would reach no
    /// consumer. This service
    /// creates each fan-out consumer's receiver once, which declares and binds its queue (or, with existing topology,
    /// checks it), and disposes it unstarted: nothing is delivered before a receiver starts.
    /// </summary>
    private sealed class FanOutQueues(ITransport transport) : IHostedService
    {
        private static readonly (string Source, string Consumer)[] Consumers =
        [
            (RequestsDestinations.Approvals, MessageRoutes.Timeline),
            (RequestsDestinations.Approvals, MessageRoutes.Notifications),
            (FulfilmentDestinations.ResourceOutcomes, MessageRoutes.Requests)
        ];

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            foreach (var (source, consumer) in Consumers)
            {
                var receiver = await transport.CreateReceiverAsync(
                    new SubscriptionDescriptor { Subscription = consumer, Source = source }, Unstarted.Instance,
                    cancellationToken);
                await receiver.DisposeAsync();
            }
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class Unstarted : IMessageSink
    {
        public static readonly Unstarted Instance = new();

        public ValueTask<SettlementDecision> OnMessageAsync(IncomingEnvelope envelope, CancellationToken ct) =>
            throw new InvalidOperationException("A receiver created only to declare its queue never starts.");
    }
}
