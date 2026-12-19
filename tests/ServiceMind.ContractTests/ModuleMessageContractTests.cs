using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using ServiceMind.Fulfilment.Contracts;
using ServiceMind.Requests.Contracts;
using Sinew;

namespace ServiceMind.ContractTests;

/// <summary>
/// The version 1 messages of the Requests and Fulfilment modules. Their wire name, version, kind, destination and
/// payload must not change by accident: messages already in an outbox or a queue must still be read after a deployment,
/// and a consumer of another module reads only these.
/// </summary>
public sealed class ModuleMessageContractTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 19, 9, 30, 0, TimeSpan.Zero);
    private const string Operation = "0f8e5d7c6b5a49382716f5e4d3c2b1a0";

    private static readonly (Type Type, object Example, JsonTypeInfo Info, string Destination)[] Messages =
    [
        (typeof(FulfilRequestV1), new FulfilRequestV1("R42", 2, Operation, "database.dev", 3),
            RequestsContractsJson.Default.FulfilRequestV1, RequestsDestinations.Fulfilment),
        (typeof(CancelOperationV1), new CancelOperationV1("R42", 2, Operation, At),
            RequestsContractsJson.Default.CancelOperationV1, RequestsDestinations.Fulfilment),
        (typeof(RequestApprovedV1), new RequestApprovedV1("R42", 2, "5c1d6e2f7a8b49c0b1d2e3f405162738", At),
            RequestsContractsJson.Default.RequestApprovedV1, RequestsDestinations.Approvals),
        (typeof(ReleaseResourceV1), new ReleaseResourceV1("R42", Operation, "db-r42", ReleaseKeys.For(Operation)),
            RequestsContractsJson.Default.ReleaseResourceV1, RequestsDestinations.Fulfilment),
        (typeof(ResourceProvisionedV1), new ResourceProvisionedV1("R42", 2, Operation, "database", "db-r42", true),
            FulfilmentContractsJson.Default.ResourceProvisionedV1, FulfilmentDestinations.ResourceOutcomes),
        (typeof(ResourceReleasedV1),
            new ResourceReleasedV1("R42", Operation, ReleaseKeys.For(Operation), ReleaseOutcomes.Released),
            FulfilmentContractsJson.Default.ResourceReleasedV1, FulfilmentDestinations.ResourceOutcomes)
    ];

    // A message that was published once may still sit in an outbox or a queue. Its name is never reused for another
    // payload; removing it is recorded here with the version it had and the reason.
    private static readonly (string Name, int Version, string Reason)[] Removed =
    [
        ("fulfilment.task-progressed", 1,
            "Task activity is a local read through IFulfilmentReader; Requests learns outcomes from resource-outcomes.")
    ];

    [Fact]
    public void Module_messages_keep_their_name_version_kind_destination_and_payload()
    {
        var contracts = new JsonArray();
        foreach (var (type, example, info, destination) in Messages)
        {
            var message = type.GetCustomAttribute<MessageAttribute>()
                ?? throw new InvalidOperationException($"{type.Name} has no [Message] attribute.");
            contracts.Add(new JsonObject
            {
                ["type"] = type.FullName,
                ["name"] = message.Name,
                ["version"] = message.Version,
                ["kind"] = typeof(IIntegrationEvent).IsAssignableFrom(type) ? "integration-event" : "event",
                ["destination"] = destination,
                ["payload"] = JsonNode.Parse(JsonSerializer.Serialize(example, info))
            });
        }

        Snapshot.Matches("module-messages", contracts);
    }

    [Fact]
    public void Recorded_payloads_still_deserialise()
    {
        var recorded = JsonNode.Parse(File.ReadAllText(Path.Combine(Snapshot.Directory, "module-messages.json")))!.AsArray();
        foreach (var (type, example, info, _) in Messages)
        {
            var entry = recorded.Single(item => (string?)item!["type"] == type.FullName)!;
            Assert.Equal(example, JsonSerializer.Deserialize(entry["payload"]!.ToJsonString(), info));
        }
    }

    [Fact]
    public void Every_message_in_the_contracts_assemblies_is_covered()
    {
        var declared = new[] { typeof(FulfilRequestV1).Assembly, typeof(ResourceProvisionedV1).Assembly }
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.GetCustomAttribute<MessageAttribute>() is not null)
            .Select(type => type.FullName!)
            .Order(StringComparer.Ordinal);
        Assert.Equal(Messages.Select(item => item.Type.FullName!).Order(StringComparer.Ordinal), declared);
    }

    [Fact]
    public void Removed_messages_stay_recorded_and_their_names_are_not_reused()
    {
        var removed = new JsonArray(Removed.Select(item => (JsonNode)new JsonObject
        {
            ["name"] = item.Name, ["version"] = item.Version, ["reason"] = item.Reason
        }).ToArray());
        Snapshot.Matches("removed-messages", removed);
        var current = Messages.Select(item => item.Type.GetCustomAttribute<MessageAttribute>()!.Name);
        Assert.Empty(current.Intersect(Removed.Select(item => item.Name)));
    }

    [Fact]
    public void The_reported_activities_keep_their_names()
    {
        // The plan view shows the activity as its kind, and the acceptance scripts wait for these names.
        var activities = typeof(FulfilmentActivities).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(field => (JsonNode)(string)field.GetRawConstantValue()!)
            .ToArray();
        Snapshot.Matches("fulfilment-activities", new JsonArray(activities));
    }
}
