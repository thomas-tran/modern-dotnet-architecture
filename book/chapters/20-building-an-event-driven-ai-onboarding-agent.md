# Chapter 20. Building an event-driven AI onboarding agent

Priya has approved revision 2 of Maya’s database request, R42, with its three-day terms. Her decision is D4. Chapters 16–18 followed a different ticket, one whose duration was unclear; this chapter returns to the approved case.

The database request was one part of Maya's larger goal. Before Monday's pairing session she needs repository access, a workspace, team tools, a database and a training assignment. The application now has enough vocabulary to represent those outcomes separately.

An **agent** is software that selects an operation or tool in pursuit of a goal, from what it observes. An AI agent makes that selection with a model. Each tool is an application capability exposed through an adapter, as in Chapter 19. A **plan** records the accepted tasks and their parameters. A **coordinator** decides which approved tasks may start and tracks their outcomes.

Use those responsibilities to build ServiceMind's onboarding assistant. It can draft catalogue tasks, ask for missing information and explain permitted progress. It does not become the owner of resource creation or human approval.

## Turn the request into reviewable tasks

ServiceMind groups Maya’s five onboarding tasks into a plan and gives it the identifier P12. The demo runs in Chapters 14 and 15 already used this plan. The database task in that plan can point to the case Priya already approved (R42). Before counting the database task as complete, ServiceMind checks whether the original allocation meets the plan’s profile and remaining duration.

Priya reviews the plan as a separate decision. Its revision identifies the set of onboarding tasks she saw. The database case has its own revision for the database terms.

| Task | Terms the reviewer can inspect | Evidence of completion |
| --- | --- | --- |
| repository | Inventory repository, contributor role and employee account | Intended entitlement confirmed under current access and training policy. |
| database | Reference to R42, required profile and remaining duration | The database from the original allocation (O7) is ready and meets the plan’s reuse rule. |
| tools | Named Inventory collaboration membership | Existing eligible membership or one attributable grant. |
| workspace | Standard profile and employee association | Usable workspace with current prerequisites. |
| training | Required starter course and assignee | Assignment recorded, independently of course completion. |

The assistant proposes known task types and bounded parameters. Requests validates and presents them for confirmation. Unsupported roles and arbitrary scripts remain outside the catalogue. If “Monday” matters to readiness, confirm the date and time zone instead of treating a generated calendar interpretation as a deadline.

### Establish the prerequisite graph

A **dependency graph** describes which task needs which prior condition. Repository and workspace access require current training-completion evidence. The training task merely assigns the course. It cannot satisfy that evidence requirement by recording an assignment. Figure 20.1 draws the graph for Maya's five tasks.

```mermaid
flowchart TB
    accTitle: Figure 20.1
    accDescr: The approved plan ledger tracks five tasks. It checks R42 reuse, team tools and training assignment independently. Repository and workspace tasks also require completed-training evidence. The plan combines accepted outcomes to report partial, blocked or complete progress.
    Input[Versioned onboarding request] --> Candidate[Propose catalogue tasks]
    Candidate --> Review[Confirm and review P12]
    Review --> Ledger[(Approved required-task ledger)]
    Ledger --> Independent["R42 reuse check<br/>Team tools<br/>Training assignment"]
    Ledger --> Gate[Current access prerequisites]
    Evidence[Completed-training evidence] --> Gate
    Gate --> Access["Repository access<br/>Workspace"]
    Independent --> Results[Separate accepted task outcomes]
    Access --> Results
    Results --> Progress[Partial, blocked or complete]
    class Ledger store
```

*Figure 20.1. The compact groups contain five separately accounted tasks. Training assignment is independent of the evidence required by repository and workspace access.*

Reject a dependency cycle before approval. If two tasks each require the other's completion, neither has a valid starting point. Explain missing prerequisites to the reviewer before presenting a plan as executable.

## Separate the assistant loop from durable execution

The assistant loop observes a conversation or tool result, proposes a next call, receives a classified result and decides whether to continue. A **run budget** limits that conversational work.

The durable coordinator has a different job. It receives an approved task set and accepted facts. It can decide whether all required outcomes exist using ordinary application rules. Running the same planning prompt again would produce another suggestion and cannot recover its unfinished provider work.

Keep human clarification and review in persisted application records. Use explicit commands to resume them. Sinew's pinned lightweight sagas can support bounded message-driven processes with registered state and effects. The pinned release does not provide the general workflow-engine integration described in its workflow design. Its consumer-host saga subscriptions also require separate integration work. [Lightweight saga implementation](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/messaging/lightweight-sagas.md) · [Workflow integration status](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/workflows.md)

That distinction lets the product remain local and understandable. An employee can return tomorrow to saved questions, while an allocation process reconciles O7 without retaining a live model conversation.

