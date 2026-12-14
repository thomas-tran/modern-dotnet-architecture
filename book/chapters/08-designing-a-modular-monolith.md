# Chapter 8. Designing a modular monolith

The first change to ServiceMind is small. Alex adds an activity view so Maya can see when somebody reviewed her case. The next change is riskier. A worker must create a database after approval, and the activity view needs to show when the database is ready. If both pieces can write the request's status, a delayed activity update can undo a newer decision.

A **modular monolith** is an application deployed as one unit whose internal code is divided into modules with explicit responsibilities and controlled interactions. A module owns a coherent part of the business behaviour and the data needed to support it. Its public operations describe how other parts of the application may collaborate with it.

A **monolith** describes the deployment arrangement. **Modularity** describes the internal boundaries. ServiceMind can therefore keep one application to run and release while making Requests, Analysis and Fulfilment distinct owners.

## Understand the units inside the application

A **business capability** is work the organisation performs, such as managing requests or allocating approved resources. A **module** gives that capability a boundary in code. A **vertical slice** implements one operation within the module. An **assembly** is a compiled .NET unit that can help enforce access restrictions. A **process** is a running application instance.

For example, the Requests module contains SubmitRequest, GetRequest and ApproveRequest slices. It owns accepted terms and decisions. A Fulfilment module owns allocation jobs and provider outcomes. Both modules can initially execute in the same process. Their different ownership does not require separate servers.

A **public contract** is the operation or message another module may rely on. A module’s internal classes and tables are implementation details. If another module updates those tables directly, it bypasses the owner’s contract and any invariants that contract preserves.

## Introduce event-driven collaboration

**Event-driven architecture** organises collaboration around facts that producers publish and consumers react to. An **event** records something that happened, such as RequestApproved. Its **producer** owns the fact. Each **consumer**, also called a subscriber, decides what reaction it is responsible for.

For instance, Requests records a human approval and publishes RequestApproved. Notifications schedules an update. Timeline adds an activity entry. Each consumer has its own effect. The producer need not perform both effects inside the approval call.

A **command** asks an owner to perform work. FulfilRequest asks Fulfilment to attempt one approved allocation. An event describes a fact; a command expresses an intention addressed to a responsible recipient. A **query** asks for information. These meanings matter even when the messages travel through the same infrastructure.

A **message broker** receives messages and makes them available to configured recipients. A **queue** holds deliveries for a logical recipient. Multiple workers on one queue share its work. Independent event subscribers need independent delivery paths so each can process the event.

```mermaid
flowchart LR
    R[Requests produces RequestApproved] --> B[Configured event delivery]
    B --> N[Notifications consumes its copy]
    B --> T[Timeline consumes its copy]
    N --> E[Schedule notification]
    T --> V[Append activity]
```

*Figure 8.1. A producer establishes one fact and two independent consumers react. This is a conceptual event-driven view. Later chapters define durable publication, queues and duplicate handling.*

