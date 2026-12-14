# Chapter 4. Choosing an architecture for a greenfield .NET application

The eligibility check now runs on a developer's computer. Alex has a harder decision to make before adding approval, notifications and resource allocation. Should they run together as one application? Should the code that creates databases run separately so it can hold privileges the review screen never needs?

ServiceMind is a **greenfield application**, a new system whose team can choose an initial structure without preserving an existing production implementation. The choices are still constrained by the number of people who will build and operate it, the access each operation needs and what must survive an interruption.

Start by separating two decisions. Code organisation determines where developers find a use case and its rules. Deployment determines which parts are released and run together. Keeping approval code in its own folder answers the first question. Running resource allocation under a separate identity answers part of the second.

## Define the architectural choices

**Layered architecture** groups code by technical responsibility. Presentation code handles interaction, application code coordinates operations, domain code holds business rules and persistence code reads or changes storage. These layers can all run together.

**Vertical Slice Architecture** groups the code for a use case from its input through its behaviour to its result. CheckEligibility and ApproveRequest are different operations and can have different slice boundaries. A slice may still contain separate validation, policy and persistence responsibilities.

**Clean Architecture** guides the direction of dependencies. It aims to keep business policy understandable independently of outer mechanisms such as HTTP and a database driver. Part II explains how the application defines contracts that those mechanisms implement.

A **modular monolith** is one application deployment with explicit internal modules. Each module owns a coherent capability and exposes controlled operations. **Microservices** place capabilities in separately deployed applications that collaborate across communication boundaries.

These terms describe different aspects of a system. A modular monolith can use vertical slices internally and protect shared policy through Clean Architecture principles. Choosing a deployment arrangement still leaves the team responsible for code organisation.

## Define the units in the diagrams

A **business capability** is a coherent area of work, such as managing requests. A **module** gives that capability an ownership boundary. Requests owns cases and approval decisions. A **feature** implements application behaviour, such as submitting a case. A **deployment unit** is the application or worker package the team releases and runs.

An **assembly** is a compiled .NET library or executable. A **process** is a running instance with its own memory and execution. A **host** starts and manages the application’s runtime components. An **adapter** connects application behaviour to an external mechanism, such as the provider’s API.

A **simulator** is a controlled substitute used in an exercise. ServiceMind’s provider simulator lets a developer choose when an allocation succeeds or fails. A future real provider may have different limits, so tests against the simulator describe that exercise’s behaviour.

We can now state the example’s design conditions and compare alternatives. These conditions are choices for the teaching scenario. A reader applying the design to another organisation needs to establish their own team structure, workload and authority requirements.

## Distinguish the three axes of the decision

Consider changing the maximum database duration. A slice groups the code for an operation so the developer can follow that change. A module identifies who owns the shared duration rule. A deployment boundary identifies which running units must be released or restarted. The same change has a location along all three axes.

Grouping classes in folders does not by itself control which process can reach the provider or change a module's data. Review code boundaries and runtime permissions separately.

Clean Architecture contributes another question about the direction of source dependencies. It can keep a business rule independent of a provider driver. That dependency choice can be applied within slices and modules. It need not replace them. Chapter 7 explores the practical balance, including when introducing another abstraction would make a simple feature harder to read.

A **queue** retains messages for one logical recipient until its delivery policy completes them. Several worker instances can share that recipient's work. The detailed transport and acknowledgement behaviour is introduced in Part III.

## State the example conditions

The eligibility lab gives the ServiceMind team a working starting point. An endpoint accepts a ticket, Sinew checks access and dispatches the query, and a policy returns an answer. The next requirements add persistence, manager decisions and resource allocation.

Before extending the code, Alex and Sarah need to decide how the application should be organised. Alex expects one team to develop the first release. Sarah wants approval rules to remain visible and provider privileges to be controlled. Oliver wants to recover accepted work after a restart. The architecture needs to support these requirements while remaining manageable for the team building it.

## Consider code organisation and deployment independently

There are several credible starting choices. A layered application groups code by technical responsibility, such as presentation, business logic and persistence. A feature-oriented application groups the code needed for an operation. Either organisation can run in one deployable. A distributed application introduces separately running components and network boundaries.

