# Chapter 3. Choosing an architecture for a greenfield .NET application

The eligibility check now runs on a developer's computer. Alex has a harder decision to make before adding approval, notifications and resource allocation. Should they run together as one application? Should the code that creates databases run separately so it can hold privileges the review screen never needs?

ServiceMind is a **greenfield application**, a new system whose team can choose an initial structure without preserving an existing production implementation. The choices are still constrained by the number of people who will build and operate it, the access each operation needs and what must survive an interruption.

Start by separating two decisions. Code organisation determines where developers find a use case and its rules. Deployment determines which parts are released and run together. Keeping approval code in its own folder answers the first question. Running resource allocation under a separate identity answers part of the second.

## Define the architectural choices

**Layered architecture** groups code by technical responsibility. Presentation code handles interaction, application code coordinates operations, domain code holds business rules and persistence code reads or changes storage. These layers can all run together.

**Vertical Slice Architecture** groups the code for a use case from its input through its behaviour to its result. CheckEligibility and ApproveRequest are different operations and can have different slice boundaries. A slice may still contain separate validation, policy and persistence responsibilities.

**Clean Architecture** guides the direction of dependencies. It aims to keep business policy understandable independently of outer mechanisms such as HTTP and a database driver. Chapter 6 explains how the application defines contracts that those mechanisms implement.

A **modular monolith** is one application deployment with explicit internal modules. Each module owns a coherent capability and exposes controlled operations. **Microservices** place capabilities in separately deployed applications that collaborate across communication boundaries.

These terms describe different aspects of a system. A modular monolith can use vertical slices internally and protect shared policy through Clean Architecture principles. Choosing a deployment arrangement still leaves the team responsible for code organisation.

## Name the units of design

A **business capability** is a coherent area of work, such as managing requests. A **module** gives that capability an ownership boundary. Requests owns cases and approval decisions. A **feature** is the code for one use case, such as submitting a case, and a vertical slice keeps that code together. A **deployment unit** is the application or worker package the team releases and runs.

A **host** starts and manages the application’s runtime components. An **adapter** connects application behaviour to an external mechanism, such as the provider’s API.

A **simulator** is a controlled substitute used in an exercise. ServiceMind’s provider simulator lets a developer choose when an allocation succeeds or fails. A future real provider may have different limits, so tests against the simulator describe that exercise’s behaviour.

ServiceMind's design conditions are these: one team builds and releases the first workflow, developers must run it on their own computers, accepted work must survive a restart, and allocation may later need privileges that approval never needs. These conditions are choices for the teaching scenario. A reader applying the design to another organisation needs to establish their own team structure, workload and authority requirements.

## Consider code organisation and deployment independently

There are several credible starting choices. Either code organisation, layered or by vertical slice, can run in one deployment unit. A distributed application adds separately running components and network boundaries.

| Choice | Why a team might select it | What ServiceMind must examine |
| --- | --- | --- |
| Layered application | Shared conventions make responsibilities familiar across a uniform set of screens. | A feature change may involve several shared types and services. The team must trace the scope of those dependencies. |
| Modular application with vertical slices | Capabilities retain ownership while features keep their contracts and behaviour together. | Shared rules need deliberate homes, and developers must respect module boundaries. |
| Independently deployed services | Teams or workloads require separate releases, credentials or scaling. | The team must operate network communication, contract compatibility and several deployment lifecycles. |

ServiceMind selects the modular monolith described above. Inside each module, related operations are grouped as vertical slices. Stable rules that several operations need remain in the owning module’s domain code.

This choice addresses the known conditions. One team can develop and release the first workflow together. Immediate calls inside a process are easy to debug. A single relational database can support short local transactions. The team can still identify which module owns a decision and which owns an external effect.

The choice creates obligations too. Because all code runs together, a developer could bypass a module’s intended interface and update its tables directly. The design needs explicit ownership, controlled references and review of changes across those boundaries. A module’s name in a folder provides a useful signpost. Enforcement comes from the source structure, access restrictions and tests that protect its public behaviour.

## Put the first workflow inside modules

