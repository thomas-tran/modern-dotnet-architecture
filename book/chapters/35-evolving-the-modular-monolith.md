# Chapter 35. Evolving the modular monolith

Alex's capacity experiment leaves two findings. Allocation throughput is constrained by the provider account. Separately, running the model beside the web host creates memory pressure during bursts. A larger Fulfilment deployment would address neither finding by itself.

For the memory finding, the team moves inference into a bounded runner process and tightens the contract through which other modules ask for analysis. For the quota finding, it leaves Fulfilment where it is. Chapter 34 showed that only a larger provider allowance or a lower arrival rate drains that backlog.

Later, Oliver reports a different problem. Timeline owns Maya's activity history, which Chapter 14 built from the approval and status facts that Requests publishes. Those activities never carried Fulfilment's operation detail: each attempt, an uncertain outcome and any release still owed. To investigate stalled work, support built its own screen as a reporting query outside Timeline. The query joins Requests and Fulfilment tables directly, and as those tables grow, its joins delay approval writes.

These pressures concern resources and ownership. They do not yet establish a need for separately owned services. This chapter improves the application boundary first, using a projection migration as the worked change.

## Define what is evolving

Keep the module ownership established in Chapter 7. A separate process can isolate memory or privilege while remaining part of the same application release and owner. Growth alone does not require another service.

**Architectural evolution** changes ownership, process and data arrangements in response to evidence. An **architectural migration** is the controlled movement from one working arrangement to another. It can include the schema migrations of Chapters 5 and 28, but it is larger than any one of them. An architectural migration needs an end condition, an account of overlapping versions and a recovery route.

The modular monolith remains useful while a shared release cycle and local transactions simplify delivery. Its value depends on meaningful boundaries. If a reporting query reads every module's private tables, a single deployment is concealing coupling rather than containing it.

## Choose a change that answers the pressure

| Observed pressure | First candidate change | Evidence required |
| --- | --- | --- |
| Inference competes with web memory | Bound and separate the runner process | Web latency and memory recover under the same analysis load |
| Support's reporting joins delay approval writes | Extend Timeline's owned projection with the missing detail | Approval waits improve and history remains complete |
| Catalogue changes create optional fields everywhere | Separate resource-specific terms and validation | Each slice rejects invalid combinations clearly |
| Provider administration needs narrower privilege | Separate execution identity and host | Web execution cannot use provider administration |
| A new team needs an independent release | Evaluate a service boundary | Compatible contracts and operational ownership exist |

The projection Chapter 14 built for Timeline can serve support's reads as well, without becoming the authority for approval or available provider capacity.

For the worked migration, Timeline builds an extended activity view that carries the operation relationships support needs. Accepted facts from Requests and Fulfilment populate it. Requests continues to own decisions. Fulfilment continues to own provider operations. The migration changes how support reads history, not who may authorise work. Figure 35.1 shows the new read path beside the authority query that support must still make.

```mermaid
flowchart TB
    accTitle: Figure 35.1
    accDescr: Retained Requests decisions and Fulfilment outcomes feed an owned Timeline view used by support. A separate current-authority query goes to Requests before anyone acts on the history.
    R[Requests decisions] --> E[Retained facts]
    F[Fulfilment outcomes] --> E
    E --> T[Timeline projector]
    T --> V[(Owned activity view)]
    V --> Q[Support history screen]
    R --> A[Current authority query]
    Q -. Recheck before action .-> A
    class V store
```

*Figure 35.1. A dedicated history view removes query coupling while preserving the owners of current decisions and provider outcomes.*

## State the acceptance condition before changing code

Today, support's query joins several modules' tables to trace Maya’s database from Priya’s approval (D4) to allocation (O7) and, in the cancellation branch, release (K7). The new activity view must preserve those relationships even if a message arrives late or twice.

Define a stable activity key from the source owner and source fact identity. Store the original case and operation relationships, occurrence time and observation time. Do not use insertion order as proof of business order. A delayed allocation outcome can be observed after a cancellation that it causally preceded at the provider.

Set a visible freshness condition for the new view. The support interface can show its latest processed position or last refresh time. It must still ask Requests for current action eligibility. Catching up the activity table does not convert it into an approval authority.

The migration succeeds when the original history is accounted for, duplicate replay is harmless, and the operational pressure improves under the same query load.

## Design the historical backfill

Chapter 14 distinguished replaying retained delivery from backfilling missing history. The extended view needs history that Timeline never received, such as Fulfilment's earlier operation facts, so retained delivery cannot rebuild it. Here, a **watermark** identifies a source position used to connect that historical copy with later changes.

