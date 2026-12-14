# Chapter 37. Evolving the modular monolith

**Architectural evolution** changes a system as its requirements, workload and ownership become better understood. **Migration** moves code, data or execution through a controlled transition. **Compatibility** allows overlapping versions to collaborate safely. A **revisit trigger** identifies evidence that should reopen an earlier decision.

A modular monolith gives ServiceMind a coherent starting deployment. It also gives the team boundaries to evaluate as the application grows. This chapter revisits those boundaries without presuming that growth requires distribution.

## Begin with observed pressure

A new feature can reveal missing ownership. A second team can need an independent release. A provider role can require isolation. A model workload can compete for memory with short HTTP queries. Each is a different pressure and may justify a different response.

Start with an incident or measured constraint, not a preferred target diagram. If a support projection requires access to private credential data, the first fix may be a narrower contract. If a long-running query blocks approval writes, the first fix may be query/index design. A new service adds little if it retains the same problematic shared writes.

The decision record should identify the present limitation, alternatives, expected improvement, new operating responsibility and rollback.

## Preserve ownership through change

```mermaid
flowchart LR
    Before[One ServiceMind deployment] --> Boundary[Explicit Requests and Fulfilment contracts]
    Boundary --> OptionA[Retain host and tune bottleneck]
    Boundary --> OptionB[Split worker runtime]
    Boundary --> OptionC[Separate owner and data]
    OptionA --> Evidence[Repeat the original acceptance journey]
    OptionB --> Evidence
    OptionC --> Evidence
```

*Figure 37.1. Several evolutions can address a constraint. Each must preserve the business journey and demonstrate the claimed improvement.*

A module can become better isolated without moving processes. Separate assemblies, narrow contracts and schema ownership can reduce accidental coupling. Conversely, moving a module to a process while leaving shared table writes can retain the most expensive dependencies.

The question is which boundary needs stronger enforcement and why. Use the capability and transaction maps from Chapters 8 and 14 to trace effects.

## Design a data transition

Suppose Fulfilment eventually needs its own database. Inventory its operation rows, inbox, outgoing messages, pending schedules and cleanup obligations. Migrating only completed jobs loses the work the system still owes.

Choose a cutover strategy appropriate to the workload. A brief pause can simplify a small controlled environment. An online transition needs a consistent snapshot, capture of concurrent changes and a verified handoff. Duplicate overlap can be reconciled by stable identities; an unnoticed gap can strand operations.

Restrict write ownership during transition. Dual writers require an explicit consistency design and conflict policy. “Write to both databases for a while” creates another dual-write problem if either commit can fail independently.

## Walk an evolution decision

```mermaid
sequenceDiagram
    participant T as Team
    participant O as Current system
    participant N as Candidate arrangement
    participant H as Acceptance harness
    T->>O: Observe concrete limitation
    T->>N: Implement one boundary change
    H->>O: Record baseline behaviour
    H->>N: Repeat same journey and failures
    H-->>T: Correctness, capacity and operating evidence
    T->>T: Accept, revise or roll back the change
```

*Figure 37.2. A migration is judged against the original requirement and behaviour, including recovery.*

1. **Name the pressure.** Define the current problem and the evidence supporting it.
2. **Map affected guarantees.** Identify approval, delivery, provider and operator behaviours that must survive.
3. **Choose the smallest sufficient change.** Compare code, configuration, host and data changes.
4. **Plan overlapping versions.** Account for queued messages and persisted process state.
5. **Move outstanding work safely.** Reconcile identities before and after cutover.
6. **Repeat failure exercises.** Include broker outage, stale revision and late provider success.
7. **Record the new limit.** An accepted change creates new dependencies and revisit conditions.

## Manage the growing catalogue

Adding repository access or another provider can reveal a domain concept that was previously hidden. Keep raw intake separate from validated resource-specific terms. Avoid expanding one mutable request object until every field is optional.

The approval model may remain shared while eligibility differs by resource. A provider adapter may reuse transport helpers while retaining distinct operation and compensation semantics. Reuse according to meaning rather than matching field names.

The onboarding coordinator needs versioned task definitions. New task types should affect new plans or explicitly reviewed amendments. A code deployment must not silently widen an old approved plan.

## Keep evidence useful

Preserve source and configuration revisions with benchmark and recovery records. When conditions change, the old result remains historical evidence rather than a current capacity claim.

Operator knowledge should evolve alongside the code. A split worker needs separate health, tracing and recovery ownership. A smaller deployment footprint does not compensate for an incident path nobody can diagnose.

## Review the cost of keeping a decision

