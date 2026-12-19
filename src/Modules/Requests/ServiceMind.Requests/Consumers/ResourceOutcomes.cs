using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ServiceMind.Fulfilment.Contracts;
using ServiceMind.Requests.Contracts;
using ServiceMind.Requests.Domain;
using ServiceMind.Requests.Persistence;
using Sinew;
using Sinew.Messaging;

namespace ServiceMind.Requests.Consumers;

/// <summary>
/// The <c>requests</c> consumer of Fulfilment's resource outcomes. A provisioned resource is evidence of an external
/// result: Requests accepts it only under <see cref="OutcomeRules"/>, makes the case ready once every required task has
/// an accepted outcome, and otherwise records the reference and stages the release of a resource the operation created.
/// A confirmed release is recorded for audit. On PostgreSQL each runs in the consumer's store transaction, so the inbox
/// record and the effect commit together; a repeated delivery finds its outcome already recorded and changes nothing.
/// </summary>
internal sealed partial class ResourceOutcomes(IRequestsStore store, RequestsOutbox outbox,
    ICallerContextAccessor caller, IServiceProvider services, TimeProvider time, ILogger<ResourceOutcomes> log)
    : IEventHandler<ResourceProvisionedV1>, IEventHandler<ResourceReleasedV1>
{
    /// <summary>The consumer name, and the Service Bus subscription and RabbitMQ queue suffix.</summary>
    public const string ConsumerName = "requests";

    public async ValueTask HandleAsync(ResourceProvisionedV1 message, CancellationToken ct)
    {
        var tenant = Tenant();
        await using var uow = await store.JoinAsync(Delivery(), ct);
        // Lock the case first, so a concurrent outcome or cancellation of the same case is decided before or after this.
        var current = await uow.LockAsync(tenant, message.RequestId, ct)
            ?? throw new InvalidDataException("The outcome names a request that Requests does not hold.");
        if (await uow.FindOutcomeAsync(tenant, message.OperationId, ct) is { } recorded)
        {
            if (recorded.Reference != message.Reference)
                ConflictingOutcome(message.OperationId);
            return;
        }

        var now = time.GetUtcNow();
        var training = OutcomeRules.NeedsEvidence(current, message.Task)
            && await uow.HasCurrentTrainingAsync(current, now, ct);
        var verdict = OutcomeRules.Classify(current, message.Revision, message.Task, training);
        var accepted = verdict == OutcomeVerdict.Accept;
        // Shared or pre-existing access is recorded but never released: this operation did not create it.
        var release = !accepted && message.Attributable ? ReleaseKeys.For(message.OperationId) : null;
        await uow.TryRecordOutcomeAsync(new ResourceOutcomeRecord(tenant, message.RequestId, message.Revision,
            message.OperationId, message.Task, message.Reference, message.Attributable, accepted,
            OutcomeRules.Reason(verdict), release, now), ct);
        if (release is not null)
            await StageReleaseAsync(uow, tenant, message.RequestId, message.OperationId, message.Reference, release, ct);

        if (accepted && current.State == CaseStates.Approved)
        {
            var outcomes = await uow.ListOutcomesAsync(tenant, message.RequestId, ct);
            if (OutcomeRules.IsReady(outcomes.Where(item => item.Accepted && item.Revision == current.Revision)
                    .Select(item => item.Task)))
                await uow.TryMoveAsync(tenant, current.Id, current.Revision, CaseStates.Approved, CaseStates.Ready, ct);
        }
        else if (verdict == OutcomeVerdict.EvidenceExpired && current.State == CaseStates.Approved)
        {
            // The decision history stays: only the case state records that readiness was withheld.
            await uow.TryMoveAsync(tenant, current.Id, current.Revision, CaseStates.Approved, CaseStates.Blocked, ct);
        }

        await uow.CommitAsync(ct);
    }

    public async ValueTask HandleAsync(ResourceReleasedV1 message, CancellationToken ct)
    {
        var tenant = Tenant();
        await using var uow = await store.JoinAsync(Delivery(), ct);
        await uow.TryRecordReleaseAsync(new ResourceReleaseRecord(tenant, message.RequestId, message.OperationId,
            message.ReleaseKey, message.Outcome, time.GetUtcNow()), ct);
        await uow.CommitAsync(ct);
    }

    /// <summary>
    /// Stages the release of one exact resource. The release key is the message ID, so the instruction keeps one
    /// identity however often the relay sends it.
    /// </summary>
    internal static async ValueTask StageReleaseAsync(IRequestsUnitOfWork uow, RequestsOutbox outbox, string tenant,
        string requestId, string operation, string reference, string releaseKey, CancellationToken ct) =>
        await outbox.StageAsync(uow.Messages, new ReleaseResourceV1(requestId, operation, reference, releaseKey),
            new StageOptions
            {
                Tenant = tenant, MessageId = releaseKey, CorrelationId = requestId, CausationId = operation
            }, ct);

    private ValueTask StageReleaseAsync(IRequestsUnitOfWork uow, string tenant, string requestId, string operation,
        string reference, string releaseKey, CancellationToken ct) =>
        StageReleaseAsync(uow, outbox, tenant, requestId, operation, reference, releaseKey, ct);

    private IStoreTransaction? Delivery() => services.GetService<StoreTransactionAccessor>()?.Current;

    private string Tenant() =>
        caller.Current is { Kind: CallerKind.Workload, Tenant: { Length: > 0 } tenant } current
        && current.ServiceId == "consumer:" + ConsumerName
            ? tenant
            : throw new InvalidOperationException("Resource outcomes arrive only through the requests consumer.");

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Operation {Operation} already has a recorded outcome with another reference. Nothing changed.")]
    private partial void ConflictingOutcome(string operation);
}