Imagine two approval changes both stamped 09:00:00. The copy finishes after the first, and the catch-up query asks only for changes later than 09:00:00. The second change disappears between the two reads. With a stable source position, the copier can say “through position 41” and the next reader can start at 42 even when their timestamps match.

A position only helps if positions become visible in order. A database sequence does not guarantee that. Transaction A takes 42 and transaction B takes 43. B commits first, the copier reads through 43, and A's change appears later behind the watermark. Use a position assigned in commit order, such as a log sequence number from PostgreSQL logical decoding, or read only below the oldest position still held by an open transaction.

If Requests and Fulfilment assign positions independently, keep a position for each. Comparing their numbers would invent an ordering neither owner promised.

The listing below is a standalone mechanism lesson. Save the complete listing as HistoricalBackfill.cs outside another project. With .NET 10, run `dotnet run --file HistoricalBackfill.cs`.

The listing replays transactions A and B against four catch-up rules. Each rule copies what had committed when the copy ran, then reads later changes from its own watermark. A rule passes only if no change is missed.

```csharp
// Which watermark lets the catch-up read find every Requests change?
// A change takes its position when its transaction writes it, and becomes visible at commit.
Change[] changes =
[
    new(41, "09:00:00", Commit: 1),
    new(42, "09:00:00", Commit: 3), // transaction A takes 42 but commits last
    new(43, "09:00:00", Commit: 2), // transaction B takes 43 and commits first
];
const int CopiedThrough = 2; // the historical copy reads after the second commit

bool Committed(Change c) => c.Commit <= CopiedThrough;
var copied = changes.Where(Committed).ToArray();
var lastPosition = copied.Max(c => c.Position);
var lastStamp = copied.Max(c => c.Stamp)!;
var oldestOpen = changes.Where(c => !Committed(c)).Min(c => c.Position);

var cases = new (string Rule, Func<Change, bool> Copy, Func<Change, bool> CatchUp,
    string Expected)[]
{
    ($"positions after {lastPosition}", Committed, c => c.Position > lastPosition,
        "missed 42"),
    ($"stamps after {lastStamp}", Committed,
        c => string.CompareOrdinal(c.Stamp, lastStamp) > 0, "missed 42"),
    ($"positions from oldest open {oldestOpen}",
        c => Committed(c) && c.Position < oldestOpen, c => c.Position >= oldestOpen,
        "complete"),
    ($"commit order after {CopiedThrough}", Committed, c => c.Commit > CopiedThrough,
        "complete"),
};

foreach (var (rule, copy, catchUp, expected) in cases)
{
    // The catch-up read runs later, after every transaction has committed.
    var missed = changes.Where(c => !copy(c) && !catchUp(c)).Select(c => c.Position);
    var actual = missed.Any() ? $"missed {string.Join(", ", missed)}" : "complete";
    Console.WriteLine($"{rule} -> {actual}");
    if (actual != expected)
        throw new InvalidOperationException(rule);
}

record Change(int Position, string Stamp, int Commit);
```

The highest-position and timestamp rules both lose 42, because transaction A was still open when the copy ran. The rules that respect open transactions or commit order find it.

Choose how to obtain a consistent history. In a small lab, a controlled write pause and snapshot may be enough. An online system needs a qualified snapshot and change-capture or retained-event procedure. An outbox that deletes delivered rows is not automatically a permanent replay archive.

For this design, assume each owner can export the required accepted history and a corresponding change position. If that capability does not exist, build it or choose the controlled pause. Do not proceed with a backfill that cannot account for changes made during the copy.

The activity upsert must be idempotent because historical export and live delivery may overlap. Its key prevents duplicate entries; its payload rules must also detect conflicting facts rather than silently replacing history.

## Walk the migration

This is a design walkthrough. The companion does not contain the support view or its migration. Figure 35.2 shows where the historical copy and the later changes meet.

```mermaid
sequenceDiagram
    accTitle: Figure 35.2
    accDescr: Export history with corresponding source positions and build the new view. Replay retained changes, accepting overlap by fact identity. Reconcile identities and lag before switching a portion of support reads to the view.
    participant O as Operator
    participant S as Source owners
    participant T as New Timeline projector
    participant V as Activity view
    participant Q as Support query
    O->>S: Obtain history and matching positions
    S-->>T: Export accepted facts
    T->>V: Upsert by source and fact identity
    S-->>T: Replay later retained changes
    T->>V: Apply overlap idempotently
    O->>V: Reconcile identities and lag
    O->>Q: Switch a controlled share of reads
    Q->>V: Query owned activity view
```