Figure 3.1 groups responsibilities inside the application boundary. Timeline records the activity history that Maya and Priya read. A labelled arrow describes a permitted interaction. A **command** asks an owner to do work, while an **event** reports a fact an owner has established. We use those two meanings to distinguish the allocation instruction from approval notifications. Part III develops their delivery semantics.

```mermaid
flowchart TB
    accTitle: Figure 3.1
    accDescr: HTTP enters the Requests module, which applies request and approval rules. Analysis sends candidate terms to Requests. Requests directs allocation to Fulfilment and publishes approval to Notifications and Timeline. Fulfilment exchanges operations and outcomes with the external provider.
    subgraph App[ServiceMind application]
        E[HTTP entry points] --> R[Requests features]
        R --> P[Request and approval rules]
        A[Analysis] -->|Candidate terms| R
        R -->|Recorded allocation instruction| F[Fulfilment]
        R -->|Approval fact| N[Notifications]
        R -->|Approval fact| T[Timeline]
    end
    F -->|Operation and result| Provider[Resource provider]
    class Provider external
```

*Figure 3.1. The module view describes responsibilities and their collaboration. The enclosing application is one deployment unit. Part III develops the recorded instruction and the approval fact.*

Requests decides whether a reviewer can approve a case and which terms the decision covers. Analysis can improve its interpretation of the ticket without changing that decision. Fulfilment can learn how to call another provider without acquiring the right to approve. Notifications can change an email template without changing the resource policy.

These boundaries also clarify disagreements. Suppose Analysis proposes seven days, Priya approves three and the provider allocates seven. Keep all three records. The discrepancy belongs in the mapping between accepted terms and the provider operation. Overwriting a shared duration would remove the history needed to explain and repair it.

A vertically organised feature gives a developer a place to make one application change. A shared approval rule gives several features one place to obtain the same business decision. These two forms of organisation support different needs. Part II develops their relationship in source code and shows when a direct query is sufficient.

## Preserve work before introducing another host

Draw one line after ServiceMind saves Priya’s approval and another after the provider creates Maya’s database. Stop the process between the lines. Even on one laptop, ServiceMind remembers the decision while the provider may never have heard of Maya. Moving the provider call into a separate host changes who can hold its credentials. It leaves Alex with exactly the same missing instruction after a crash. Code ownership, deployment and recovery each answer a different part of his original question.

Chapter 1 saved Priya's decision together with its pending notification, so a worker could continue after a restart (Figure 1.3). The allocation instruction needs the same treatment. A **transactional outbox** stores an outgoing message in the same database transaction as the change that created it. A relay, the component that sends saved outgoing messages, then passes it on, and a **broker** accepts messages for delivery to their recipients. Chapter 12 lets you interrupt the local write and inspect what survives. Publishing through a real broker adds a separate delivery boundary.

Figure 3.2 follows the allocation instruction while the Fulfilment worker is stopped. The relay delivers the instruction once the worker resumes, so Fulfilment never reads the Requests store.

```mermaid
sequenceDiagram
    accTitle: Figure 3.2
    accDescr: The Fulfilment worker is stopped while Requests commits the decision and pending instruction to its store. Priya receives the recorded approval after the commit. When the worker resumes, a relay finds the committed instruction and delivers it. The worker executes the original operation with the provider and reports that outcome to Requests.
    participant P as Priya
    participant R as Requests
    participant D as Requests store
    participant L as Relay
    participant W as Fulfilment worker
    participant V as Provider
    Note over W: Stopped
    P->>R: Approve the current revision
    R->>D: Commit decision and pending instruction
    D-->>R: Confirm commit
    R-->>P: Approval recorded
    Note over D,W: The worker resumes and the instruction is still in the store
    L->>D: Find committed instruction
    L->>W: Deliver the instruction
    W->>V: Execute the original operation
    V-->>W: Return an outcome
    W-->>R: Report outcome through durable messaging
```

*Figure 3.2. The workflow retains an approval while the Fulfilment worker is stopped. The sequence leaves out the broker so the write boundary remains visible. Chapter 12 expands the delivery path.*

A worker is a runtime responsibility, and it can initially run alongside the web host. Its unfinished work still belongs in durable storage. If the application stops, the next instance must be able to find that work. Later, extracting the worker changes where it executes. It should preserve the decision that created the work and the identity of the intended operation.

