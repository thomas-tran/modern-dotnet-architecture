using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text.Json.Serialization.Metadata;
using ServiceMind.Requests.Contracts;
using Sinew;
using Sinew.Messaging;

namespace ServiceMind.Requests.Persistence;

/// <summary>
/// Stages the Requests contracts with Sinew's <see cref="MessageStager"/>. The module keeps its own stager, built from
/// its own contract registry, because a SQLite reader lab has no Sinew messaging host. A host that relays the outbox
/// registers the same contracts with <see cref="RequestsModule.AddRequestsContracts"/>.
/// </summary>
internal sealed class RequestsOutbox
{
    private readonly MessageStager stager;

    public RequestsOutbox(TimeProvider time, RequestsOptions options)
    {
        var contracts = new ContractRegistryBuilder();
        Add(contracts, RequestsContractsJson.Default.FulfilRequestV1, RequestsDestinations.Fulfilment, m => m.RequestId);
        Add(contracts, RequestsContractsJson.Default.RequestApprovedV1, RequestsDestinations.Approvals, m => m.RequestId);
        Add(contracts, RequestsContractsJson.Default.CancelOperationV1, RequestsDestinations.Fulfilment, m => m.RequestId);
        Add(contracts, RequestsContractsJson.Default.ReleaseResourceV1, RequestsDestinations.Fulfilment, m => m.RequestId);
        var serializer = new MessageSerializer(contracts.Build(), time,
            new MessageSerializerOptions { ServiceName = options.ServiceName });
        stager = new MessageStager(serializer, new MessageStagerOptions { Shards = options.OutboxShards });
    }

    /// <summary>Writes <paramref name="message"/> into <paramref name="transaction"/>. It is sent only if that transaction commits.</summary>
    public ValueTask<string> StageAsync<T>(IStoreTransaction transaction, T message, StageOptions options,
        CancellationToken ct)
        where T : notnull =>
        stager.StageAsync(transaction, message, options, ct);

    // The wire name and version come from the [Message] attribute, so they are written once, on the contract.
    private static void Add<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(
        ContractRegistryBuilder contracts, JsonTypeInfo<T> info, string destination, Func<T, string?> orderingKey)
        where T : notnull
    {
        var message = typeof(T).GetCustomAttribute<MessageAttribute>()
            ?? throw new InvalidOperationException($"{typeof(T).Name} has no [Message] attribute.");
        contracts.Add(message.Name, message.Version, info, destination, orderingKey);
    }
}
