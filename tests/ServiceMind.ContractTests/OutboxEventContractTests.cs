using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using ServiceMind.Demo;

namespace ServiceMind.ContractTests;

/// <summary>
/// The application outbox records named events (kind and detail) and the relay turns each kind into deliveries for
/// named recipients. Timeline and notification history, the operator ledger and the broker routing all depend on
/// these names, so a renamed kind or a changed route is a wire change.
/// </summary>
public sealed partial class OutboxEventContractTests
{
    private static readonly string[] Kinds =
    [
        "DatabaseExpired", "LaunchPlan", "PlanApproved", "PlanCancelled", "PlanSubmitted", "ProviderReplyLost",
        "ProviderUncertain", "ResourceReleased", "TaskOutcome", "TermsConfirmed", "TrainingVerified"
    ];

    [Fact]
    public void Each_event_kind_keeps_its_recipients()
    {
        var routes = new JsonObject();
        foreach (var kind in Kinds)
            routes[kind] = new JsonArray(DemoStore.Recipients(kind).Select(recipient => (JsonNode)recipient).ToArray());
        Snapshot.Matches("outbox-events", routes);
    }

    [Fact]
    public void Every_kind_the_demo_stages_is_covered()
    {
        var staged = Directory.EnumerateFiles(Snapshot.DemoSource, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(path => StagedKind().Matches(File.ReadAllText(path)).Select(match => match.Groups[1].Value))
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(Kinds, staged);
    }

    [GeneratedRegex(@"Stage\(session,[^\n]*?""([A-Z][A-Za-z]+)""")]
    private static partial Regex StagedKind();
}
