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

## Keep learning artifacts current

A companion snapshot and chapter should evolve together. When an experiment changes the expected state, update its diagram and walkthrough. Retain a tagged historical version if readers need to reproduce the earlier edition.

A working application can drift away from a book whose diagrams still show old ownership. Documentation review therefore belongs in the same change that alters a contract, transaction or recovery path.

## Exercise and worked reasoning

The model consumes enough memory to disturb review-page latency. Compare limiting inference concurrency, moving the runner to another host and extracting Analysis as a separately owned service.

The first options may address resource pressure while preserving local business ownership. The last adds contracts, deployment and possibly data migration responsibilities. Measure the required improvement and record why the selected change earns those costs.

Then apply a stricter provider privilege requirement. A host split may be justified even without traffic growth. The next chapter examines when independent services become the appropriate response.

[Book contents](../CONTENTS.md) · [Previous chapter](36-scaling-event-consumers-and-ai-workloads.md) · [Next chapter](38-when-to-introduce-microservices.md)
