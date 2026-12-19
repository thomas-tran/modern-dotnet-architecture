using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ServiceMind.ContractTests;

/// <summary>
/// Compares a JSON document with a reviewed snapshot in the Snapshots folder. Set SERVICEMIND_UPDATE_SNAPSHOTS=1 to
/// rewrite the snapshots after an intended contract change, then review the diff like any other change.
/// </summary>
internal static class Snapshot
{
    private static readonly JsonSerializerOptions Indented = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string Directory => Metadata("SnapshotDirectory");
    public static string DemoSource => Metadata("DemoSourceDirectory");

    public static void Matches(string name, JsonNode actual)
    {
        var path = Path.Combine(Directory, name + ".json");
        var text = actual.ToJsonString(Indented).ReplaceLineEndings("\n") + "\n";
        if (Environment.GetEnvironmentVariable("SERVICEMIND_UPDATE_SNAPSHOTS") == "1")
        {
            File.WriteAllText(path, text);
            return;
        }

        Assert.True(File.Exists(path), $"No reviewed snapshot at {path}. Run with SERVICEMIND_UPDATE_SNAPSHOTS=1, review it, then commit it.");
        var expected = File.ReadAllText(path).ReplaceLineEndings("\n");
        Assert.True(expected == text,
            $"The {name} wire contract changed. If the change is intended, raise the contract version where old readers break, " +
            $"then rewrite the snapshot with SERVICEMIND_UPDATE_SNAPSHOTS=1.\nExpected:\n{expected}\nActual:\n{text}");
    }

    private static string Metadata(string key) =>
        typeof(Snapshot).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(item => item.Key == key).Value!;
}
