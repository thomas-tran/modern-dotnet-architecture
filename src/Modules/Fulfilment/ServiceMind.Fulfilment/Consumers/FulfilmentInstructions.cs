using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ServiceMind.Fulfilment.Domain;
using ServiceMind.Fulfilment.Persistence;
using ServiceMind.Requests.Contracts;
using Sinew;
using Sinew.Messaging;

namespace ServiceMind.Fulfilment.Consumers;

/// <summary>
/// Consumes the three Requests instructions. Accepting creates the job and its tasks; cancelling applies the
/// cancellation transitions, or records the cancellation first when it overtook the instruction; a release instruction
/// releases one exact resource after matching both its operation and its reference. On PostgreSQL each runs in the
/// consumer's store transaction, so the inbox record and the rows commit together. All three are idempotent by key, so a
/// store-less delivery in the demonstration profile is safe to repeat.
/// </summary>
internal sealed partial class FulfilmentInstructions(IFulfilmentStore store, IRequestsReader requests,
    ICallerContextAccessor caller, IServiceProvider services, TimeProvider time, ILogger<FulfilmentInstructions> log)
    : IEventHandler<FulfilRequestV1>, IEventHandler<CancelOperationV1>, IEventHandler<ReleaseResourceV1>
{
    public async ValueTask HandleAsync(FulfilRequestV1 message, CancellationToken ct)
    {
        var tenant = Tenant();
        var facts = await requests.CheckStartAsync(tenant, message.RequestId, message.Revision, ct)
            ?? throw new InvalidDataException("The instruction names a request that Requests does not hold.");
        var now = time.GetUtcNow();
        var job = new JobRecord(tenant, message.RequestId, message.OperationId, message.Revision, facts.Requester,
            facts.Contractor, facts.ReuseDatabase, message.Days, now, null);
        var tasks = TaskRules.Kinds.Select(kind => new TaskRecord(tenant, message.RequestId, kind,
            TaskRules.OperationFor(message.OperationId, kind), TaskStates.Queued, null, false, null,
            TaskRules.NeedsTraining(kind, facts.Contractor), 0, now, null)).ToArray();
        await store.AcceptAsync(job, tasks, Delivery(), ct);
    }

    public async ValueTask HandleAsync(CancelOperationV1 message, CancellationToken ct) =>
        await store.CancelAsync(new JobRecord(Tenant(), message.RequestId, message.OperationId, message.Revision,
            string.Empty, false, false, 0, null, message.CancelledAt), Delivery(), ct);

    public async ValueTask HandleAsync(ReleaseResourceV1 message, CancellationToken ct)
    {
        var verdict = await store.ReleaseAsync(new ReleaseRequest(Tenant(), message.RequestId, message.OperationId,
            message.Reference, message.ReleaseKey), time.GetUtcNow(), Delivery(), ct);
        // A mismatch is never cleaned up: the instruction does not name a resource this operation holds.
        if (verdict is ReleaseVerdict.Mismatch or ReleaseVerdict.NotReleasable)
            ReleaseIgnored(message.OperationId, message.ReleaseKey, verdict);
    }

    private IStoreTransaction? Delivery() => services.GetService<StoreTransactionAccessor>()?.Current;

    private string Tenant() =>
        caller.Current is { Kind: CallerKind.Workload, Tenant: { Length: > 0 } tenant } current
        && current.ServiceId == "consumer:" + FulfilmentOptions.ConsumerName
            ? tenant
            : throw new InvalidOperationException("Fulfilment instructions arrive only through the fulfilment consumer.");

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Release {ReleaseKey} for operation {Operation} was ignored ({Verdict}). Nothing was cleaned up.")]
    private partial void ReleaseIgnored(string operation, string releaseKey, ReleaseVerdict verdict);
}
