using System.Text.RegularExpressions;

namespace ServiceMind.ArchitectureTests;

/// <summary>
/// Chapter 7 applied to the onboarding demo, where every component still shares one database and one partial store
/// class. Each table has one owning component. Reading or writing another component's table is a module boundary
/// violation. The violations that exist today are listed in <see cref="Baseline"/>. A new violation fails the build,
/// and so does a listed one that has gone, so the list only ever shrinks.
/// </summary>
public sealed partial class OnboardingTableOwnershipTests
{
    // Which component owns each source file. A new file must be placed here before the tests pass.
    private static readonly Dictionary<string, string> Components = new(StringComparer.Ordinal)
    {
        ["Data/DemoStore.cs"] = "Requests",
        ["Features/OnboardingEndpoints.cs"] = "Requests",
        ["Features/PlanSlices.cs"] = "Requests",
        ["Features/StreamPlanProgress.cs"] = "Requests",
        ["Features/IntakeAnalysis.cs"] = "Analysis",
        ["Data/WorkflowStore.cs"] = "Fulfilment",
        ["Fulfilment/IResourceProvider.cs"] = "Fulfilment",
        ["Fulfilment/ProviderSimulator.cs"] = "Fulfilment",
        ["Fulfilment/WorkflowWorker.cs"] = "Fulfilment",
        ["Production/AzureResourceProvider.cs"] = "Fulfilment",
        ["Production/HttpResourceProvider.cs"] = "Fulfilment",
        ["Production/IntegrationResourceProvider.cs"] = "Fulfilment",
        ["Production/MoodleConnector.cs"] = "Fulfilment",
        ["Data/EvidenceStore.cs"] = "Credentials",
        ["Features/CredentialLab.cs"] = "Credentials",
        ["Production/BrokerMessaging.cs"] = "Messaging",
        ["Program.cs"] = "Host",
        ["DemoContracts.cs"] = "Host",
        ["Data/Sql.cs"] = "Host",
        ["Hosting/DispatchHttp.cs"] = "Host",
        ["Hosting/RequestId.cs"] = "Host",
        ["Production/PostgreSqlReadiness.cs"] = "Host",
        ["Production/ProductionProfile.cs"] = "Host"
    };

    // The owner of each table, following the module names of the reference architecture.
    private static readonly Dictionary<string, string> Owners = new(StringComparer.Ordinal)
    {
        ["plans"] = "Requests", ["revisions"] = "Requests", ["approval_receipts"] = "Requests",
        ["plan_authority"] = "Requests", ["grants"] = "Requests",
        ["tasks"] = "Fulfilment", ["effects"] = "Fulfilment", ["provider_retry"] = "Fulfilment",
        ["resource_expiries"] = "Fulfilment", ["controls"] = "Fulfilment",
        ["challenges"] = "Credentials", ["training_checks"] = "Credentials", ["training_receipts"] = "Credentials",
        ["timeline"] = "Timeline", ["notifications"] = "Notifications",
        ["outbox"] = "Messaging", ["deliveries"] = "Messaging"
    };

    // Accesses to another component's tables found when the baseline was taken (phase 1, December 2026).
    // Timeline and Notifications own no code yet, and the bespoke outbox is the "double outbox" of the review.
    private static readonly string[] Baseline =
    [
        "Data/DemoStore.cs (Requests) reads outbox (Messaging)",
        "Data/DemoStore.cs (Requests) reads tasks (Fulfilment)",
        "Data/DemoStore.cs (Requests) writes controls (Fulfilment)",
        "Data/DemoStore.cs (Requests) writes outbox (Messaging)",
        "Data/DemoStore.cs (Requests) writes tasks (Fulfilment)",
        "Data/EvidenceStore.cs (Credentials) reads plan_authority (Requests)",
        "Data/EvidenceStore.cs (Credentials) reads plans (Requests)",
        "Data/EvidenceStore.cs (Credentials) reads tasks (Fulfilment)",
        "Data/WorkflowStore.cs (Fulfilment) reads deliveries (Messaging)",
        "Data/WorkflowStore.cs (Fulfilment) reads outbox (Messaging)",
        "Data/WorkflowStore.cs (Fulfilment) reads plan_authority (Requests)",
        "Data/WorkflowStore.cs (Fulfilment) reads plans (Requests)",
        "Data/WorkflowStore.cs (Fulfilment) reads training_receipts (Credentials)",
        "Data/WorkflowStore.cs (Fulfilment) writes deliveries (Messaging)",
        "Data/WorkflowStore.cs (Fulfilment) writes notifications (Notifications)",
        "Data/WorkflowStore.cs (Fulfilment) writes outbox (Messaging)",
        "Data/WorkflowStore.cs (Fulfilment) writes timeline (Timeline)"
    ];

    [Fact]
    public void Every_onboarding_source_file_belongs_to_a_component()
    {
        var unassigned = OnboardingSource.Files().Select(OnboardingSource.Relative).Where(file => !Components.ContainsKey(file));
        Assert.Empty(unassigned);
        var missing = Components.Keys.Where(file => !File.Exists(Path.Combine(OnboardingSource.Root, file)));
        Assert.Empty(missing);
    }

    [Fact]
    public void Every_onboarding_table_has_an_owner()
    {
        var created = OnboardingSource.Files()
            .SelectMany(file => CreatedTable().Matches(File.ReadAllText(file)).Select(match => match.Groups["table"].Value))
            .Distinct()
            .Where(table => !Owners.ContainsKey(table));
        Assert.Empty(created);
    }

    [Fact]
    public void Components_touch_other_components_tables_only_where_the_baseline_allows()
    {
        var actual = CrossComponentAccess().ToHashSet(StringComparer.Ordinal);
        var added = actual.Except(Baseline).Order(StringComparer.Ordinal).ToArray();
        var removed = Baseline.Except(actual).Order(StringComparer.Ordinal).ToArray();
        Assert.True(added.Length == 0, "New access to another component's tables. Go through that component's contract instead:\n"
            + string.Join('\n', added));
        Assert.True(removed.Length == 0, "These baseline entries no longer occur. Delete them from the baseline:\n"
            + string.Join('\n', removed));
    }

    private static IEnumerable<string> CrossComponentAccess()
    {
        foreach (var file in OnboardingSource.Files())
        {
            var relative = OnboardingSource.Relative(file);
            if (!Components.TryGetValue(relative, out var component)) continue;
            foreach (Match match in Statement().Matches(File.ReadAllText(file)))
            {
                var table = match.Groups["table"].Value;
                if (!Owners.TryGetValue(table, out var owner) || owner == component) continue;
                var keyword = match.Groups["keyword"].Value;
                var writes = keyword is "INTO" or "UPDATE" || match.Groups["delete"].Success;
                yield return $"{relative} ({component}) {(writes ? "writes" : "reads")} {table} ({owner})";
            }
        }
    }

    [GeneratedRegex(@"(?<delete>DELETE\s+)?\b(?<keyword>FROM|JOIN|INTO|UPDATE)\s+(?<table>[a-z_]+)\b")]
    private static partial Regex Statement();

    [GeneratedRegex(@"CREATE TABLE IF NOT EXISTS (?<table>[a-z_]+)")]
    private static partial Regex CreatedTable();
}
