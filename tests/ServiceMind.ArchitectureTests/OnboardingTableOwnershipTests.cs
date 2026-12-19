using System.Text.RegularExpressions;

namespace ServiceMind.ArchitectureTests;

/// <summary>
/// Chapter 7 applied to the onboarding host. Requests and Fulfilment are modules with their own schemas and stores; the
/// host keeps only the parts that have no module yet (timeline, notifications, demo controls) and the local relay. Each
/// table has one owning component, and reading or writing another component's table is a boundary violation. A new one
/// fails the build.
/// </summary>
public sealed partial class OnboardingTableOwnershipTests
{
    // Which component owns each source file. A new file must be placed here before the tests pass.
    private static readonly Dictionary<string, string> Components = new(StringComparer.Ordinal)
    {
        ["Data/DemoStore.cs"] = "Host",
        ["Data/TimelineStore.cs"] = "Timeline",
        ["Data/NotificationStore.cs"] = "Notifications",
        ["Data/RelayStore.cs"] = "Messaging",
        ["Data/MessageLedger.cs"] = "Messaging",
        ["Data/Sql.cs"] = "Host",
        ["Features/OnboardingEndpoints.cs"] = "Host",
        ["Features/PlanViews.cs"] = "Host",
        ["Features/StreamPlanProgress.cs"] = "Host",
        ["Features/IntakeAnalysis.cs"] = "Analysis",
        ["Features/CredentialLab.cs"] = "Credentials",
        ["Hosting/DemoAdapters.cs"] = "Host",
        ["Hosting/RequestId.cs"] = "Host",
        ["Messaging/DemoHistory.cs"] = "Host",
        ["Messaging/LocalRelay.cs"] = "Messaging",
        ["Messaging/MessageRoutes.cs"] = "Messaging",
        ["Production/BrokerMessaging.cs"] = "Messaging",
        ["Production/PostgreSqlReadiness.cs"] = "Host",
        ["Production/ProductionProfile.cs"] = "Host",
        ["Program.cs"] = "Host",
        ["DemoContracts.cs"] = "Host"
    };

    // The owner of each table the host could name. The statement pattern stops at a schema's dot, so a schema name
    // stands for every table in it. Requests and Fulfilment tables belong to the modules: the host reaches them only
    // through the modules' operations and readers.
    private static readonly Dictionary<string, string> Owners = new(StringComparer.Ordinal)
    {
        ["controls"] = "Host",
        ["timeline"] = "Timeline", ["notifications"] = "Notifications",
        ["outbox"] = "Messaging", ["relay_messages"] = "Messaging", ["relay_deliveries"] = "Messaging",
        ["servicemind_messages"] = "Messaging",
        ["requests"] = "Requests", ["cases"] = "Requests", ["revisions"] = "Requests", ["decisions"] = "Requests",
        ["reviewer_grants"] = "Requests", ["approval_receipts"] = "Requests", ["delegations"] = "Requests",
        ["evidence_challenges"] = "Requests", ["evidence_receipts"] = "Requests",
        ["fulfilment"] = "Fulfilment", ["jobs"] = "Fulfilment", ["tasks"] = "Fulfilment", ["effects"] = "Fulfilment"
    };

    private static readonly string[] Modules = ["Requests", "Fulfilment"];

    // Accesses to another component's tables that are still allowed. The first baseline listed seventeen. Moving
    // Requests and Fulfilment into modules with their own schemas removed every one.
    private static readonly string[] Baseline = [];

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

    [Fact]
    public void The_onboarding_host_names_no_module_table()
    {
        Assert.DoesNotContain(Components.Values, Modules.Contains);
        var module = CrossComponentAccess().Where(access => Modules.Any(name => access.EndsWith($"({name})",
            StringComparison.Ordinal)));
        Assert.Empty(module);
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