Evolution does not require changing every earlier choice. Keeping one deployment can remain appropriate after the catalogue grows if the same team owns releases and the workload remains within its envelope.

Record why the decision still holds. That prevents a later reviewer from mistaking continuity for neglect. The record should cite the tested load, failure recovery and team responsibilities that matter.

A new requirement can also invalidate a narrow assumption. If the first implementation allowed direct catalogue reads in one process, an externally owned catalogue may introduce availability and versioning concerns. Revisit that boundary specifically rather than rebuilding every feature around a new platform.

## Try an ownership correction inside the current deployment

Timeline requests direct access to the Requests schema to show a new approval field. Granting it would turn an internal table into a contract. The next schema change would require knowing which columns Timeline reads and when it reads them.

Give the activity view the smaller fact it needs. If historical records need the field too, run a backfill that reads through a permitted query or approved export. Test one old activity and a new approval created during the transition. The display should become complete without giving Timeline authority to change Requests.

If the updated view still creates an unacceptable database load, you have a separate, measured reason to evaluate storage or execution isolation. Resolve the ownership problem first so that a later move has a stable boundary to preserve.

## Turn a pressure into a bounded experiment

An architectural change needs a baseline and an acceptance condition. Suppose review-page latency rises whenever a model is loaded. That observation suggests resource contention, but it does not yet show which deployment boundary is needed.

First measure the relevant process memory, CPU and request latency under a fixed case mix. Then limit inference concurrency and repeat. If the disturbance remains, move the runner or worker while keeping business ownership unchanged. Only evaluate a separately owned Analysis service when the requirement needs that stronger boundary.

A **fitness check** is a repeatable check that protects a desired architectural property as the system changes. For this reference, examples include no cross-module writes, one intended allocation after redelivery and denial of agent approval. Such checks complement the performance acceptance condition.

## Work a read-model migration without freezing intake

Timeline needs a new current-status projection. Creating an empty table and immediately routing readers to it would hide existing cases. A safe transition needs an initial population and a way to capture concurrent changes.

1. **Choose the source and cutoff.** Identify the authoritative records and source version represented by the backfill.
2. **Begin retaining subsequent changes.** Use the agreed publication or change mechanism before a gap can arise.
3. **Populate the candidate view.** Preserve source identities and versions on derived records.
4. **Apply overlapping changes safely.** Deduplicate by fact identity and use the projection's version policy.
5. **Compare views.** Account for every expected case and investigate mismatches.
6. **Move reads under control.** Keep the documented rollback path until the candidate meets its acceptance condition.
7. **Retire the old path later.** Remove dependencies only after supported callers have moved.

The exact snapshot and capture protocol depends on the store and contracts. This sequence specifies what the implementation must prove. An unqualified timestamp cutoff alone may miss a concurrent commit.

## Keep one writer during an ownership change

Moving a table into another database creates a transition risk. Two writable copies can diverge, and a naive dual write can fail between them. Identify which owner accepts changes at each stage.

A transition can pause new writes briefly, drain in-flight work, copy a verified state and switch ownership. Another workload may need an online migration with explicit capture and reconciliation. Either design requires a measured cutover boundary and a recovery strategy.

Do not let old and new Fulfilment workers create independent O7 records under different stores during overlap. Preserve the operation identity and the authority that decides which worker may execute it. A new network address does not resolve split ownership.

## Record the cost of retaining the current design

Choosing to keep the modular monolith is still a decision. It may preserve simpler deployment while requiring resource limits, stronger internal boundary checks or a scheduled schema-maintenance window. State those consequences.

A revisit trigger should name observable evidence. A second independently responsible team, an unresolvable privilege boundary or measured saturation can justify reopening the design. An arbitrary number of classes or folders is a weaker trigger because it says little about the actual constraint.

Record the reason for a change alongside the contract version and the test that confirms its behaviour. During an upgrade, that record helps the team decide whether an outstanding operation can continue under the new release.

## Exercise and worked reasoning

The model consumes enough memory to disturb review-page latency. Compare limiting inference concurrency, moving the runner to another host and extracting Analysis as a separately owned service.

The first options may address resource pressure while preserving local business ownership. The last adds contracts, deployment and possibly data migration responsibilities. Measure the required improvement and record why the selected change earns those costs.

Then apply a stricter provider privilege requirement. A host split may be justified even without traffic growth. The next chapter examines when independent services become the appropriate response.

[Book contents](../CONTENTS.md) · [Previous chapter](36-scaling-event-consumers-and-ai-workloads.md) · [Next chapter](38-when-to-introduce-microservices.md)
