using System.Text.Json;
using System.Text.Json.Nodes;

namespace ServiceMind.Lessons;

internal static class CandidateLesson
{
    public static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        RejectDuplicates(document.RootElement);
        return document.RootElement.Clone();
    }

    private static void RejectDuplicates(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                if (!names.Add(property.Name))
                    throw new InvalidDataException("Duplicate JSON member.");
                RejectDuplicates(property.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
            foreach (var item in element.EnumerateArray()) RejectDuplicates(item);
    }

    public static string Validate(string ticket, JsonElement candidate)
    {
        if (candidate.ValueKind != JsonValueKind.Object) return "shape";
        var fields = candidate.EnumerateObject().Select(p =>
            p.Name).ToHashSet(StringComparer.Ordinal);
        if (!fields.SetEquals(["serviceCode", "durationDays", "evidence"])) return "shape";
        var service = candidate.GetProperty("serviceCode");
        if (service.ValueKind != JsonValueKind.String || service.GetString() != "database.dev")
            return "catalogue";
        var days = candidate.GetProperty("durationDays");
        if (days.ValueKind != JsonValueKind.Null &&
            (days.ValueKind != JsonValueKind.Number || !days.TryGetInt32(out var number) || number < 1))
            return "duration";
        var evidence = candidate.GetProperty("evidence");
        if (evidence.ValueKind != JsonValueKind.String ||
            string.IsNullOrEmpty(evidence.GetString()) ||
            !ticket.Contains(evidence.GetString()!, StringComparison.Ordinal))
            return "evidence";
        return days.ValueKind == JsonValueKind.Null ? "clarify" : "candidate";
    }

    public static void Run(string? savedPath = null)
    {
        const string ticket = "Development database for 7 days";
        var good = new JsonObject
        {
            ["serviceCode"] = "database.dev", ["durationDays"] = 7, ["evidence"] = "7 days"
        };
        string Test(JsonNode value, string text = ticket) =>
            Validate(text, Parse(value.ToJsonString()));
        Check.That(Test(good) == "candidate", "Expected candidate.");
        var changed = (JsonObject)good.DeepClone();
        changed["approved"] = true;
        Check.That(Test(changed) == "shape", "Unknown writable field accepted.");
        changed = (JsonObject)good.DeepClone();
        changed["durationDays"] = true;
        Check.That(Test(changed) == "duration", "Boolean duration accepted.");
        changed["durationDays"] = 0;
        Check.That(Test(changed) == "duration", "Non-positive duration accepted.");
        changed["durationDays"] = null;
        Check.That(Test(changed) == "clarify", "Missing duration was invented.");
        changed = (JsonObject)good.DeepClone();
        changed["evidence"] = "manager approved";
        Check.That(Test(changed) == "evidence", "Absent evidence accepted.");
        changed = (JsonObject)good.DeepClone();
        changed["serviceCode"] = "unknown";
        Check.That(Test(changed) == "catalogue", "Unknown catalogue code accepted.");
        Check.That(Test(new JsonArray("database.dev", 7)) == "shape", "Array accepted.");
        Check.That(Test(good, "I do not want a Development database for 7 days") == "candidate",
            "The counterexample must expose the substring rule's limit.");
        const string ambiguous = "Development database until sprint end";
        var fixture = new JsonObject
        {
            ["serviceCode"] = "database.dev", ["durationDays"] = null,
                ["evidence"] = "until sprint end"
        };
        Check.That(Test(fixture, ambiguous) == "clarify", "Expected clarification.");
        fixture["durationDays"] = 7;
        Check.That(Test(fixture, ambiguous) == "candidate",
            "Counterexample no longer demonstrates invented days.");
        Check.Throws<InvalidDataException>(() => Parse("""{"durationDays":3,"durationDays":7}"""));
        Console.WriteLine("Boundary checks pass; semantic negation still needs the task rubric.");
        if (savedPath is not null)
            Console.WriteLine("Saved sprint-end candidate: " +
                Validate(ambiguous, Parse(File.ReadAllText(savedPath))));
    }
}