*Figure 35.2. Historical copy and later changes meet at verified source positions. Switching reads follows reconciliation, rather than the completion of a copy command.*

1. **Inventory the current read.** Record every field and relationship the support join supplies, including unresolved and cleanup states.
2. **Create the owned view.** Add its schema and projector without removing the existing query.
3. **Define export consistency.** Select the controlled pause or a verified snapshot-and-changes procedure. Save source positions.
4. **Backfill history.** Preserve stable identities and test duplicates, late arrival and conflicting payloads.
5. **Catch up live changes.** Compare source and projected identity sets through known positions. Count totals as an additional check.
6. **Shadow the query.** Run old and new reads for the same cases without exposing the candidate result to users. Investigate differences.
7. **Switch reads gradually.** Record query latency, database waits and view freshness under the original workload.
8. **Retain a compatible fallback.** Keep the old read while the validation window remains open. Remove it only after acceptance.

A count of ten activities in each view is insufficient if they represent different facts. Reconcile identities and important relationships as well as totals.

**Alternatives.** The strangler fig pattern places a facade in front of an old implementation and shifts a growing share of requests to the new one. Step 7 is a small instance; the full pattern suits callers you can intercept at one route or gateway. Expand-and-contract, also called parallel change, alters an existing schema in place, as in Chapter 28. Prefer it when the change stays inside one owner's tables rather than creating a separately owned view. Architecture tests keep the restored boundary from eroding. Chapter 7 introduced them, and Chapter 26 runs them with ArchUnitNET as architectural fitness functions. Add one that fails if a support query reads Requests or Fulfilment tables, so every build checks the rule, not only a review. [Strangler Fig pattern](https://learn.microsoft.com/azure/architecture/patterns/strangler-fig) · [ArchUnitNET](https://github.com/TNG/ArchUnitNET)

## Keep catalogue evolution explicit

The same discipline applies to adding repository access beside database allocation. Store repository terms with their own validation and provider semantics. Do not add a series of nullable database fields until every combination becomes representable.

A shared approval envelope may identify the resource-specific terms being reviewed. It must still bind the human decision to their exact revision. Changing a task template affects new plans or an explicitly reviewed amendment. A deployment cannot silently add repository administration to Maya’s approved onboarding plan, P12.

This is where vertical slices help the evolution. The new operation has a clear input, policy and result. Clean dependency rules keep provider mechanisms outside the policy. Neither requires a universal base request that erases the differences between resources.

## Keep rollback from creating another owner

The projection migration introduces a new read path, so rollback can switch reads back while retaining the new view for diagnosis. Neither path writes decisions. That makes the recovery scope smaller than a transfer of business writes.

A later migration of Fulfilment data is more demanding. It must transfer inbox scope, jobs, provider keys, uncertain attempts, outgoing outcomes and releases. Copying only completed operations loses outstanding obligations.

Never enable a second writer merely because its database copy appears current. Choose one authoritative writer and a handoff procedure that also accounts for in-flight external calls. A database lease can fence local updates without preventing a stale process from sending a provider call. Chapter 36 examines that stronger transition.

### Exercise the decision

The new activity query is faster, but its projector is delayed. Support asks to approve requests from that screen without another read.

Keep the faster history view. Before presenting an enabled action, obtain current authority and terms from Requests, then guard the command again when it executes. The projection's performance benefit does not justify transferring a decision to stale data.

## Run, expect, break

**Run.** Save the listing from "Design the historical backfill" as HistoricalBackfill.cs in an empty folder outside another project, then run it from that folder.

```powershell
dotnet run --file HistoricalBackfill.cs
```

**Expect.** Four lines. The two naive watermarks lose position 42, and the two that respect open transactions or commit order do not:

```text
positions after 43 -> missed 42
stamps after 09:00:00 -> missed 42
positions from oldest open 42 -> complete
commit order after 2 -> complete
```

**Break.** Make transaction A commit first: give position 42 `Commit: 2` and position 43 `Commit: 3`. The first rule now finds everything, so its expected gap disappears and the run stops:

```text
positions after 42 -> complete
Unhandled exception. System.InvalidOperationException: positions after 42
```

When transactions commit in the order they took positions, the highest-position watermark loses nothing. A backfill test therefore needs an out-of-order commit, or it will pass against the unsafe rule.

Chapter 36, *When to introduce microservices*, considers a stronger pressure. A separate team will own provider execution and its release cycle. That changes the operating boundary as well as the code.

[Book contents](../CONTENTS.md) · [Previous chapter](34-scaling-event-consumers-and-ai-workloads.md) · [Next chapter](36-when-to-introduce-microservices.md)