| Choice | Why a team might select it | What ServiceMind must examine |
| --- | --- | --- |
| Layered application | Shared conventions make responsibilities familiar across a uniform set of screens. | A feature change may involve several shared types and services. The team must trace the scope of those dependencies. |
| Modular application with vertical slices | Capabilities retain ownership while features keep their contracts and behaviour together. | Shared rules need deliberate homes, and developers must respect module boundaries. |
| Independently deployed services | Teams or workloads require separate releases, credentials or scaling. | The team must operate network communication, contract compatibility and several deployment lifecycles. |

ServiceMind starts with a modular application deployed as one unit. We call this a **modular monolith**. Inside each module, related operations are grouped as vertical slices. Stable rules that several operations need remain in the owning module’s domain code.

This choice addresses the known conditions. One team can develop and release the first workflow together. Immediate calls inside a process are easy to debug. A single relational database can support short local transactions. The team can still identify which module owns a decision and which owns an external effect.

The choice creates obligations too. Because all code runs together, a developer could bypass a module’s intended interface and update its tables directly. The design needs explicit ownership, controlled references and review of changes across those boundaries. A module’s name in a folder provides a useful signpost. Enforcement comes from the source structure, access restrictions and tests that protect its public behaviour.

## Put the first workflow inside modules

This module view groups responsibilities inside the application boundary. A labelled arrow describes a permitted interaction. A **command** asks an owner to do work, while an **event** reports a fact an owner has established. We use those two meanings to distinguish the allocation instruction from approval notifications. Part III develops their delivery semantics.

```mermaid
flowchart TB
    subgraph App[ServiceMind application]
        E[HTTP entry points] --> R[Requests features]
        R --> P[Request and approval rules]
        A[Analysis] -->|Candidate terms| R
        R -->|Recorded allocation instruction| F[Fulfilment]
        R -->|Approval fact| N[Notifications]
        R -->|Approval fact| T[Timeline]
    end
    F -->|Operation and result| Provider[Resource provider]
```

*Figure 4.1. The module view describes responsibilities and their collaboration. The enclosing application is one deployment unit. The recorded instruction and approval fact anticipate the durable workflow developed in Part III.*

Requests decides whether a reviewer can approve a case and which terms the decision covers. Analysis can improve its interpretation of the ticket without changing that decision. Fulfilment can learn how to call another provider without acquiring the right to approve. Notifications can change an email template without changing the resource policy.

These boundaries also clarify disagreements. Suppose Analysis proposes seven days, Priya approves three and the provider allocates seven. Keep all three records. The discrepancy belongs in the mapping between accepted terms and the provider operation. Overwriting a shared duration would remove the history needed to explain and repair it.

A vertically organised feature gives a developer a place to make one application change. A shared approval rule gives several features one place to obtain the same business decision. These two forms of organisation support different needs. Part II develops their relationship in source code and shows when a direct query is sufficient.

## Preserve work before introducing another host

Saving an approval and calling a provider are separate steps. The first changes ServiceMind’s database. The second changes an external system. Running both in one process does not make them atomic.

For the target workflow, record the accepted decision and its outgoing instruction together. A worker can then discover the instruction after restart. A **transactional outbox** stores an outgoing instruction in the same database transaction as the business change. A **broker** accepts messages for delivery to configured recipients. The messaging chapters implement and verify both mechanisms. This introduces infrastructure for a specific reason: approved work must remain discoverable across failure.

```mermaid
sequenceDiagram
    participant P as Priya
    participant R as Requests
    participant D as Durable store
    participant W as Fulfilment worker
    participant V as Provider
    P->>R: Approve the current revision
    R->>D: Commit decision and pending instruction
    D-->>R: Confirm commit
    R-->>P: Approval recorded
    Note over D,W: Worker can be stopped during the commit
    W->>D: Discover pending work through messaging infrastructure
    W->>V: Execute the original operation
    V-->>W: Return an outcome
    W-->>R: Report outcome through durable messaging
```

*Figure 4.2. The proposed workflow can retain an approval while a worker is unavailable. The sequence abbreviates relay and broker interactions so the write boundary remains visible. Chapter 14 expands the delivery path.*

A worker is a runtime responsibility, and it can initially run alongside the web host. Its unfinished work still belongs in durable storage. If the application stops, the next instance must be able to find that work. Later, extracting the worker changes where it executes. It should preserve the decision that created the work and the identity of the intended operation.

