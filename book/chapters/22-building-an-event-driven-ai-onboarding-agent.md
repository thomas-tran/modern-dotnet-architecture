# Chapter 22. Building an event-driven AI onboarding agent

Return to the main R42 history: Priya approved three-day revision 2 as D4. Chapters 18–21 used an alternative ambiguous intake to test interpretation; they did not replace that accepted decision.

The database request was one part of Maya's larger goal. Before Monday's pairing session she needs repository access, a workspace, team tools, a database and a training assignment. The application now has enough vocabulary to represent those outcomes separately.

An **AI agent** selects an operation or tool in response to a goal and observations. A **tool** exposes an application capability through a defined contract. A **plan** records the accepted tasks and their parameters. A **coordinator** decides which approved tasks may start and tracks their outcomes.

Use those responsibilities to build ServiceMind's onboarding assistant. It can draft catalogue tasks, ask for missing information and explain permitted progress. It does not become the owner of resource creation or human approval.

## Turn the request into reviewable tasks

P12 is the onboarding plan. It is distinct from database case R42. R42 already has three-day review revision 2 and decision D4. A plan reference to that case cannot authorise a second database.

The accepted plan has its own revision. Its review covers additional tasks and the rule for reusing an existing resource. Identical revision numbers on P12 and R42 do not mean they represent the same history.

| Task | Terms the reviewer can inspect | Evidence of completion |
| --- | --- | --- |
| repository | Inventory repository, contributor role and employee account | Intended entitlement confirmed under current access and training policy. |
| database | Reference to R42, required profile and remaining duration | Current accepted O7 outcome satisfies the reuse rule. |
| tools | Named Inventory collaboration membership | Existing eligible membership or one attributable grant. |
| workspace | Standard profile and employee association | Usable workspace with current prerequisites. |
| training | Required starter course and assignee | Assignment recorded, independently of course completion. |

The assistant proposes known task types and bounded parameters. Requests validates and presents them for confirmation. Unsupported roles and arbitrary scripts remain outside the catalogue. If “Monday” matters to readiness, confirm the date and time zone instead of treating a generated calendar interpretation as a deadline.

### Establish the prerequisite graph

A **dependency graph** describes which task needs which prior condition. Repository and workspace access require current training-completion evidence. The training task merely assigns the course. It cannot satisfy that evidence requirement by recording an assignment.

```mermaid
flowchart TB
    Input[Versioned onboarding request] --> Candidate[Propose catalogue tasks]
    Candidate --> Review[Confirm and review P12]
    Review --> Ledger[Approved required-task ledger]
    Ledger --> Independent["R42 reuse check<br/>Team tools<br/>Training assignment"]
    Ledger --> Gate[Current access prerequisites]
    Evidence[Completed-training evidence] --> Gate
    Gate --> Access["Repository access<br/>Workspace"]
    Independent --> Results[Separate accepted task outcomes]
    Access --> Results
    Results --> Progress[Partial, blocked or complete]
```

*Figure 22.1. The compact groups contain five separately accounted tasks. Training assignment is independent of the evidence required by repository and workspace access.*

Reject a dependency cycle before approval. If two tasks each require the other's completion, neither has a valid starting point. Explain missing prerequisites to the reviewer before presenting a plan as executable.

## Separate the assistant loop from durable execution

The assistant loop observes a conversation or tool result, proposes a next call, receives a classified result and decides whether to continue. A **run budget** limits that conversational work.

The durable coordinator has a different job. It receives an approved task set and accepted facts. It can decide whether all required outcomes exist using ordinary application rules. Running the same planning prompt again would produce another suggestion and cannot recover its unfinished provider work.

Keep human clarification and review in persisted application records. Use explicit commands to resume them. Sinew's pinned lightweight sagas can support bounded message-driven processes with registered state and effects. The pinned release does not provide the general workflow-engine integration described in its workflow design. Its consumer-host saga subscriptions also require separate integration work. [Lightweight saga implementation](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/docs/guide/messaging/lightweight-sagas.md) · [Workflow integration status](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/docs/guide/workflows.md)

That distinction lets the product remain local and understandable. An employee can return tomorrow to saved questions, while an allocation process reconciles O7 without retaining a live model conversation.

## Run a bounded agent-and-progress lesson