## Run a bounded agent-and-progress lesson

Read `src/ServiceMind.Lessons/PlanLesson.cs` and run it from the companion repository root.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- plan
```

It uses recorded tool choices to stand in for model output. No live model, provider, persistent workflow or Sinew adapter is exercised.

The fixture begins after approval. C# records hold snapshots and typed tool proposals; dictionaries index required tasks by task name. A Func parameter is a callable value: AgentTurn asks it for the next proposal, then checks the tool name and arguments before execution. A live model adapter would first need to parse and validate untrusted output into that typed proposal. The dictionary records the original operation for each required task. O7 is reused from R42. Outcome versions are assigned by the corresponding task owner, not by arrival order.

### Which outcome belongs in the plan?

A delayed report arrives for the right employee. Before counting it, the ledger needs the plan revision, task name, original operation and the version assigned by that task’s owner. Follow the two returns in Record. One disposes of a stale plan. The other recognises a repeated or older outcome within the accepted plan.

```csharp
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
```

### When can Maya be told that the plan is complete?

Read Status with only four ready task records present. The method can see that the recorded tasks are ready, but its count is still short. A missing workspace result therefore leaves the plan pending. If the repository reports a block, that more actionable condition wins.

```csharp
        public string Status()
        {
            if (outcomes.Values.Any(o => o.State == "blocked")) return "needs-intervention";
            if (outcomes.Values.Any(o => o.State == "uncertain")) return "reconciling";
            if (outcomes.Count == Required.Count && outcomes.Values.All(o => o.State == "ready"))
                return "complete";
            return "pending";
        }
```

### Which proposal can reach a tool?

The fixture feeds recorded proposals to this loop. Follow a status read with a finish proposal, then try proposing approval on the first step. Only a permitted status read reaches the ledger. When the budget runs out, the loop returns its accumulated history so the caller can explain where it stopped.

```csharp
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
```

Expect two output lines in the terminal, rather than a chat screen. The recorded tool choices make this an executable decision model; the later application handoff explains where a model and persisted coordinator would connect.

```text
P12 accounts for original task identities, stale results and current outcomes.
Recorded agent choices read scoped progress; forbidden calls and budget overrun stop.
```

1. **Read the first snapshot.** The repository owner reports a block. The permitted tool read returns needs-intervention, which the assistant can explain to Maya.
2. **Resolve one task.** The repository owner reports a later ready outcome. With no workspace entry, the plan now reads pending. Another status read can observe that change but cannot cause it.
3. **Resolve the final uncertainty.** An uncertain workspace result brings the plan into reconciliation. Its owner’s newer ready result completes the plan. Delivering the older uncertain result again leaves it complete. Follow both versions in the [complete fixture](../../src/ServiceMind.Lessons/PlanLesson.cs).

The RecordedChoices function makes the tests repeatable. Replacing it with a model adapter adds generation and tool-selection quality questions. It does not remove the registry, argument checks or run budget.

**Alternatives.** Chapter 19 exposed an operation as an in-process `AIFunction` or through a Model Context Protocol server. Microsoft.Extensions.AI's function-invoking chat client then runs the call loop for up to `MaximumIterationsPerRequest` rounds, 40 by default. Microsoft Agent Framework 1.0 builds agents and checkpointed graph workflows on the same abstractions. These replace `RecordedChoices` and the loop in `AgentTurn`, not the ledger. Register only readPlanStatus, set the iteration limit to the run budget you chose, and keep P12's progress with the durable coordinator. [Microsoft Agent Framework overview](https://learn.microsoft.com/agent-framework/overview/) · [.NET and the Model Context Protocol](https://learn.microsoft.com/dotnet/ai/get-started-mcp)

The ledger is in memory for this lesson. The durable application must commit outcome, handling evidence and any newly ready commands together, using the transaction techniques in Part III. Its read policy must establish real actor and grant scope. Chapter 21 establishes the actor, and Chapter 22 develops the current-authority checks on its grant.

## Implement the complete plan handoff

Follow Maya’s onboarding plan (P12) in Figure 20.2, from the assistant’s draft to the teams and systems that carry out its tasks.

```mermaid
sequenceDiagram
    accTitle: Figure 20.2
    accDescr: Maya confirms the assistant's proposed plan terms. Priya approves a specific P12 revision. Requests commits the decision and obligation to launch. The coordinator checks reuse, dispatches eligible tasks and retains owner-reported results. The assistant reads the progress Requests permits.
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

*Figure 20.2. Human acceptance and durable launch precede provider work. The assistant reads a projection of progress while task owners establish actual outcomes.*

Implement in dependency order.