## Choose the local development topology

The opening lab starts one web process. The full local workflow adds three dependencies: PostgreSQL, a relational database that stores cases; RabbitMQ, a message broker that delivers messages; and a provider simulator that models resource allocation. A deterministic analysis fixture remains available so that a messaging exercise has reproducible input. Local inference becomes an optional dependency when the book evaluates language interpretation. Figure 3.3 shows this topology.

```mermaid
flowchart LR
    accTitle: Figure 3.3
    accDescr: The browser connects to the ServiceMind host. The host uses PostgreSQL, sends and receives messages through RabbitMQ, and calls a provider simulator. An optional separate runner supplies local inference.
    Browser[Browser] --> Host[ServiceMind host]
    Host --> DB[(PostgreSQL)]
    Host <-->|Outgoing and incoming messages| Broker[RabbitMQ]
    Host --> Simulator[Provider simulator]
    Host -. optional inference .-> Model[Local model runner]
    class DB store
    class Broker messaging
    class Simulator,Model external
```

*Figure 3.3. The local topology names the runnable dependencies. The Chapter 2 eligibility lab needs none of them. The optional model runner supports later AI experiments.*

A simulator is valuable because the developer can choose when the provider succeeds, fails or loses a reply. It lets a developer repeat a cancellation that arrives while the provider is still working, without allocating real resources. Chapters 27 and 28 preserve the same logical workflow while changing identities, networks and managed messaging.

Keeping those cloud differences at the application boundary helps local contributors. A duration rule should not need an Azure subscription to run its tests. An Azure Service Bus recovery exercise, however, must be verified on that transport. Shared contracts provide continuity across environments, while deployment-specific experiments establish the behaviour of each environment.

**Alternatives.** The C4 model from Chapter 1 would draw Figure 3.3 as a container diagram, where a container is any runtime boundary, such as an application or a data store. Its fixed levels suit organisations that want every system drawn the same way. Conway's law, also from Chapter 1, names the force behind the one-team condition, so a second team with its own release reopens the deployment decision. Aspire, formerly .NET Aspire, can declare this topology in code; Chapter 25 compares it with the Docker Compose approach used there. [C4 containers](https://c4model.com/abstractions/container) · [What is Aspire?](https://aspire.dev/get-started/what-is-aspire/)

## Record the choice and its review triggers

An **architecture decision record** (ADR) captures why a choice was appropriate at a particular time. It should give a future developer enough context to reconsider it.

| Field | ServiceMind’s initial decision |
| --- | --- |
| Status | Accepted for the first release. |
| Context | One team owns the first release. Workflow correctness and local development matter before independent service releases. |
| Decision | Begin with a modular monolith organised around vertical slices. Keep provider work durable. |
| Consequences | One release is straightforward to run and debug. Module ownership requires deliberate enforcement. |
| Alternatives considered | A conventionally layered application and separately deployed services. |
| Revisit when | A required privilege boundary, independent release owner or measured resource conflict makes a separate host worthwhile. |

Consider the privilege trigger. Sarah requires that the browser-facing process cannot allocate resources. A separate worker identity can enforce that boundary. Alex can move Fulfilment into a host with access to its queue, state and provider. Requests continues to own approval.

That extraction introduces new tasks. Configuration must give the correct permissions to each host. Deployments must preserve compatible contracts. Oliver needs to observe both processes. The team must establish that the worker resumes existing operations after an upgrade. These costs belong in the decision alongside the security benefit.

The listing below, ArchitectureChoice.cs, turns the record above into a review of deployment proposals. A revisit trigger opens the question of a second host. Evidence closes it: a web call to the provider that is denied, and existing operations that resume under the worker identity. Predict the verdict for a split proposed only because it looks tidier.

