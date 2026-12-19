# Chapter 36. When to introduce microservices

Fulfilment now has a team that maintains several provider adapters and releases fixes independently of the ServiceMind web team. It also needs a restricted network path and an identity allowed to create development resources. Sarah can isolate that privilege in a worker process. Chapter 3 recorded that privilege boundary as a revisit trigger, and Chapter 35 listed a separate execution host as its first candidate change. The additional question is whether execution and its data should become a separately owned service.

The team has a concrete reason to evaluate extraction. It still needs to show that the new boundary preserves outstanding work, supports compatible releases and can be operated during a failure. Moving code into a container proves none of those properties by itself.

This chapter makes that decision and walks through moving Fulfilment while Maya’s original database allocation is still unresolved. This is a design walkthrough. The companion does not implement a separately owned Fulfilment service or the ownership transfer described here.

## Define the service boundary

The independent deployment option introduced in Chapter 3 now becomes a candidate for Fulfilment. Its service contracts must allow Requests to collaborate without writing Fulfilment's private data.

A **bounded context** is the scope within which a model's terms have consistent meaning. Requests models reviewed terms and human decisions. Fulfilment models an intended provider operation, its attempts and its known external result. Those meanings already differ before the modules move into separate processes.

A **distributed monolith** is a common description for separate processes that still require coordinated releases and share internal assumptions. Shared-table writes and exact-version dependencies can produce that outcome even when each process has a service name.

Microsoft's architecture guidance describes both independent deployment and the added complexity of distributed communication and operations. The decision here must account for both. [Microservices architecture style](https://learn.microsoft.com/azure/architecture/guide/architecture-styles/microservices)

## Separate three possible decisions

| Choice | What changes | What remains to justify |
| --- | --- | --- |
| Separate privileged worker | Runtime identity and resource boundary | Whether a shared application release is sufficient |
| Independently deployed Fulfilment | Release, contract and support ownership | Whether its data boundary supports that independence |
| Separately owned operation store | Write authority and migration responsibility | How pending and external effects transfer safely |

Chapter 3's decision record assumed that one team owns every release, and named an independent release owner as a revisit trigger. Vary only that assumption. Suppose the web team still owns every release and the only new requirement is a restricted provider credential. A separate worker identity addresses that requirement while leaving the release and operation store together. Now restore the new team’s commitment to deploy and support compatible adapter fixes independently. A shared release would make that team wait for the web team every time a provider changed. The choice turns on which constraint has actually changed.

The same reasoning fits in a small decision map that recommends extraction only when the stated forces are present. The listing below is a standalone mechanism lesson. Save the complete listing as ExtractionDecision.cs outside another project. With .NET 10, run `dotnet run --file ExtractionDecision.cs`.

Each case states which forces apply to Fulfilment. A provider quota is recorded but never read, because a separately deployed Fulfilment shares the same account allowance. Independent release counts only when a team also owns credentials, alerts and uncertain outcomes. If Requests still writes Fulfilment's tables, the data boundary must be repaired before anything moves.

```csharp
// Which change do the stated forces justify for Fulfilment?
var cases = new (string Name, Forces Forces, Choice Expected)[]
{
    ("provider quota limits throughput", new(QuotaBound: true), Choice.KeepModule),
    ("restricted provider credential only", new(RestrictedCredential: true),
        Choice.PrivilegedWorker),
    ("new team releases adapters independently",
        new(RestrictedCredential: true, IndependentRelease: true, OperationalOwner: true),
        Choice.ExtractService),
    ("independent release, shared Fulfilment tables",
        new(IndependentRelease: true, OperationalOwner: true, SharedTableWrites: true),
        Choice.FixDataBoundaryFirst),
    ("independent release, nobody owns incidents",
        new(RestrictedCredential: true, IndependentRelease: true),
        Choice.PrivilegedWorker),
};

foreach (var (name, forces, expected) in cases)
{
    var actual = Decision.Choose(forces);
    Console.WriteLine($"{name} -> {actual}");
    if (actual != expected)
        throw new InvalidOperationException(name);
}

record Forces(bool QuotaBound = false, bool RestrictedCredential = false,
    bool IndependentRelease = false, bool OperationalOwner = false,
    bool SharedTableWrites = false);

enum Choice { KeepModule, PrivilegedWorker, FixDataBoundaryFirst, ExtractService }

static class Decision
{
    // QuotaBound is deliberately not read: a separate deployment shares the same quota.
    public static Choice Choose(Forces f)
    {
        if (f.IndependentRelease && f.OperationalOwner)
            return f.SharedTableWrites ? Choice.FixDataBoundaryFirst : Choice.ExtractService;
        return f.RestrictedCredential ? Choice.PrivilegedWorker : Choice.KeepModule;
    }
}
```