1. Save the original request and candidate under its trusted input version.
2. Validate known task types, parameters, duplicate-task policy and prerequisite graph.
3. Record employee confirmation and present one exact plan revision for review.
4. Commit the human decision and launch instruction together.
5. Create the required-task ledger using stable task and operation identities.
6. Recheck the database reference before reusing O7. If R42 no longer satisfies policy, report the block and require the chosen replacement path.
7. Launch ready work and accept each result under its owner, version and original intention.
8. Return a permitted progress projection that identifies pending, blocked and uncertain tasks separately.

The onboarding demo implements this sequence across two modules. `IntakeAnalysis` in the host validates the candidate, which Requests saves with the case. Requests records confirmation and commits the decision with its `FulfilRequestV1` instruction. Fulfilment keeps the task ledger with stable operation identities and reports each task's outcome with `ResourceProvisionedV1`. Requests accepts each outcome against the current case and makes the case ready only when every required task has an accepted outcome, the same count the lesson's `Status` makes. The host composes the progress projection from both modules. The executable fixture isolates accounting and the bounded tool loop. [Fulfilment module](../../src/Modules/Fulfilment/ServiceMind.Fulfilment/FulfilmentModule.cs)

## Add Sinew mechanisms where the plan needs them

A reminder for Priya and an expiry check for a temporary resource are **scheduled messages**, retained instructions with a due time. Scheduling must share the relevant business transaction when both belong to one promise. A recipient still checks current state when cancellation races sending.

A short allocation-and-release saga can remember O7, Ref7 and K7. Its handlers compute transitions and stage effects without making provider calls. Register its definition explicitly using the pinned implementation. Keep a separate qualification case for its actual transport path.

A progress explanation can use an in-process **stream query**, a sequence enumerated over time. Ending the stream should release its resources. It does not cancel durable onboarding. HTTP streaming requires its own endpoint in the pinned version. Chapter 22 decides what a stream may keep showing after its caller's permission changes.

Chapter 8's route manifest can expose an accidental addition of Agent to the plan-approval operation. It complements behavioural access tests. [Scheduling](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/messaging/scheduling.md) · [Streaming](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/handlers/streaming.md) · [Manifest checks](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/security/manifest.md)

## Keep partial progress useful

Suppose Maya asks the assistant, “Can I start pairing?” Pause the fixture at its first status read. The database, tools and training assignment have reported ready. The repository is blocked. No workspace result has arrived. Write one sentence the assistant could defend from those records.

> Your database and team tools have reported ready. Your starter course is assigned. Repository access is blocked, and I’m still waiting for the workspace result.

There are two different follow-up questions. Maya can ask what is holding up the repository, which requires a permitted source for the reason. She can also ask to use the database on its own, which requires the current partial-access policy. A progress read supplies the facts for the first sentence. It grants no new access.

Cancellation requires attribution and accepted scope. Preserve a repository role held before P12. A reused R42 resource can be released only when cancellation is authorised for that case and no other accepted use still depends on it. Target the original reference and keep cleanup visible. Chapter 38 works that shared-ownership decision.

A second model is justified only if it supplies a useful, independently evaluated check. It is unnecessary for counting required outcomes or applying a known duration limit. If one role compares a complex plan with separate authorised evidence, preserve its source version and measure whether it catches errors often enough to justify its additional calls.

### Exercise the boundary

Add an optional welcome notification. Decide whether its failure prevents onboarding completion. An independent observer can fail while required resource outcomes remain complete. Encode that decision in the required task set.

Then let the recorded choices request approvePlan and read P99. The fixture stops both. Those local registry tests do not establish that the real approval route or status API is protected against direct calls.

## Run, expect, break

**Run.** From the repository root, run the lesson from "Run a bounded agent-and-progress lesson".

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- plan
```

**Expect.** The two lines shown after the `AgentTurn` excerpt, beginning with `P12 accounts for original task identities, stale results and current outcomes.`

**Break.** In `Status`, delete `outcomes.Count == Required.Count &&` from the completion check. Rebuild the project in Release, run `plan` again and restore the line afterwards. The lesson stops with `LessonFailure: Missing workspace counted as complete.` After the repository's later ready result, four ready tasks and no workspace result now satisfy the check. Completion of Maya's onboarding plan, P12, has to count the required tasks, not only the ready results that happen to have arrived.

The fixture's refusals stop at the assistant's tool list. The server's gate from Chapter 19 and the progress read policy both depend on knowing who is really calling. Chapter 21, *Designing identity and authorisation boundaries*, establishes that caller for a browser, a tool call and a worker. Chapter 22 then decides what the assistant may read for Maya, and for how long.

[Book contents](../CONTENTS.md) · [Previous chapter](19-exposing-application-capabilities-as-tools.md) · [Next chapter](21-designing-identity-and-authorisation-boundaries.md)
