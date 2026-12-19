using System.Reflection;
using System.Text.Json.Nodes;
using ServiceMind.Demo;
using ServiceMind.Fulfilment.Contracts;
using ServiceMind.Requests.Contracts;
using Sinew;

namespace ServiceMind.ContractTests;

/// <summary>
/// Which consumer receives each module message in the onboarding host, and the kind the operator ledger shows for it.
/// The worker subscribes these consumer names in Sinew, whose inbox records each one, and the demo profile's relay
/// delivers to the same names, so a renamed consumer or a changed route is a wire change.
/// </summary>
public sealed class DemoRoutingContractTests
{
    private static readonly Type[] ModuleMessages =
    [
        .. typeof(FulfilRequestV1).Assembly.GetTypes(), .. typeof(ResourceProvisionedV1).Assembly.GetTypes()
    ];

    [Fact]
    public void Each_module_message_keeps_its_consumers_and_ledger_kind()
    {
        var routes = new JsonObject();
        foreach (var name in Names())
        {
            routes[name] = new JsonObject
            {
                ["consumers"] = new JsonArray(MessageRoutes.Recipients(name).Select(item => (JsonNode)item).ToArray()),
                ["ledgerKind"] = MessageRoutes.Kind(name)
            };
        }
        Snapshot.Matches("demo-routes", routes);
    }

    [Fact]
    public void Every_module_message_has_a_consumer()
    {
        Assert.DoesNotContain(Names(), name => MessageRoutes.Recipients(name).Count == 0);
    }

    private static string[] Names() =>
    [
        .. ModuleMessages
            .Select(type => type.GetCustomAttribute<MessageAttribute>()?.Name)
            .OfType<string>()
            .Order(StringComparer.Ordinal)
    ];
}
