using System.Text.Json.Serialization;
using Azure.Identity;
using Npgsql;
using Sinew;
using Sinew.Messaging;
using Sinew.Store.PostgreSql;
using Sinew.Transport.AzureServiceBus;
using Sinew.Transport.RabbitMq;

namespace ServiceMind.Demo;

[Message("servicemind.plan-launch", Version = 1)]
public sealed record LaunchPlanDelivery(string SourceId) : IIntegrationEvent;

[Message("servicemind.timeline-entry", Version = 1)]
public sealed record TimelineDelivery(string SourceId) : IIntegrationEvent;

[Message("servicemind.notification", Version = 1)]
public sealed record NotificationDelivery(string SourceId) : IIntegrationEvent;

[JsonSerializable(typeof(LaunchPlanDelivery))]
[JsonSerializable(typeof(TimelineDelivery))]
[JsonSerializable(typeof(NotificationDelivery))]
internal sealed partial class BrokerJson : JsonSerializerContext;

public sealed class LaunchPlanConsumer(DemoStore store, StoreTransactionAccessor transactions,
    ICallerContextAccessor caller) : IEventHandler<LaunchPlanDelivery>
{
    public ValueTask HandleAsync(LaunchPlanDelivery message, CancellationToken ct) =>
        BrokerDelivery.Handle(store, transactions, caller, message.SourceId, BrokerMessaging.Coordinator);
}

public sealed class TimelineConsumer(DemoStore store, StoreTransactionAccessor transactions,
    ICallerContextAccessor caller) : IEventHandler<TimelineDelivery>
{
    public ValueTask HandleAsync(TimelineDelivery message, CancellationToken ct) =>
        BrokerDelivery.Handle(store, transactions, caller, message.SourceId, BrokerMessaging.Timeline);
}

public sealed class NotificationConsumer(DemoStore store, StoreTransactionAccessor transactions,
    ICallerContextAccessor caller) : IEventHandler<NotificationDelivery>
{
    public ValueTask HandleAsync(NotificationDelivery message, CancellationToken ct) =>
        BrokerDelivery.Handle(store, transactions, caller, message.SourceId, BrokerMessaging.Notifications);
}

internal static class BrokerDelivery
{
    public static ValueTask Handle(DemoStore store, StoreTransactionAccessor transactions,
        ICallerContextAccessor caller, string sourceId, string consumer)
    {
        if (caller.Current is not { Kind: CallerKind.Workload, Tenant: { Length: > 0 } tenant } actor
            || actor.ServiceId != "consumer:" + consumer
            || transactions.Current is not PostgreSqlStoreTransaction transaction)
            throw new InvalidOperationException("Expected a scoped broker delivery in its PostgreSQL inbox transaction.");

        store.ConsumeBrokerDelivery(transaction, tenant, sourceId, consumer);
        return ValueTask.CompletedTask;
    }
}

internal static class BrokerMessaging
{
    public const string Schema = "servicemind_messages";
    public const string Coordinator = "coordinator";
    public const string Timeline = "timeline";
    public const string Notifications = "notifications";
    private const string WorkQueue = "servicemind-plan-work";
    private const string TimelineQueue = "servicemind-plan-timeline";
    private const string NotificationQueue = "servicemind-plan-notifications";

    public static void AddProductionMessaging(this IServiceCollection services, NpgsqlDataSource database,
        IConfiguration config, bool integration)
    {
        var azure = config["ServiceMind:ServiceBusNamespace"];
        var rabbit = config.GetConnectionString("RabbitMq");
        if (string.IsNullOrWhiteSpace(azure) == string.IsNullOrWhiteSpace(rabbit))
            throw new InvalidOperationException("Configure exactly one ServiceMind message transport.");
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
                    options.Topology = ServiceBusTopologyMode.ExistingUnchecked;
                    options.Queue(WorkQueue);
                    options.Queue(TimelineQueue);
                    options.Queue(NotificationQueue);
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
                    options.Queue(WorkQueue);
                    options.Queue(TimelineQueue);
                    options.Queue(NotificationQueue);
                });
            }

            messaging.AddContract(BrokerJson.Default.LaunchPlanDelivery, WorkQueue);
            messaging.AddContract(BrokerJson.Default.TimelineDelivery, TimelineQueue);
            messaging.AddContract(BrokerJson.Default.NotificationDelivery, NotificationQueue);
            messaging.Subscribe(WorkQueue, Coordinator, ConfigureSubscription);
            messaging.Subscribe(TimelineQueue, Timeline, ConfigureSubscription);
            messaging.Subscribe(NotificationQueue, Notifications, ConfigureSubscription);
            messaging.UseHost();
        });
        services.AddHostedService<OutboxTransfer>();
    }

    private static void ConfigureSubscription(SubscriptionOptions options)
    {
        options.MaxInFlight = 4;
        options.QuarantineRejected = true;
    }
}

internal sealed class OutboxTransfer(NpgsqlDataSource database, PostgreSqlMessageStore store, MessageStager stager,
    ILogger<OutboxTransfer> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                for (var count = 0; count < 24 && await TransferOne(stoppingToken); count++) { }
            }
            catch (NpgsqlException error) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogWarning("Outbox transfer will retry after a PostgreSQL error ({Category}).", error.GetType().Name);
            }
            await Task.Delay(TimeSpan.FromMilliseconds(350), stoppingToken);
        }
    }

    private async Task<bool> TransferOne(CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        ApplicationMessage item;
        await using (var select = new NpgsqlCommand("""
            SELECT seq,id,tenant,plan,kind FROM outbox
            WHERE relayed IS NULL ORDER BY seq LIMIT 1 FOR UPDATE SKIP LOCKED
            """, connection, transaction))
        await using (var rows = await select.ExecuteReaderAsync(ct))
        {
            if (!await rows.ReadAsync(ct)) return false;
            item = new(rows.GetInt64(0), rows.GetString(1), rows.GetString(2), rows.GetString(3), rows.GetString(4));
        }

        // The application intent and Sinew rows share PostgreSQL. Handoff and recipient creation commit together.
        await using var joined = store.Join(connection, transaction);
        var session = new Sql.Session(connection, transaction);
        foreach (var recipient in DemoStore.Recipients(item.Kind))
        {
            var options = new StageOptions
            {
                MessageId = $"{item.Id}-{recipient}", Tenant = item.Tenant, CorrelationId = item.Plan
            };
            switch (recipient)
            {
                case BrokerMessaging.Coordinator:
                    await stager.StageAsync(joined, new LaunchPlanDelivery(item.Id), options, ct);
                    break;
                case BrokerMessaging.Timeline:
                    await stager.StageAsync(joined, new TimelineDelivery(item.Id), options, ct);
                    break;
                case BrokerMessaging.Notifications:
                    await stager.StageAsync(joined, new NotificationDelivery(item.Id), options, ct);
                    break;
            }
            session.Execute("INSERT INTO deliveries(seq,recipient) VALUES ($p0,$p1)", item.Sequence, recipient);
        }

        session.Execute("UPDATE outbox SET relayed=$p1 WHERE seq=$p0",
            item.Sequence, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        await transaction.CommitAsync(ct);
        return true;
    }

    private sealed record ApplicationMessage(long Sequence, string Id, string Tenant, string Plan, string Kind);
}