Deferred reactions introduce **eventual consistency**. Different views can reflect an approval at different times while consumers catch up. The authoritative decision may exist before the activity timeline shows it. The application must make that delay understandable and provide recovery for missing progress. [Event-driven architecture](https://learn.microsoft.com/en-us/azure/architecture/guide/architecture-styles/event-driven)

A modular monolith can use direct local calls, local event handlers and durable messages for different needs. Introducing a module boundary does not by itself choose transport or durability. The following design assigns responsibility first, then chooses the interaction according to the promise that must survive failure.

Synchronous collaboration keeps the caller waiting for the operation’s result. Asynchronous collaboration allows the caller to continue before a consumer finishes its reaction. Event-driven collaboration can use either local handlers or asynchronous delivery. If the application promises work will survive a restart, it must additionally record that work durably.

**Event sourcing** is a persistence approach in which a sequence of events is the source from which state is derived. ServiceMind’s event-driven design stores its authoritative decision records in its database and publishes selected facts. Choosing event-driven reactions does not require reconstructing all application state from an event log.

## Expand the design beyond approval

The first approval feature is easy to follow. An endpoint accepts a decision, a handler coordinates the use case and a plain rule evaluates the reviewer. The next request from the product team changes the scale of the discussion.

The assistant must interpret tickets. A platform worker must allocate resources. Employees need progress notifications. Support wants an activity history. If all four features receive permission to update the same case record, each can change what the others believe happened.

Alex proposes separating the application into modules while retaining one deployment. This chapter turns that proposal into a design a team can enforce. We will assign write ownership, distinguish local calls from durable communication, and follow a cancellation across the boundaries. Read the module layout as an ownership map for the full workflow. The eligibility lab uses the Requests policy in a single process.

## Choose the capability boundaries

Choose the granularity according to ownership. A module for every table would scatter one decision across several owners. A module containing the entire onboarding workflow would provide little protection against unrelated writes. In ServiceMind the boundaries follow distinct reasons for change and responsibility for recovery.

## Establish the write-ownership table

| Module | Records it writes | Information it may supply |
| --- | --- | --- |
| Requests | Cases, accepted revisions, reviewer assignments, evidence receipts, decisions, cancellations and visible readiness | Permitted case views, approval facts and allocation instructions |
| Analysis | Suggestions, source input version, extractor version and clarification reasons | Candidate terms with provenance |
| Fulfilment | Jobs, provider attempts, external references and release progress | Operation outcomes associated with the original case and revision |
| Notifications | Delivery jobs, attempts and delivery outcomes | Delivery status |
| Timeline | Activity entries and projection progress | A read model of events already processed |

The table describes authority over facts. Sharing one PostgreSQL server can be economical while each module retains its own schema or owned tables. A direct SQL update across a module boundary bypasses that authority even when the database accepts the statement.

Consider an allocation result. Fulfilment knows that provider reference Ref7 exists for operation O7. Requests knows whether Maya’s case is still active and whether O7 belongs to its approved revision. Requests therefore decides whether to show readiness. Fulfilment supplies the outcome and retains its operational history. Both records are needed when cancellation and success arrive close together.

The separation creates intentional duplication. A timeline entry may include the request revision and decision time already stored by Requests. That copy supports an activity view. It can lag. Support should use the authoritative decision record when the exact current state matters.

## Draw dependencies and runtime collaboration separately

```mermaid
flowchart TB
    Host[Host composition] --> R[Requests module]
    Host --> A[Analysis module]
    Host --> F[Fulfilment module]
    Host --> N[Notifications module]
    Host --> T[Timeline module]
    R --> Contracts[Integration contracts]
    A --> Contracts
    F --> Contracts
    N --> Contracts
    T --> Contracts
    R --> RC[Requests domain and persistence]
    A --> AC[Analysis implementation]
    F --> FC[Provider adapters and operation store]
```

*Figure 8.2. The proposed source dependencies let the host compose modules without giving one module access to another’s internal implementation. Integration contracts contain deliberately published messages. They evolve through reviewed compatibility changes.*

A common Contracts assembly can simplify discovery at the beginning. It can also grow into a dependency every team must update. Keep its purpose narrow. Published wire contracts belong there or in small producer-owned contract packages. Persistence entities, internal enums and domain objects stay with their owners. A database entity is a poor event payload because schema changes then become subscriber changes.

The host is the composition root. It selects concrete adapters, configuration and workers. It can reference modules to register them. That assembly reference does not give a handler a reason to use another module’s private repository. Review the dependency at the place where behaviour crosses the boundary.

```mermaid
flowchart LR
    User[Employee] --> R[Requests]
    R -->|Permitted input and version| A[Analysis]
    A -->|Candidate terms| R
    R -->|FulfilRequest| F[Fulfilment]
    R -->|RequestApproved| N[Notifications]
    R -->|RequestApproved| T[Timeline]
    F -->|ResourceProvisioned| R
```

*Figure 8.3. Runtime collaboration has a different shape from source dependencies. Each arrow names information or intent passed between owners. Directed fulfilment and independent approval observers have separate responsibilities.*

## Decide when to call and when to record work

A module boundary does not require a broker for every interaction. If Requests needs the current catalogue rule to validate terms, a local call can provide an immediate answer. The caller must accept the availability and execution time of that dependency.

A suggestion generated by an expensive model has different requirements. The case can exist before analysis finishes. Commit the raw input and an analysis obligation, then let Analysis work independently. Attach the input version to the result. Requests can reject stale terms when the user has edited the ticket.

Approval creates another durable consequence. Once Priya’s decision is accepted, the system owes an allocation. A call to a background method or an in-memory queue cannot preserve that obligation after process termination. Store the instruction with the approval. The relay and broker introduced in Part III deliver committed work later.

The distinction is about the promise to the caller. An immediate read can complete within the current operation. Deferred work needs an owner, stable identity and a recovery path. The same process can perform both kinds of work.

### Walk a suggestion across the boundary

1. **Save the source.** Requests records Maya’s text with input version 1. A case awaiting clarification has no reviewable revision.
2. **Ask for interpretation.** Analysis receives only the text and permitted catalogue information needed for the task. Its request carries the source version.
3. **Record the candidate.** Analysis stores the proposed service, duration and supporting phrase with the extractor version. These records explain what it inferred.
4. **Check freshness.** Requests compares the returned source version with the case. If Maya has edited the ticket, retain the older candidate as history and request analysis of current input.
5. **Accept complete terms.** Requests validates the catalogue choice and duration. Accepted material terms become a review revision.
6. **Open review.** Priya reads the accepted revision. A suggestion arriving afterwards cannot alter what she is being asked to decide.

This walkthrough makes the ownership test concrete. If Analysis can issue an UPDATE against the approved duration, it can bypass the freshness and review rules. If Requests modifies the model’s historical suggestion to match current terms, it destroys provenance. Each owner must preserve the distinction.

## Keep transactions local to their promises

An **inbox** is a consumer's retained evidence that handling of a particular message committed. It is saved with that message's local effect.

A transaction groups writes that must succeed or fail together. In Requests, the approval state, decision record and outgoing instructions belong to one commit. In a consumer, the inbox record and local business effect belong to one commit. A provider call has a separate external outcome.

One database makes a cross-module transaction technically possible. That convenience can be useful for tightly related changes with the same owner, but it can also couple two modules’ schemas and release assumptions. If every Requests transaction locks Fulfilment tables, extracting a worker will require redesigning the workflow.

For ServiceMind, Requests commits the decision and pending instruction without waiting for a provider. Fulfilment consumes the instruction into its own local job. Between those steps the application can truthfully show approved and waiting. This is a deliberate period of partial progress.

The design should make that period visible. A request state called Success gives an operator little indication of what has completed. Track decision and operation states separately, then build the employee view from their meaning. The domain model in the reference design identifies those records. [Reference architecture](../REFERENCE-ARCHITECTURE.md)

## Follow cancellation without sharing the status column

Maya cancels while the provider is still working. Requests owns the cancellation decision. Fulfilment owns the outstanding operation. Both need to converge on a safe outcome.

```mermaid
sequenceDiagram
    participant M as Maya
    participant R as Requests
    participant F as Fulfilment
    participant P as Provider
    F->>P: Start O7
    M->>R: Cancel the case
    R->>R: Commit cancellation and instruction
    R-->>F: CancelOperation for O7
    F->>F: Preserve cancellation intent
    P-->>F: Late success, Ref7
    F-->>R: Report O7 and Ref7
    R->>R: Keep case cancelled and record release obligation
    R-->>F: Release Ref7 for O7
    F->>P: Execute targeted release
    P-->>F: Confirm release
```

*Figure 8.4. Cancellation and provider completion are separate facts. The arrows across module boundaries represent durable communication in the target design. Repeated or delayed deliveries require the guards developed in Part III.*

Requests never changes Fulfilment’s operation row directly. It issues an instruction. Fulfilment never changes the case to Ready directly. It reports the outcome. Requests reconciles that outcome with the current case and stages release if necessary.

The ordering can differ. CancelOperation can arrive before the allocation instruction, so Fulfilment must remember cancellation for O7 and suppress later work for that identity. If provider success becomes visible before cancellation commits, cancellation must withdraw availability and arrange release of the known reference. Writing down both histories prevents a diagram from covering only the convenient order.

## Enforce module boundaries in everyday work

Start with a proposed physical layout.

```text
src/
    ServiceMind.Host/                 composition, HTTP and hosted components
    ServiceMind.Requests/             case operations and owned persistence
    ServiceMind.Analysis/             suggestions and extractor adapters
    ServiceMind.Fulfilment/           operation state and provider adapters
    ServiceMind.Notifications/        delivery jobs
    ServiceMind.Timeline/             activity projection
    ServiceMind.Contracts/            reviewed integration messages
```

Introduce the target projects as the corresponding capabilities acquire implementation and tests. The current lab has one project. Introduce another assembly when it enforces a boundary the team is ready to maintain.

For each new reference ask which published operation needs it. Keep implementation types internal where practical. Avoid a Shared project containing mutable entities used by every module. Database credentials can later reinforce schema ownership. Within one process, code still shares a trust boundary, so architectural rules and code review remain important.

A module test should exercise the published entry path, inspect the owning module’s state and avoid depending on private table details in unrelated modules. An integration test across two modules should observe both sides of a contract. For example, an approved case creates one operation instruction; receiving that instruction creates one local job.

## Add a subscriber as a design test

Support asks for Timeline after approval already works. In a decoupled design, Requests publishes the established approval fact and Timeline subscribes independently. Adding the subscriber requires topology, handler and projection work. The approval policy should retain its business meaning.

There is a migration question. A new queue receives future messages after binding. It cannot automatically supply older decisions. Timeline needs an authorised history source and a handoff that captures concurrent changes. Stable decision identities make overlap manageable. An unobserved gap makes a support history incomplete.

This is a useful counterweight to the attractive phrase “just add a subscriber”. Independent reaction still requires contract compatibility, backfill, access control and operations. The benefit is that a timeline outage can be recovered without asking Priya to repeat her decision.

## Review the design through a change

Sarah asks for verified contractor training before database allocation. Locate the rule before adding a dependency. Requests owns eligibility and records the evidence receipt associated with the reviewed revision. The verifier checks the selected credential presentation. Fulfilment asks whether the execution prerequisites still hold before acting.

Putting raw credential material into RequestApproved would expose it to every observer. A narrow result and an evidence reference let the application minimise disclosure. The dedicated identity chapters develop verification and replay protection. Here, module ownership tells us which new behaviour belongs where.

Now imagine a new provider that supports creation but has no lookup by operation key. That change belongs to the provider adapter and recovery policy in Fulfilment. Requests must still represent an uncertain allocation. Hiding the uncertainty inside a retry loop would make the employee’s status misleading.

## Keep shared infrastructure from becoming shared authority

The modules all need logging, configuration and database connections. Reusing those mechanisms is practical. It does not require granting every module the same business permissions.

A connection factory can create connections for several owners. A case repository belongs to Requests because its methods expose the case schema and lifecycle. Treating both as generic shared infrastructure would give Analysis a convenient path to save an approval. Review shared components according to the authority their APIs expose.

Telemetry illustrates the distinction. A shared helper can attach a correlation identifier to logs. The module still decides which facts it records and which information must stay private. Logging a raw training presentation from a generic request wrapper can disclose values that the verifier intentionally withheld from events.

Likewise, a shared transaction abstraction should make the owning connection and commit boundary clear. A module method that silently commits a caller’s transaction can break a larger local operation. A method that assumes an ambient transaction may save independently when called from another path. Describe transaction ownership in the operation’s contract and test the rollback case.

### Review the common domain project

A Common.Domain project often begins with useful primitives and gradually collects everything several modules reference. The first additions may be an identifier and a clock abstraction. The next may be Request, ApprovalStatus and ProviderOperation. Those latter types already express the concerns of specific owners.

Ask who is allowed to change each shared type. If a provider adds an intermediate status, should the Requests domain need to compile against it? Fulfilment can retain a detailed provider state and publish a narrower outcome the case owner understands. That mapping prevents an infrastructure-specific transition from becoming a new case state by accident.

Some shared contracts are intentional. RequestApproved names a fact other owners need to interpret. It requires a compatibility policy because its meaning extends beyond Requests. Give it a versioned wire identity and deliberately selected fields. Keep changes to that contract visible even while the application is deployed as one unit. A single release can temporarily hide incompatible assumptions that will become expensive during extraction.

## Evolve the schema without losing ownership

As features become durable, modules need migrations and startup coordination. The host can run a controlled migration step or a deployment job can apply schema changes before instances start. The important properties are repeatability, an identifiable schema version and a clear failure outcome.

Imagine a release that adds an optional field to a projection. An additive migration can often coexist with the previous application version. Now imagine renaming the approved revision column used by several feature handlers. A rolling deployment can leave an older instance issuing the old query. Plan the transition across the versions that may overlap.

The same reasoning matters locally. A failed migration should leave a clear diagnostic rather than a host that accepts approval and fails halfway through saving it. Keep one migration owner for each module’s tables. Check the schema before accepting traffic so a missing migration fails at startup, where an operator can diagnose it.

Moving a module to another database deserves a separate review. Cross-module foreign keys and joins that were convenient in one server will no longer be available as local operations. Keep logical identities in messages and arrange authorised lookups or local projections where appropriate. A module boundary can prepare the design for that move, but the migration still needs data transfer, compatibility and reconciliation work.

## Assign an owner to recovery as well as execution

A successful request passes through several modules. An unsuccessful one needs to tell Oliver where responsibility currently sits. Distinguish an approval awaiting publication, a consumer retrying a local transaction and a provider attempt with an uncertain external outcome.

Each module can expose a small operational view of its own outstanding work. Requests shows the last decision and pending instruction identity. Fulfilment shows O7, its attempts and known provider reference. Notifications shows an undelivered update. Those views should use consistent identifiers without copying private ticket contents into every record.

A support action must enter through an authorised operation. Directly editing a job row to Ready can bypass the check that a provider resource actually exists. Replaying an instruction can be safe only when the operation identity and current case state still agree. The owner’s recovery operation is the place to express those conditions.

This is a practical test of a module boundary. If the team can describe who investigates a failure, what evidence they inspect and which command repairs it, ownership extends beyond code navigation into operation. If every failure requires manually joining several tables and guessing which status to overwrite, the boundary needs more design.

## Walk the boundary review with a proposed shortcut

A contributor wants Timeline to read the Requests table directly because both modules use PostgreSQL. Ask which fields the view needs and whether their meaning is a published contract. A direct internal-table read makes Requests' schema an undocumented API, even if the query never writes.

For the reference design, Timeline receives selected facts into its own view. It can lag and rebuild under its own recovery policy. A permitted synchronous query can serve a narrow current-state requirement when that delay is unacceptable. Either choice declares the collaboration. Database proximity alone does not decide it.

Then review a second shortcut that lets Timeline set a case to Ready after observing allocation. This crosses a stronger boundary. Requests must compare the outcome with current revision, cancellation and evidence. Timeline lacks that authority. Keep the readiness decision with Requests and let the display consume its accepted outcome.

A module boundary is useful when these everyday shortcuts have clear answers. Its value appears in preserved ownership, compatible change and an explainable failure response.

## Exercise and worked reasoning

Design a Finance observer that reserves an internal budget after approval. Should it share Notifications’ queue? It needs an independent queue if it must see every approval rather than compete with notification workers for deliveries.

Next ask whether allocation may proceed before reservation succeeds. If the business says no, Finance is now a workflow prerequisite. The coordinator needs a state for awaiting funds and a response for refusal. A new subscriber alone cannot enforce that dependency.

Write the two alternatives as state transitions and identify which module owns the decision. The modular monolith gives the team a place to make that distinction. It keeps immediate code changes manageable while making later distributed workflow requirements visible.

[Book contents](../CONTENTS.md) · [Previous chapter](07-combining-vertical-slices-with-clean-architecture.md) · [Next chapter](09-building-the-first-complete-feature-with-sinew.md)
