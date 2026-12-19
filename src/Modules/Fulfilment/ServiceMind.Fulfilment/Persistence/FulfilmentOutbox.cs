using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text.Json.Serialization.Metadata;
using ServiceMind.Fulfilment.Contracts;
using ServiceMind.Fulfilment.Domain;
using Sinew;
using Sinew.Messaging;

namespace ServiceMind.Fulfilment.Persistence;

/// <summary>
/// Stages the resource outcomes with Sinew's <see cref="MessageStager"/>, built from the module's own contract registry
/// so the SQLite profile needs no Sinew messaging host. A host that relays registers the same contracts with
/// <see cref="FulfilmentModule.AddFulfilmentContracts"/>. Each message ID is derived from the operation, so the outcome
/// of one operation keeps one identity however often it is relayed.
/// </summary>
internal sealed class FulfilmentOutbox
{
    private readonly MessageStager stager;

    public FulfilmentOutbox(TimeProvider time, FulfilmentOptions options)
    {
        var contracts = new ContractRegistryBuilder();
        Add(contracts, FulfilmentContractsJson.Default.ResourceProvisionedV1, message => message.RequestId);
        Add(contracts, FulfilmentContractsJson.Default.ResourceReleasedV1, message => message.RequestId);
        var serializer = new MessageSerializer(contracts.Build(), time,
            new MessageSerializerOptions { ServiceName = options.ServiceName });
        stager = new MessageStager(serializer, new MessageStagerOptions { Shards = options.OutboxShards });
    }

    /// <summary>Stages the outcome <paramref name="change"/> owes Requests, if any, in <paramref name="transaction"/>.</summary>
    public async ValueTask StageAsync(IStoreTransaction transaction, JobRecord job, TaskRecord task,
        TaskTransition change, CancellationToken ct)
    {
        switch (change.Outcome)
        {
            case ResourceOutcome.Provisioned:
                await stager.StageAsync(transaction,
                    new ResourceProvisionedV1(task.RequestId, job.Revision, task.Operation, task.Kind,
                        change.Reference ?? throw new InvalidOperationException("A provisioned resource has a reference."),
                        change.Attributable),
                    Options(task, "provisioned-" + task.Operation), ct);
                break;
            case ResourceOutcome.Released:
                await stager.StageAsync(transaction,
                    new ResourceReleasedV1(task.RequestId, task.Operation, TaskRules.ReleaseKey(task.Operation),
                        ReleaseOutcomes.Released),
                    Options(task, "released-" + task.Operation), ct);
                break;
        }
    }

    private static StageOptions Options(TaskRecord task, string messageId) => new()
    {
        Tenant = task.Tenant, MessageId = messageId, CorrelationId = task.RequestId, CausationId = task.Operation
    };

    // The wire name and version come from the [Message] attribute, so they are written once, on the contract.
    private static void Add<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(
        ContractRegistryBuilder contracts, JsonTypeInfo<T> info, Func<T, string?> orderingKey)
        where T : notnull
    {
        var message = typeof(T).GetCustomAttribute<MessageAttribute>()
            ?? throw new InvalidOperationException($"{typeof(T).Name} has no [Message] attribute.");
        contracts.Add(message.Name, message.Version, info, FulfilmentDestinations.ResourceOutcomes, orderingKey);
    }
}
