using System.Data.Common;
using System.Text.Json;
using ServiceMind.Fulfilment.Contracts;
using ServiceMind.Requests.Contracts;
using Sinew;

namespace ServiceMind.Demo;

/// <summary>
/// The demo profile's stand-in for Sinew's relay, broker and consumer host. It copies each row the modules staged in
/// their SQLite outboxes, then delivers it to every recipient <see cref="MessageRoutes"/> names: Fulfilment's
/// instructions through the dispatcher as the <c>fulfilment</c> consumer, resource outcomes to the Requests handler as
/// the <c>requests</c> consumer, and history entries to <see cref="DemoHistory"/>. An integration event never runs local
/// handlers through the dispatcher, so the outcomes go to their handler directly, as Sinew's consumer host would deliver
/// them. The operator's controls pause the relay or the timeline deliveries.
/// </summary>
internal sealed partial class LocalRelay(DemoStore store, IReadOnlyList<(string Source, Sql Outbox)> sources,
    IServiceScopeFactory scopes, ILogger<LocalRelay> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var controls = store.Controls();
                if (!controls.PauseRelay)
                    foreach (var (source, outbox) in sources)
                        foreach (var row in DemoStore.ReadOutbox(outbox, store.RelayedThrough(source)))
                            store.RecordRelayed(source, row, MessageRoutes.Recipients(row.MessageType));
                for (var count = 0; count < 24 && store.NextDelivery(controls.PauseTimeline) is { } next; count++)
                    await DeliverAsync(next, stoppingToken);
            }
            catch (DbException error) when (!stoppingToken.IsCancellationRequested)
            {
                StorageUnavailable(error.GetType().Name);
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), stoppingToken);
        }
    }

    private async Task DeliverAsync(PendingDelivery delivery, CancellationToken ct)
    {
        try
        {
            var scope = scopes.CreateAsyncScope();
            await using (scope)
            {
                var services = scope.ServiceProvider;
                services.GetRequiredService<ICallerContextAccessor>()
                    .Set(DemoActor.Consumer(delivery.Tenant, delivery.Recipient));
                switch (delivery.MessageType)
                {
                    case "requests.fulfil-request":
                        await services.GetRequiredService<IDispatcher>().PublishAsync(
                            Read(delivery, RequestsContractsJson.Default.FulfilRequestV1), ct);
                        break;
                    case "requests.cancel-operation":
                        await services.GetRequiredService<IDispatcher>().PublishAsync(
                            Read(delivery, RequestsContractsJson.Default.CancelOperationV1), ct);
                        break;
                    case "requests.release-resource":
                        await services.GetRequiredService<IDispatcher>().PublishAsync(
                            Read(delivery, RequestsContractsJson.Default.ReleaseResourceV1), ct);
                        break;
                    case "requests.request-approved":
                        services.GetRequiredService<DemoHistory>().Record(delivery.Recipient,
                            DemoHistory.Entry(delivery.Tenant, Read(delivery, RequestsContractsJson.Default.RequestApprovedV1)));
                        break;
                    case "fulfilment.resource-provisioned":
                        await services.GetRequiredService<IEventHandler<ResourceProvisionedV1>>().HandleAsync(
                            Read(delivery, FulfilmentContractsJson.Default.ResourceProvisionedV1), ct);
                        break;
                    case "fulfilment.resource-released":
                        await services.GetRequiredService<IEventHandler<ResourceReleasedV1>>().HandleAsync(
                            Read(delivery, FulfilmentContractsJson.Default.ResourceReleasedV1), ct);
                        break;
                    default:
                        throw new InvalidDataException($"No local route for {delivery.MessageType}.");
                }
            }

            store.CompleteDelivery(delivery.Delivery);
        }
        catch (Exception error) when (!ct.IsCancellationRequested && error is not DbException)
        {
            DeliveryFailed(delivery.MessageType, delivery.Recipient, error.GetType().Name);
            store.RetryDelivery(delivery.Delivery);
        }
    }

    private static T Read<T>(PendingDelivery delivery, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type) =>
        JsonSerializer.Deserialize(delivery.Payload, type)
            ?? throw new InvalidDataException($"Empty {delivery.MessageType} payload.");

    [LoggerMessage(Level = LogLevel.Warning, Message = "Storage unavailable ({Category}). The relay will try again.")]
    private partial void StorageUnavailable(string category);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Delivery of {MessageType} to {Recipient} failed ({Category}). It will be retried.")]
    private partial void DeliveryFailed(string messageType, string recipient, string category);
}