For ServiceMind's hypothetical new team, choose independent Fulfilment deployment and owned operation data. The reason is a combined release and operational responsibility, not an expectation that distribution will make a quota-bound provider faster.

Keep Requests responsible for approval and for the status Maya sees. The allocation command (M9) tells Fulfilment which database case it serves (R42), which terms Priya approved in decision D4 and which allocation to execute (O7). Fulfilment includes those same identifiers when reporting the provider’s result. Notifications can still tell Maya about the approval independently.

**Alternatives.** Conway's law, introduced in Chapter 1, observes that systems tend to mirror the communication structures of the organisations that build them. Microsoft's microservices guidance responds by defining boundaries through domain analysis, then aligning team ownership with them. Fulfilment's bounded context existed before the new team asked to own it, so this chapter follows that order. In the C4 terms of Chapters 1 and 3, Fulfilment would become a separate container, owned and operated by the new team. Chapter 35's strangler fig approach suits work that can run in both places at once, such as that chapter's reads. Provider execution moves once, because two active owners could both act on O7. [Use domain analysis to model microservices](https://learn.microsoft.com/azure/architecture/microservices/model/domain-analysis) · [The C4 model](https://c4model.com/)

## Make the new availability dependency explicit

Daniel's allocation (O84) for his database case (R84) shows the cost. Before starting it, the execution path still requires a current training verdict. After extraction, a direct in-process query becomes a network dependency unless another authority protocol replaces it. Figure 36.1 draws that query beside the broker path.

```mermaid
flowchart TB
    accTitle: Figure 36.1
    accDescr: Requests publishes committed instructions through a broker to an independent Fulfilment service. Fulfilment owns operations and inbox records, queries Requests for current prerequisites, calls the provider and reports committed provider outcomes back through the broker.
    R[Requests and current prerequisites] -->|Committed instruction| B[Broker]
    B --> F[Fulfilment service]
    F --> S[(Owned operations and inbox)]
    F -->|Current prerequisite query| R
    F --> P[Provider]
    F -->|Committed outcome| B
    B --> R
    class B messaging
    class S store
    class P external
```

*Figure 36.1. Fulfilment owns provider execution. Current prerequisite checking remains an explicit dependency on the authority that can answer it.*

Under the policy established in Chapter 24, an unavailable verdict leaves new execution waiting. The last approval event establishes historical approval, not current training validity. A local copy can be useful for diagnosis without becoming sufficient authority to start.

A portable execution grant could change this dependency, but it would require a defined scope, validity period, revocation policy and enforcement boundary. Calling an old event a grant supplies none of those properties.

Readiness is checked again when the outcome returns. A successful provider call does not remove the possibility that cancellation or evidence expiry won during the call. If Daniel's evidence expires during his call, the extracted service must retain Ref84 and report it even when Requests can no longer offer the database for use.

## Design compatible releases

A **compatibility window** is the set of producer, consumer and retained-data versions that may coexist. Define it before allowing independent deployment.

Test independence with two release orders. First deploy the new consumer while the old producer is still sending instructions. Then keep an old consumer running while the new producer adds an optional correlation field. Both versions should allocate the same resource under the same authority.

Change the experiment so the added field narrows permitted access. An old consumer ignoring that field could now grant too much. Ship a compatible reader before sending that instruction, or introduce a separately versioned contract. Independent deployment depends on which versions can safely overlap.

Keep old queued instructions and stored jobs in the tests. Upgrading only the messages generated by the newest producer ignores work that may have waited through an outage. Record which older service image can read any new persisted state before selecting it as a rollback target.

Independent releases also require an owner for credentials, alerts, patching and uncertain provider outcomes. The web team should know whom to contact when O7 cannot be resolved, rather than needing to edit Fulfilment's database themselves.

## Move execution while an allocation is unresolved

Use a separate run of Maya’s database case (R42). The old worker requested the allocation (O7) and lost the reply. The provider may already have created database Ref7. If Maya has since cancelled the request, the new worker may inherit an instruction to release that database (K7).

Stopping message intake does not prove the worker has stopped acting. It may hold a prefetched delivery, a background job or an in-flight provider call. Revoking an identity may also take time to become effective. A database fencing value cannot retract a request already accepted by the provider.

For this worked procedure, choose a controlled execution pause. Drain or terminate old workers, restrict further provider access through the applicable controls, and reconcile outstanding calls before enabling the new owner. If the provider cannot determine whether O7 exists, keep O7 unresolved. The migration must not manufacture certainty. Figure 36.2 follows the pause from the old worker to the new owner.

