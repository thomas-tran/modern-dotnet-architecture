namespace ServiceMind.Lessons;

internal static class PlanLesson
{
    private sealed record Outcome(int Version, string State);
    private sealed record ToolCall(string Tool, Dictionary<string, string> Arguments);
    private sealed record Snapshot(string PlanId, string Status, Dictionary<string,
        string> Tasks);
    private static readonly Dictionary<string, string> Required = new(StringComparer.Ordinal)
    {
        ["database"] = "O7", ["repository"] = "P12-repository", ["tools"] = "P12-tools",
        ["workspace"] = "P12-workspace", ["training"] = "P12-training"
    };

    private sealed class Ledger
    {
        private readonly Dictionary<string, Outcome> outcomes = new(StringComparer.Ordinal);

        public string Record(string plan, int revision, string task, string operation,
            int version, string state)
        {
            if ((plan, revision) != ("P12", 2)) return "stale-plan";
            if (!Required.TryGetValue(task, out var expected) || expected != operation)
                throw new InvalidDataException("Result does not belong to an accepted task.");
            if (state is not ("ready" or "blocked" or "uncertain") || version < 1)
                throw new InvalidDataException("Invalid outcome state or version.");
            if (outcomes.TryGetValue(task, out var previous) && version <= previous.Version)
            {
                if (version == previous.Version && state != previous.State)
                    throw new InvalidDataException("Same outcome version has different state.");
                return "old-or-duplicate";
            }
            outcomes[task] = new(version, state);
            return "recorded";
        }

        public string Status()
        {
            if (outcomes.Values.Any(o => o.State == "blocked")) return "needs-intervention";
            if (outcomes.Values.Any(o => o.State == "uncertain")) return "reconciling";
            if (outcomes.Count == Required.Count && outcomes.Values.All(o => o.State == "ready"))
                return "complete";
            return "pending";
        }

        public Snapshot ReadStatus(Dictionary<string, string> arguments)
        {
            if (arguments.Count != 1 || !arguments.TryGetValue("planId",
                out var plan) || plan != "P12")
                throw new UnauthorizedAccessException("Resource outside this fixture.");
            return new("P12", Status(), outcomes.ToDictionary(o => o.Key, o => o.Value.State));
        }
    }

    private static (string Reason, List<Snapshot> History) AgentTurn(
        Ledger ledger, Func<IReadOnlyList<Snapshot>, ToolCall> select, int budget = 2)
    {
        var history = new List<Snapshot>();
        for (var step = 0; step < budget; step++)
        {
            var proposal = select(history.AsReadOnly());
            if (proposal.Tool == "finish")
                return (proposal.Arguments.Count == 0 ? "finished" : "invalid-proposal", history);
            if (proposal.Tool != "readPlanStatus") return ("tool-denied", history);
            try { history.Add(ledger.ReadStatus(proposal.Arguments)); }
            catch (UnauthorizedAccessException) { return ("resource-denied", history); }
        }
        return ("budget-exhausted", history);
    }

    private static Func<IReadOnlyList<Snapshot>,
        ToolCall> RecordedChoices(params ToolCall[] choices)
    {
        var next = 0;
        return _ => choices[next++];
    }

    public static void Run()
    {
        var ledger = new Ledger();
        foreach (var task in new[] { "database", "tools", "training" })
            ledger.Record("P12", 2, task, Required[task], 1, "ready");
        ledger.Record("P12", 2, "repository", Required["repository"], 1, "blocked");
        Check.That(ledger.Status() == "needs-intervention", "Blocked task was hidden.");
        Check.That(ledger.Record("P12", 2, "database", "O7", 1, "ready") == "old-or-duplicate",
            "Duplicate changed progress.");
        Check.That(ledger.Record("P12", 1, "workspace", Required["workspace"], 1,
            "ready") == "stale-plan",
            "Old plan contributed an outcome.");
        Check.Throws<InvalidDataException>(() => ledger.Record("P12", 2, "database", "O7", 1,
            "blocked"));
        Check.Throws<InvalidDataException>(() => ledger.Record("P12", 2, "database",
            "OtherOperation", 2, "ready"));
        var read = new ToolCall("readPlanStatus", new() { ["planId"] = "P12" });
        var finish = new ToolCall("finish", new());
        var result = AgentTurn(ledger, RecordedChoices(read, finish));
        Check.That(result.Reason == "finished" && result.History[0].Status == "needs-intervention",
            "Recorded read did not preserve partial progress.");
        var forbidden = new ToolCall("approvePlan", new() { ["planId"] = "P12" });
        Check.That(AgentTurn(ledger, RecordedChoices(forbidden)).Reason == "tool-denied",
            "Forbidden tool executed.");
        var outside = new ToolCall("readPlanStatus", new() { ["planId"] = "P99" });
        Check.That(AgentTurn(ledger, RecordedChoices(outside)).Reason == "resource-denied",
            "Out-of-scope resource read.");
        result = AgentTurn(ledger, RecordedChoices(read, read, read));
        Check.That(result.Reason == "budget-exhausted" && result.History.Count == 2,
            "Budget not enforced.");
        ledger.Record("P12", 2, "repository", Required["repository"], 2, "ready");
        Check.That(ledger.Status() == "pending", "Missing workspace counted as complete.");
        ledger.Record("P12", 2, "workspace", Required["workspace"], 1, "uncertain");
        Check.That(ledger.Status() == "reconciling", "Uncertainty counted as ready.");
        ledger.Record("P12", 2, "workspace", Required["workspace"], 2, "ready");
        Check.That(ledger.Record("P12", 2, "workspace", Required["workspace"], 1, "uncertain")
            == "old-or-duplicate", "Older outcome overwrote current progress.");
        Check.That(ledger.Status() == "complete", "Accepted outcomes did not complete the plan.");
        Console.WriteLine("P12 accounts for original task identities, " +
            "stale results and current outcomes.");
        Console.WriteLine("Recorded agent choices read scoped progress; " +
            "forbidden calls and budget overrun stop.");
    }
}
