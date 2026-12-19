using ServiceMind.Requests.Contracts;
using Sinew;
using Sinew.Messaging;
using Sinew.Store.PostgreSql;

namespace ServiceMind.Demo;

/// <summary>
/// The timeline and notification consumers until Phase 3B gives them modules. In the worker, Sinew delivers each
/// message once per consumer name inside its PostgreSQL inbox transaction, and the entry is written in that
/// transaction. In the demo profile the local relay calls <see cref="Record"/> directly. Each entry has a key derived
/// from the message, so a repeated delivery adds nothing.
/// </summary>
internal sealed class DemoHistory(DemoStore store, ICallerContextAccessor caller, IServiceProvider services)
    : IEventHandler<RequestApprovedV1>
{
    public ValueTask HandleAsync(RequestApprovedV1 message, CancellationToken ct)
    {
        var (tenant, consumer) = Delivery();
        Record(consumer, Entry(tenant, message));
        return ValueTask.CompletedTask;
    }

    internal static HistoryEntry Entry(string tenant, RequestApprovedV1 message) =>
        new("approved:" + message.DecisionId, tenant, message.RequestId, "PlanApproved",
            $"The assigned reviewer approved revision {message.Revision}.", message.DecidedAt);

    internal void Record(string consumer, HistoryEntry entry)
    {
        var joined = services.GetService<StoreTransactionAccessor>()?.Current is PostgreSqlStoreTransaction transaction
            ? new Sql.Session(transaction.Connection, transaction.Transaction)
            : null;
        switch (consumer)
        {
            case MessageRoutes.Timeline:
                if (joined is null) store.RecordTimeline(entry);
                else DemoStore.RecordTimeline(joined, entry);
                break;
            case MessageRoutes.Notifications:
                if (joined is null) store.RecordNotification(entry);
                else DemoStore.RecordNotification(joined, entry);
                break;
            default:
                throw new InvalidOperationException($"No history is kept for consumer '{consumer}'.");
        }
    }

    private (string Tenant, string Consumer) Delivery() =>
        caller.Current is { Kind: CallerKind.Workload, Tenant: { Length: > 0 } tenant, ServiceId: { } service }
        && service.StartsWith("consumer:", StringComparison.Ordinal)
            ? (tenant, service["consumer:".Length..])
            : throw new InvalidOperationException("History entries arrive only through a consumer delivery.");
}