Read `src/ServiceMind.Lessons/PlanLesson.cs` and run it from the companion repository root.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- plan
```

It uses recorded tool choices to stand in for model output. No live model, provider, persistent workflow or Sinew adapter is exercised.

The fixture begins after approval. C# records hold snapshots and typed tool proposals; dictionaries index required tasks by task name. A Func parameter is a callable value: AgentTurn asks it for the next proposal, then checks the tool name and arguments before execution. A live model adapter would first need to parse and validate untrusted output into that typed proposal. The dictionary records the original operation for each required task. O7 is reused from R42. Outcome versions are assigned by the corresponding task owner, not by arrival order.

```csharp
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
```

Expect two output lines in the terminal, rather than a chat screen. The recorded tool choices make this an executable decision model; the later application handoff explains where a model and persisted coordinator would connect.

```text
P12 accounts for original task identities, stale results and current outcomes.
Recorded agent choices read scoped progress; forbidden calls and budget overrun stop.
```

Read the two mechanisms separately.

1. **Match each outcome.** Plan, revision, task and operation must identify the accepted intention. A stale plan cannot contribute to the current ledger.
2. **Compare owner versions.** An older or repeated snapshot cannot overwrite newer progress. A changed state under the same version is a conflict.
3. **Calculate business completion.** A blocked task is actionable. An uncertain task needs reconciliation. Complete requires all required tasks to be ready.
4. **Read through the tool boundary.** The fixture permits only P12. Another plan raises a scope failure.
5. **Execute a proposed tool by name.** Only readPlanStatus reaches the read function. A proposed approvePlan stops before any handler.
6. **Bound the loop.** Repeated read requests exhaust the two-step test budget. A finish proposal returns the observed history for an explanation.
7. **Accept later progress from its owner.** The example supplies a new repository result after evidence becomes current, then the workspace result. Completion follows those accepted outcomes.

The RecordedChoices function makes the tests repeatable. Replacing it with a model adapter adds generation and tool-selection quality questions. It does not remove the registry, argument checks or run budget.

The ledger is in memory for this lesson. The durable application must commit outcome, handling evidence and any newly ready commands together, using the transaction techniques in Part III. Its read policy must establish real actor and grant scope. Chapter 23 develops those current-authority checks.

## Implement the complete plan handoff

Follow P12 from candidate to resource operations.

```mermaid
sequenceDiagram
    participant M as Maya
    participant A as Assistant
    participant R as Requests
    participant P as Priya
    participant C as Plan coordinator
    participant T as Task owners
    M->>A: Explain onboarding needs
    A-->>M: Candidate tasks and missing questions
    M->>R: Confirm complete plan terms
    R-->>P: Present P12 at exact plan revision
    P->>R: Approve that revision
    R->>R: Commit plan decision and launch obligation
    R-->>C: Start approved plan under original identity
    C->>C: Record required tasks and check R42 reuse
    C-->>T: Issue work whose prerequisites are current
    T-->>C: Report owner-versioned outcomes
    A->>R: Read permitted progress
    R-->>A: Partial result and allowed next action
```

*Figure 22.2. Human acceptance and durable launch precede provider work. The assistant reads a projection of progress while task owners establish actual outcomes.*

Implement in dependency order.

1. Save the original request and candidate under its trusted input version.
2. Validate known task types, parameters, duplicate-task policy and prerequisite graph.
3. Record employee confirmation and present one exact plan revision for review.
4. Commit the human decision and launch instruction together.
5. Create the required-task ledger using stable task and operation identities.
6. Recheck the database reference before reusing O7. If R42 no longer satisfies policy, report the block and require the chosen replacement path.
7. Launch ready work and accept each result under its owner, version and original intention.
8. Return a permitted progress projection that identifies pending, blocked and uncertain tasks separately.

This is the integration walkthrough for the future application coordinator. The executable fixture isolates accounting and the bounded tool loop.

## Add Sinew mechanisms where the plan needs them

A reminder for Priya and an expiry check for a temporary resource are **scheduled messages**, retained instructions with a due time. Scheduling must share the relevant business transaction when both belong to one promise. A recipient still checks current state when cancellation races sending.

A short allocation-and-release saga can remember O7, Ref7 and K7. Its handlers compute transitions and stage effects without making provider calls. Register its definition explicitly using the pinned implementation. Keep a separate qualification case for its actual transport path.

A progress explanation can use an in-process **stream query**, a sequence enumerated over time. Ending the stream should release its resources. It does not cancel durable onboarding. Sinew checks stream access at entry, so a long-lived stream needs an application policy for permission changes during enumeration. HTTP streaming requires its own endpoint in the pinned version.

The route manifest can expose an accidental addition of Agent to the plan-approval operation. It complements behavioural access tests. [Scheduling](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/docs/guide/messaging/scheduling.md) · [Streaming](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/docs/guide/handlers/streaming.md) · [Manifest checks](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/docs/guide/security/manifest.md)

## Keep partial progress useful

Suppose Maya asks the assistant, “Can I start pairing?” Pause the fixture at its first status read. The database, tools and training assignment have reported ready. The repository is blocked. No workspace result has arrived. Write one sentence the assistant could defend from those records.

> Your database and team tools have reported ready. Your starter course is assigned. Repository access is blocked, and I’m still waiting for the workspace result.

There are two different follow-up questions. Maya can ask what is holding up the repository, which requires a permitted source for the reason. She can also ask to use the database on its own, which requires the current partial-access policy. A progress read supplies the facts for the first sentence. It grants no new access.

Cancellation requires attribution and accepted scope. Preserve a repository role held before P12. A reused R42 resource can be released only when cancellation is authorised for that case and no other accepted use still depends on it. Target the original reference and keep cleanup visible. Chapter 40 works that shared-ownership decision.

A second model is justified only if it supplies a useful, independently evaluated check. It is unnecessary for counting required outcomes or applying a known duration limit. If one role compares a complex plan with separate authorised evidence, preserve its source version and measure whether it catches errors often enough to justify its additional calls.

### Exercise the boundary

Add an optional welcome notification. Decide whether its failure prevents onboarding completion. An independent observer can fail while required resource outcomes remain complete. Encode that decision in the required task set.

Then let the recorded choices request approvePlan and read P99. The fixture stops both. Those local registry tests do not establish that the real approval route or status API is protected against direct calls. Chapter 23 tests the server even when a caller bypasses the assistant's tool list.

[Book contents](../CONTENTS.md) · [Previous chapter](21-retrieval-augmented-generation-and-knowledge-boundaries.md) · [Next chapter](23-governing-agent-identity-capabilities-and-human-approval.md)