## Choose the local development topology

The opening lab starts one web process. The local workflow design adds PostgreSQL to store cases, RabbitMQ to deliver messages and a provider simulator to model resource allocation. A deterministic analysis fixture remains available so that a messaging exercise has reproducible input. Local inference becomes an optional dependency when the book evaluates language interpretation.

```mermaid
flowchart LR
    Browser[Browser] --> Host[ServiceMind host]
    Host --> DB[(PostgreSQL)]
    Host <-->|Relay and consumer deliveries| Broker[RabbitMQ]
    Host --> Simulator[Provider simulator]
    Host -. optional inference .-> Model[Local model runner]
```

*Figure 4.3. The proposed local topology names runnable dependencies. It builds on the current single-process eligibility lab. The optional model runner supports later AI experiments.*

A simulator is valuable because the developer can choose when the provider succeeds, fails or loses a reply. It makes a cancellation race repeatable without allocating real resources. The cloud chapters will preserve the same logical workflow while changing identities, networks and managed messaging.

Keeping those cloud differences at the application boundary helps local contributors. A duration rule should not need an Azure subscription to run its tests. A real Service Bus recovery exercise, however, must be verified on the configured transport. Shared contracts provide continuity across environments, while deployment-specific experiments establish the behaviour of each environment.

## Record the choice and its review triggers

An architecture decision record captures why a choice was appropriate at a particular time. It should give a future developer enough context to reconsider it.

| Field | ServiceMind’s initial decision |
| --- | --- |
| Context | One team owns the first release. Workflow correctness and local development matter before independent service releases. |
| Decision | Begin with a modular monolith organised around feature slices. Keep provider work durable. |
| Consequences | One release is straightforward to run and debug. Module ownership requires deliberate enforcement. |
| Alternatives considered | A conventionally layered application and separately deployed services |
| Revisit when | A required privilege boundary, independent release owner or measured workload makes a separate host worthwhile |

Consider the privilege trigger. Sarah requires that the browser-facing process cannot allocate resources. A separate worker identity can enforce that boundary. Alex can move Fulfilment into a host with access to its queue, state and provider. Requests continues to own approval.

That extraction introduces new tasks. Configuration must give the correct permissions to each host. Deployments must preserve compatible contracts. Oliver needs to observe both processes. The team must establish that the worker resumes existing operations after an upgrade. These costs belong in the decision alongside the security benefit.

## Walk through the proposed extraction

1. **State the reason.** Record the requirement that only the worker may call the provider. Identify which credential or role enforces it.
2. **Locate the durable handoff.** Trace approval through its decision and outgoing instruction. Those writes remain in the Requests transaction.
3. **Move execution.** Start the worker separately with its own identity. Keep the operation identity unchanged across delivery attempts.
4. **Test the unavailable worker.** Stop it, approve a case and inspect the pending obligation. Restart it and follow the operation to completion.
5. **Test the privilege boundary.** Attempt provider access using the web identity. Confirm the required denial independently of the successful worker operation.
6. **Review operations.** Check telemetry, contract compatibility and rollback procedures before accepting the additional host.

These are acceptance steps for the later implementation. In Part I they demonstrate how an architectural decision becomes reviewable. A diagram of two processes alone cannot establish the privilege or recovery properties.

## Apply the decision to another domain

A purchasing team wants to approve supplier quotes. Identify the quote and its reviewed revision, the person allowed to approve it, and the operation that reserves funds. Then decide what a successful approval promises to the buyer.

If reservation happens later, the interface needs a truthful state for an approved quote awaiting funds. If the business requires confirmed funds before treating a quote as approved, the **state machine**, which defines allowed states and transitions, must reflect that requirement. The structure can still group purchasing features within one module and protect the decision with a revision check.

Write a short decision record for the purchasing application. Include one reason to retain a single deployment and one concrete reason to extract a worker. The reasoning should follow from authority, transaction boundaries and operating requirements.

Part II now examines the code organisation behind this choice. Chapter 5 begins with a traditional layered design and traces the cost of changing one feature. That comparison prepares the ground for vertical slices, shared business rules and a complete Sinew operation.

[Book contents](../CONTENTS.md) · [Previous chapter](03-introducing-servicemind-our-reference-application.md) · [Next chapter](05-rethinking-traditional-layered-architecture.md)
