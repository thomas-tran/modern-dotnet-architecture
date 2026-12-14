# Chapter 37. Evolving the modular monolith

The capacity experiment gives Sarah two findings. Allocation throughput is constrained by the provider account. Separately, running the model beside the web host creates memory pressure during bursts. A larger Fulfilment deployment would address neither finding by itself.

The team keeps Requests and its database decisions together. It moves inference into a bounded runner process and tightens the contract through which other modules ask for analysis. Later, support reports a different problem. A growing activity view performs expensive joins across private module tables and delays approval writes.

These pressures concern resources and ownership. They do not yet establish a need for separately owned services. This chapter improves the application boundary first, using a projection migration as the worked change.

## Define what is evolving

Keep the module ownership established in Chapter 8. A separate process can isolate memory or privilege while remaining part of the same application release and owner. Growth alone does not require another service.

**Architectural evolution** changes those arrangements in response to evidence. A **migration** is the controlled movement from one working arrangement to another. It needs an end condition, an account of overlapping versions and a recovery route.

The modular monolith remains useful while a shared release cycle and local transactions simplify delivery. Its value depends on meaningful boundaries. If Timeline reads and changes every module's private tables, a single deployment is concealing coupling rather than containing it.

## Choose a change that answers the pressure

| Observed pressure | First candidate change | Evidence required |
| --- | --- | --- |
| Inference competes with web memory | Bound and separate the runner process | Web latency and memory recover under the same analysis load |
| Activity queries delay approval writes | Build a dedicated Timeline projection | Approval waits improve and history remains complete |
| Catalogue changes create optional fields everywhere | Separate resource-specific terms and validation | Each slice rejects invalid combinations clearly |
| Provider administration needs narrower privilege | Separate execution identity and host | Web execution cannot use provider administration |
| A new team needs an independent release | Evaluate a service boundary | Compatible contracts and operational ownership exist |

The derived projection introduced in Chapter 16 can improve Timeline reads without becoming the authority for approval or available provider capacity.

For the worked migration, Timeline will own an activity table populated from accepted facts. Requests continues to own decisions. Fulfilment continues to own provider operations. The migration changes how support reads history, not who may authorise work.

```mermaid
flowchart TB
    accTitle: Figure 37.1
    accDescr: Retained Requests decisions and Fulfilment outcomes feed an owned Timeline view used by support. A separate current-authority query goes to Requests before anyone acts on the history.
    R[Requests decisions] --> E[Retained facts]
    F[Fulfilment outcomes] --> E
    E --> T[Timeline projector]
    T --> V[(Owned activity view)]
    V --> Q[Support history screen]
    R --> A[Current authority query]
    Q -. Recheck before action .-> A
```

*Figure 37.1. A dedicated history view removes query coupling while preserving the owners of current decisions and provider outcomes.*

## State the acceptance condition before changing code

Today, support joins several tables to trace Maya’s database from Priya’s approval (D4) to allocation (O7) and eventual release (K7). The new activity view must preserve those relationships even if a message arrives late or twice.

Define a stable activity key from the source owner and source fact identity. Store the original case and operation relationships, occurrence time and observation time. Do not use insertion order as proof of business order. A delayed allocation outcome can be observed after a cancellation that it causally preceded at the provider.

Set a visible freshness condition for the new view. The support interface can show its latest processed position or last refresh time. It must still ask Requests for current action eligibility. Catching up the activity table does not convert it into an approval authority.

The migration succeeds when the original history is accounted for, duplicate replay is harmless, and the operational pressure improves under the same query load.

## Design the historical backfill

Chapter 16 distinguished replaying retained delivery from backfilling missing history. Here, a **watermark** identifies a source position used to connect that historical copy with later changes.

Imagine two approval changes both stamped 09:00:00. The copy finishes after the first, and the catch-up query asks only for changes later than 09:00:00. The second change disappears between the two reads. With a stable source position, the copier can say “through position 41” and the next reader can start at 42 even when their timestamps match. If Requests and Fulfilment assign positions independently, keep a position for each. Comparing their numbers would invent an ordering neither owner promised.

Choose how to obtain a consistent history. In a small lab, a controlled write pause and snapshot may be enough. An online system needs a qualified snapshot and change-capture or retained-event procedure. An outbox that deletes delivered rows is not automatically a permanent replay archive.

For this design, assume each owner can export the required accepted history and a corresponding change position. If that capability does not exist, build it or choose the controlled pause. Do not proceed with a backfill that cannot account for changes made during the copy.

The activity upsert must be idempotent because historical export and live delivery may overlap. Its key prevents duplicate entries; its payload rules must also detect conflicting facts rather than silently replacing history.

## Walk the migration

```mermaid
sequenceDiagram
    accTitle: Figure 37.2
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

*Figure 37.2. Historical copy and later changes meet at verified source positions. Switching reads follows reconciliation, rather than the completion of a copy command.*

1. **Inventory the current read.** Record every field and relationship the support join supplies, including unresolved and cleanup states.
2. **Create the owned view.** Add its schema and projector without removing the existing query.
3. **Define export consistency.** Select the controlled pause or a verified snapshot-and-changes procedure. Save source positions.
4. **Backfill history.** Preserve stable identities and test duplicates, late arrival and conflicting payloads.
5. **Catch up live changes.** Compare source and projected identity sets through known positions. Count totals as an additional check.
6. **Shadow the query.** Run old and new reads for the same cases without exposing the candidate result to users. Investigate differences.
7. **Switch reads gradually.** Record query latency, database waits and view freshness under the original workload.
8. **Retain a compatible fallback.** Keep the old read while the validation window remains open. Remove it only after acceptance.

A count of ten activities in each view is insufficient if they represent different facts. Reconcile identities and important relationships as well as totals.

## Keep rollback from creating another owner

This migration introduces a new read path, so rollback can switch reads back while retaining the new view for diagnosis. Neither path writes decisions. That makes the recovery scope smaller than a transfer of business writes.

A later migration of Fulfilment data is more demanding. It must transfer inbox scope, jobs, provider keys, uncertain attempts, outgoing outcomes and releases. Copying only completed operations loses outstanding obligations.

Never enable a second writer merely because its database copy appears current. Choose one authoritative writer and a handoff procedure that also accounts for in-flight external calls. A database lease can fence local updates without preventing a stale process from sending a provider call. Chapter 38 examines that stronger transition.

## Keep catalogue evolution explicit

The same discipline applies to adding repository access beside database allocation. Store repository terms with their own validation and provider semantics. Do not add a series of nullable database fields until every combination becomes representable.

A shared approval envelope may identify the resource-specific terms being reviewed. It must still bind the human decision to their exact revision. Changing a task template affects new plans or an explicitly reviewed amendment. A deployment cannot silently add repository administration to Maya’s already approved onboarding plan.

This is where vertical slices help the evolution. The new operation has a clear input, policy and result. Clean dependency rules keep provider mechanisms outside the policy. Neither requires a universal base request that erases the differences between resources.

### Exercise the decision

The new activity query is faster, but its projector is delayed. Support asks to approve requests from that screen without another read.

Keep the faster history view. Before presenting an enabled action, obtain current authority and terms from Requests, then guard the command again when it executes. The projection's performance benefit does not justify transferring a decision to stale data.

The next chapter considers a stronger pressure. A separate team will own provider execution and its release cycle. That changes the operating boundary as well as the code.

[Book contents](../CONTENTS.md) · [Previous chapter](36-scaling-event-consumers-and-ai-workloads.md) · [Next chapter](38-when-to-introduce-microservices.md)