```mermaid
sequenceDiagram
    accTitle: Figure 36.2
    accDescr: Pause the old worker, look up original O7 and transfer the retained ledger with execution stopped. If O7 stays uncertain, it stays unresolved and no fresh allocation starts. After the old owner is fenced, enable the new one. If the case is currently cancelled, it releases the original Ref7 under K7.
    participant O as Migration operator
    participant W as Old worker
    participant P as Provider
    participant N as New Fulfilment service
    participant R as Requests
    O->>W: Stop intake and execution under control
    O->>P: Reconcile original O7
    P-->>O: Ref7 found or outcome still uncertain
    Note over O,N: If O7 stays uncertain, keep it unresolved and start no fresh allocation
    O->>N: Transfer ledger and ownership while paused
    O->>N: Verify retained identities and compatible state
    O->>N: Enable execution after old owner is fenced
    N-->>R: Report retained outcome for O7
    R-->>N: Current cancellation requires K7
    N->>P: Release the original Ref7 under K7
```

*Figure 36.2. The new owner inherits an existing operation and its liabilities. An uncertain provider outcome blocks a fresh allocation rather than justifying one.*

1. **Inventory active effects.** Include pending jobs, inbox entries, outbox rows, schedules, uncertain attempts, resources and releases.
2. **Pause intake and execution.** Record how each old worker is prevented from initiating further effects. Account for in-flight calls separately.
3. **Reconcile provider state.** Look up original operation keys. Record unresolved cases instead of assigning replacement identities.
4. **Copy consistent state.** Preserve message identifiers, consumer scope, O7, Ref7, K7 and supported payload versions.
5. **Verify the copy.** Compare identity sets and relationships, including obligations absent from the main queue.
6. **Transfer authority once.** Make the new store and execution owner authoritative before resuming. Route new deliveries to that owner.
7. **Test replay and denial.** Repeat M9 and require the same O7. Verify the web identity cannot administer provider resources.
8. **Exercise rollback constraints.** Pause and reconcile again before reversing ownership. Check that the old image can interpret all retained state.

Do not start the previous image against the previous database as a convenient rollback while the new service still operates. That creates two plausible owners of the same outside effect.

## Decide whether the extraction succeeded

Compare the reason for extraction with observed outcomes. Can the provider team release a compatible adapter change without a web release? Does a provider fault leave intake and current status usable? Does the privilege test deny provider administration from the web host?

Then account for the cost. There is a new deployment, another data recovery procedure and a network dependency for current prerequisites. Trace and incident ownership must cross the boundary. If the team cannot support those obligations, the simpler worker split may remain the better arrangement.

Keep the extraction decision with its acceptance evidence. A larger service count is not an acceptance condition. Independent release, restricted privilege and recoverable outstanding work are.

### Exercise the decision

Requests is unavailable, but Fulfilment has a ten-minute-old approval event and a valid-looking cached training receipt. May it start Daniel’s database allocation?

Under this book's strict current-check policy, it waits. The cache cannot establish that no revocation or cancellation occurred. If availability requirements make that choice unacceptable, write a different authority protocol and its residual risks before changing the implementation.

## Run, expect, break

**Run.** Save the listing from "Separate three possible decisions" as ExtractionDecision.cs in an empty folder outside another project, then run it from that folder.

```powershell
dotnet run --file ExtractionDecision.cs
```

**Expect.** Five decisions, one per case:

```text
provider quota limits throughput -> KeepModule
restricted provider credential only -> PrivilegedWorker
new team releases adapters independently -> ExtractService
independent release, shared Fulfilment tables -> FixDataBoundaryFirst
independent release, nobody owns incidents -> PrivilegedWorker
```

Only the third case recommends a service, because only that case combines independent release, an operational owner and no shared-table writes. The quota case keeps Fulfilment where it is.

**Break.** Treat speed as a reason to extract. Change the first condition in `Decision.Choose` to `if ((f.IndependentRelease && f.OperationalOwner) || f.QuotaBound)`. The first case now fails:

```text
provider quota limits throughput -> ExtractService
Unhandled exception. System.InvalidOperationException: provider quota limits throughput
```

The map now recommends a service for a bottleneck that the separate deployment would still share. That is the expectation the chapter rejects when it chooses extraction for release and operational ownership instead.

Chapter 37, *Applying the architecture to another business domain*, tests whether the method transfers to a different business. The boundaries remain useful, but the business decisions and recovery actions will change.

[Book contents](../CONTENTS.md) · [Previous chapter](35-evolving-the-modular-monolith.md) · [Next chapter](37-applying-the-architecture-to-another-business-domain.md)