```csharp
// One team owns the first release. Sarah may later require that the
// browser-facing process cannot allocate resources.
var start = new Proposal(Hosts: 1, PrivilegeBoundary: false, ReleaseOwners: 1,
    MeasuredConflict: false, WebCallDenied: false, ExistingWorkResumes: false);
var sarah = start with { PrivilegeBoundary = true };

var cases = new[]
{
    ("one deployment for the first release", start, Verdict.Accept),
    ("separate Fulfilment host for tidiness", start with { Hosts = 2 }, Verdict.PrematureSplit),
    ("Sarah's boundary as a folder", sarah, Verdict.FolderCannotEnforce),
    ("separate host for Sarah, untested", sarah with { Hosts = 2 }, Verdict.AwaitEvidence),
    ("separate host for Sarah, evidence shown", sarah with
        { Hosts = 2, WebCallDenied = true, ExistingWorkResumes = true }, Verdict.Accept),
    ("second team releases alone, untested", start with
        { Hosts = 2, ReleaseOwners = 2 }, Verdict.AwaitEvidence)
};

foreach (var (description, proposal, expected) in cases)
{
    var actual = Deployment.Review(proposal);
    Console.WriteLine($"{description} -> {actual}");
    if (actual != expected)
        throw new InvalidOperationException(description);
}

record Proposal(int Hosts, bool PrivilegeBoundary, int ReleaseOwners,
    bool MeasuredConflict, bool WebCallDenied, bool ExistingWorkResumes);
enum Verdict { Accept, PrematureSplit, FolderCannotEnforce, AwaitEvidence }

static class Deployment
{
    public static Verdict Review(Proposal p)
    {
        var trigger = p.PrivilegeBoundary || p.ReleaseOwners > 1 || p.MeasuredConflict;
        if (p.Hosts == 1)
            return p.PrivilegeBoundary ? Verdict.FolderCannotEnforce : Verdict.Accept;
        if (!trigger)
            return Verdict.PrematureSplit;
        if (!p.WebCallDenied || !p.ExistingWorkResumes)
            return Verdict.AwaitEvidence;
        return Verdict.Accept;
    }
}
```

A folder cannot satisfy Sarah, because her requirement concerns the identity a running process holds. A second host without a trigger is premature. A second host with a trigger still waits for evidence, because the extraction tasks above have to be shown to work.

## Walk the starting decision

1. **State the operating conditions.** One team owns the first release and local development must be practical.
2. **Identify the required outcomes.** Keep reviewed terms, human authority and unfinished provider work recoverable.
3. **Compare distinct choices.** Separate code organisation from deployment. A folder move cannot enforce a runtime privilege boundary.
4. **Select the initial arrangement.** Use a modular monolith with vertical slices and a shared release.
5. **Record its consequences.** One deployment is simpler to operate; module references and writes need deliberate enforcement.
6. **Choose a revisit trigger.** A required privilege boundary, measured resource conflict or independent release owner can reopen the deployment decision.
7. **Define the future evidence.** Before accepting a split, require proof that the web host cannot call the provider and that existing operations resume under the worker identity.

## Run, expect, break

**Run.** Save the listing from "Record the choice and its review triggers" as ArchitectureChoice.cs in an empty directory that is not inside another .NET project or repository. With the .NET 10 SDK, run it from that directory.

```powershell
dotnet run --file ArchitectureChoice.cs
```

**Expect.** Six verdicts and no exception. Two of them refuse a proposal for opposite reasons:

```text
separate Fulfilment host for tidiness -> PrematureSplit
Sarah's boundary as a folder -> FolderCannotEnforce
```

**Break.** In `Deployment.Review`, delete the two lines `if (!trigger)` and `return Verdict.PrematureSplit;`, then run it again. The second line becomes `separate Fulfilment host for tidiness -> AwaitEvidence`, and the program stops with `System.InvalidOperationException: separate Fulfilment host for tidiness`. Without the revisit triggers, a split needs only evidence, so an extraction that merely looks tidier turns into work to finish instead of a decision to justify. Steps 6 and 7 of the walk keep the trigger and the evidence as separate questions.

Chapter 36, *When to introduce microservices*, moves Fulfilment to its own service while Maya's original allocation is still unresolved. Until a trigger like Sarah's appears, the team works inside one deployment, and the next question is how to arrange its code. Chapter 4, *Rethinking traditional layered architecture*, starts with a small change: Priya wants the requested duration in her review queue, and a layered structure shows how far that change can spread.

[Book contents](../CONTENTS.md) · [Previous chapter](02-introducing-servicemind-our-reference-application.md) · [Next chapter](04-rethinking-traditional-layered-architecture.md)
