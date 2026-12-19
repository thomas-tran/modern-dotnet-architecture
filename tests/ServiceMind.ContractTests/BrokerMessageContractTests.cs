using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using ServiceMind.Demo;
using Sinew;

namespace ServiceMind.ContractTests;

/// <summary>
/// The three Sinew integration events the onboarding demo relays through RabbitMQ or Service Bus. Their wire name,
/// version, queue and payload must not change by accident, because messages already in a queue or an outbox must
/// still be read after a deployment.
/// </summary>
public sealed class BrokerMessageContractTests
{
    private const string Source = "0f8e5d7c6b5a49382716f5e4d3c2b1a0";

    private static readonly (Type Type, object Example, JsonTypeInfo Info, string QueueField)[] Messages =
    [
        (typeof(LaunchPlanDelivery), new LaunchPlanDelivery(Source), BrokerJson.Default.LaunchPlanDelivery, "WorkQueue"),
        (typeof(TimelineDelivery), new TimelineDelivery(Source), BrokerJson.Default.TimelineDelivery, "TimelineQueue"),
        (typeof(NotificationDelivery), new NotificationDelivery(Source), BrokerJson.Default.NotificationDelivery, "NotificationQueue")
    ];

    [Fact]
    public void Broker_messages_keep_their_name_version_queue_and_payload()
    {
        var contracts = new JsonArray();
        foreach (var (type, example, info, queueField) in Messages)
        {
            var message = type.GetCustomAttribute<MessageAttribute>()
                ?? throw new InvalidOperationException($"{type.Name} has no [Message] attribute.");
            contracts.Add(new JsonObject
            {
                ["type"] = type.FullName,
                ["name"] = message.Name,
                ["version"] = message.Version,
                ["kind"] = typeof(IIntegrationEvent).IsAssignableFrom(type) ? "integration-event" : "other",
                ["queue"] = Queue(queueField),
                ["payload"] = JsonNode.Parse(JsonSerializer.Serialize(example, info))
            });
        }

        Snapshot.Matches("broker-messages", contracts);
    }

    [Fact]
    public void Recorded_payloads_still_deserialise()
    {
        var recorded = JsonNode.Parse(File.ReadAllText(Path.Combine(Snapshot.Directory, "broker-messages.json")))!.AsArray();
        foreach (var (type, example, info, _) in Messages)
        {
            var entry = recorded.Single(item => (string?)item!["type"] == type.FullName)!;
            var payload = entry["payload"]!.ToJsonString();
            Assert.Equal(example, JsonSerializer.Deserialize(payload, info));
        }
    }

    [Fact]
    public void Every_message_type_in_the_demo_is_covered()
    {
        var declared = typeof(DemoStore).Assembly.GetTypes()
            .Where(type => type.GetCustomAttribute<MessageAttribute>() is not null)
            .Select(type => type.FullName!)
            .Order(StringComparer.Ordinal);
        Assert.Equal(Messages.Select(item => item.Type.FullName!).Order(StringComparer.Ordinal), declared);
    }

    private static string Queue(string field) =>
        (string)typeof(BrokerMessaging).GetField(field, BindingFlags.NonPublic | BindingFlags.Static)!.GetRawConstantValue()!;
}
