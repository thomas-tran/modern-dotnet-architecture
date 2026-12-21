# Chapter 7. Designing a modular monolith

The provider tells ServiceMind that Maya’s database is ready. The developer working on Timeline, the module that records activity, proposes marking Maya’s request Ready while adding an entry to her activity history. It seems economical: both tables are in the same database.

Requests may already have accepted Maya's cancellation. A real provider result does not decide whether the case can offer that resource for use. The proposed shortcut would give a presentation component authority over the business state.

Chapter 3 introduced a module as the ownership boundary of a capability, and a modular monolith as one deployment with explicit internal modules. Here ownership becomes specific: a module owns its capability's rules and the writes that change its facts. A modular monolith keeps those owners inside a manageable shared deployment. Its boundaries must survive convenient access to the same process and database.

## Assign facts to owners

Use the initial deployment choice from Chapter 3. One team can build and release the first workflow together. We now make the ownership rules concrete.

| Module | Records it owns | Published information |
| --- | --- | --- |
| Requests | Cases, accepted terms, reviewer grants, evidence receipts, decisions and visible readiness | Permitted views, instructions to Fulfilment and accepted case facts |
| Analysis | Suggestions, input version and extractor provenance | Candidate terms |
| Fulfilment | Jobs, attempts, provider references and release progress | Original-operation outcomes |
| Notifications | Delivery jobs and attempts | Notification progress |
| Timeline | Activities and projection positions | Derived history |

Each module also owns part of recovery. Fulfilment tracks the allocation operation, identified as O7 in the examples. If the provider replies, Ref7 is the provider’s reference to the database it created. If the reply is lost, Fulfilment uses O7 to look up the original allocation. Requests checks whether Maya’s database request still allows access. Timeline shows the recorded activity.

Schema has a second sense here. Besides the structure of saved records from Chapter 5, PostgreSQL has named schemas, such as `requests`, that act as namespaces grouping tables under their owner. Separate assemblies and internal types can restrict code references. Neither a schema name nor a project name automatically prevents a developer from bypassing the public operation.

Figure 7.1 shows how the five owners collaborate inside one deployment.

```mermaid
flowchart TB
    accTitle: Figure 7.1
    accDescr: Within one deployment, Analysis offers candidates to Requests. Requests directs Fulfilment and publishes accepted facts separately to Notifications and Timeline. Fulfilment reports its provider outcome to Requests.
    subgraph App[One ServiceMind deployment]
        R[Requests]
        A[Analysis]
        F[Fulfilment]
        N[Notifications]
        T[Timeline]
    end
    A -->|Candidate only| R
    R -->|Directed<br>instruction| F
    F -->|Provider<br>outcome| R
    R -->|Accepted<br>facts| N
    R -->|Accepted<br>facts| T
```

*Figure 7.1. Runtime collaboration passes selected information between owners. Sharing a deployment does not combine their write authority.*

The application intentionally holds related facts in several places. A timeline entry can repeat Priya's approval decision, D4, and its decision time to support a history view. That copy is derived. It can lag without giving Timeline the right to alter D4.

## Make the source boundary reviewable

The host composes modules. Each module exposes selected operations and contracts, while its private rules and persistence remain internal. Figure 7.2 shows the source references this allows.

```mermaid
flowchart TB
    accTitle: Figure 7.2
    accDescr: The host references the public entry points of Requests, Fulfilment and Timeline. Each entry point references its own private implementation and published integration contracts. No arrow crosses into another module's private implementation.
    H[Composition host] --> R[Requests<br>public entry]
    H --> F[Fulfilment<br>public entry]
    H --> T[Timeline<br>public entry]
    R --> RC[Requests private<br>implementation]
    F --> FC[Fulfilment private<br>implementation]
    T --> TC[Timeline private<br>implementation]
    R --> C[Published integration<br>contracts]
    F --> C
    T --> C
```

*Figure 7.2. Every arrow denotes a source reference. The host registers modules; consumers use published contracts rather than another module's private persistence.*

A common contracts assembly can be practical initially. Keep it narrow. Wire messages are deliberately shared. Persistence entities and mutable domain objects belong to their owners. If a provider adds a private intermediate state, Requests should not need to compile against it.

**Encapsulation** limits which implementation details another component may use. Internal types help within the source structure. Separate runtime credentials can later reinforce storage ownership. Within one process, code still shares a trust boundary, so architecture rules and review matter.

Do not create an assembly for every table. Requests needs enough cohesion to preserve its case transition and decision together. Equally, a single onboarding module with unrestricted access to every record would conceal ownership of unrelated effects.

The listing states the rule of Figure 7.2 as a check over named references: a module may use its own parts and any contract another module publishes. The fifth case is the shortcut from the opening of the chapter, Timeline reaching into the Requests store. The "Run, expect, break" section at the end of the chapter runs this standalone program.

```csharp
// Each module may use its own parts and the contracts other modules publish.
string[] published = ["Requests.Contracts", "Fulfilment.Contracts", "Timeline.Contracts"];

var cases = new[]
{
    ("Requests", "Requests.Store", Reference.Allowed),
    ("Requests", "Fulfilment.Contracts", Reference.Allowed),
    ("Timeline", "Requests.Contracts", Reference.Allowed),
    ("Timeline", "Timeline.Store", Reference.Allowed),
    ("Timeline", "Requests.Store", Reference.Forbidden),
    ("Fulfilment", "Requests.Contracts", Reference.Allowed),
    ("Fulfilment", "Requests.Store", Reference.Forbidden),
    ("Analysis", "Requests.Policy", Reference.Forbidden)
};

foreach (var (module, target, expected) in cases)
{
    var actual = Boundary.Check(module, target, published);
    Console.WriteLine($"{module} -> {target}: {actual}");
    if (actual != expected)
        throw new InvalidOperationException($"{module} -> {target}");
}

enum Reference { Allowed, Forbidden }

static class Boundary
{
    public static Reference Check(string module, string target, string[] published)
    {
        var owner = target.Split('.')[0];
        return owner == module || published.Contains(target)
            ? Reference.Allowed
            : Reference.Forbidden;
    }
}
```

The names stand in for assemblies or namespaces. What matters is that the rule is written down and checked, so a forbidden reference fails before anyone reviews the write it would enable.

**Alternatives.** Most .NET teams enforce these rules with architecture tests in an ordinary test framework such as xUnit.net. ArchUnitNET and NetArchTest inspect the types in compiled assemblies, so a rule such as "Timeline must not depend on the Requests store" checks real references rather than the listing's table of names. ArchUnitNET still publishes releases; NetArchTest's last NuGet release was in 2021. [ArchUnitNET](https://github.com/TNG/ArchUnitNET)

Write authority and messaging need real dependencies too. Testcontainers for .NET starts throwaway PostgreSQL or RabbitMQ containers from a test, given a Docker-compatible runtime. The chapter exercises use self-checking programs and PowerShell scripts, so each stays readable on its own. The companion's test projects use xUnit v3 with ArchUnitNET and Testcontainers, and Chapter 26 shows which promise each one checks. Adopt the libraries when a boundary must hold on every build. [Testcontainers for .NET](https://dotnet.testcontainers.org/)

## Work the provider result through the right owner

Use a separate run in which O7 has started and Maya cancels before its result returns. This is the ownership question introduced at the beginning. Figure 7.3 follows the provider result through its owners.

```mermaid
sequenceDiagram
    accTitle: Figure 7.3
    accDescr: The provider reports Ref7 for O7. Fulfilment records it and stages ResourceProvisioned in the same transaction, and Requests receives that fact. Requests checks the case's state, revision and evidence. An active case records the accepted outcome and becomes Ready once every required outcome is accepted. A cancelled case stays cancelled, and Requests stages ReleaseResource for Ref7. Timeline appends an activity from the published case fact.
    participant P as Provider
    participant F as Fulfilment
    participant R as Requests
    participant T as Timeline
    P-->>F: Original O7 produced Ref7
    F->>F: Record Ref7 and stage the outcome
    F-->>R: ResourceProvisioned for O7
    R->>R: Check case state, revision and evidence
    Note over R,T: If active: accept it. Ready once every required outcome is accepted.
    Note over R,T: If cancelled: keep the cancellation and stage ReleaseResource for Ref7.
    R->>R: Commit the outcome and owed work
    R-->>T: Published accepted case facts
    T->>T: Append derived activity
```

*Figure 7.3. Requests reconciles an authentic provider outcome with current intent. Timeline observes that decision; it does not make it.*

The release branch is developed in Chapter 15. Here, notice which owner has the missing fact. Fulfilment knows the resource exists. Requests knows the case's current intent. Timeline's activity row cannot replace either source. The companion's Requests module applies these checks in [OutcomeRules.cs](../../src/Modules/Requests/ServiceMind.Requests/Domain/OutcomeRules.cs). In the companion, Timeline records only the approval fact. The readiness fact that Figure 7.3 publishes to Timeline is part of the design.

### Walk the ownership correction

1. **Reject the direct update.** Timeline must not set the Requests status column.
2. **Locate the missing fact.** Requests needs the original operation outcome and resource reference.
3. **Publish through Fulfilment.** Retain its outcome with the corresponding local records before delivery.
4. **Reconcile under Requests.** Check case, revision and current intent before accepting readiness or staging cleanup.
5. **Publish the accepted case change.** Give Timeline a contract suitable for its history.
6. **Pause Timeline.** The case must remain correct while the activity view catches up.
7. **Inspect references and writes.** No Timeline code should require Requests' private entity or update credentials.

The walkthrough separates source structure, runtime communication and write authority. Tests should inspect all three where the boundary depends on them.

## Choose calls and messages by their promises

Suppose the catalogue moves to its own module and Requests must look up today's limit. If the answer is unavailable, can Requests honestly tell Maya that her terms fit today’s rule? A direct call makes that dependency visible to the caller. Now ask the same question about a delayed Timeline entry. Priya’s decision can stand while the entry waits. Both operations cross a module boundary. Only the second can be postponed without changing the meaning of the answer.

Expensive analysis can finish later. Requests first saves the input and its version, with an analysis obligation if interpretation is part of the accepted service. Analysis returns a versioned candidate. Requests alone accepts complete terms.

Approval creates another deferred obligation. A background method or in-memory queue is insufficient if accepted work must survive process termination. The target workflow records that obligation with the decision. Part III implements the producer and receiver boundaries.

A single database can technically support a transaction spanning several modules. Choose that only when the combined promise and ownership justify the coupling. Routine cross-module writes make extraction harder because the apparent message boundary is no longer the actual consistency boundary.

For this reference, Requests commits approval locally. Fulfilment later commits a job locally. The interface can truthfully show approved and waiting between those commits.

## Keep shared mechanisms narrow

Modules can reuse connection creation, clocks and diagnostic helpers. Those mechanisms need not expose every owner's business operations.

A connection factory differs from a case repository. The first constructs a mechanism. The second exposes Requests' schema and lifecycle. Moving both into Shared can make an unauthorised write easy to express.

Transaction helpers need equally clear contracts. State who begins and commits the transaction. A helper that silently commits midway can break approval's local atomicity. An adapter that opens another connection can save messaging state independently of the decision.

Telemetry should share correlation conventions without copying private content everywhere. A general request logger must not collect raw training presentations simply because it can see them. Chapter 29 gives each diagnostic signal a purpose.

## Give each module its own storage

Ownership is easier to keep when storage follows the module map. In the companion, Requests and Fulfilment each create a PostgreSQL schema of their own, `requests` and `fulfilment`, and each store is the only code that names its tables. Foreign keys stay inside a schema. Fulfilment's tables hold a case's ID as an ordinary column rather than a reference to `requests.cases`, so no constraint ties the two modules together, and Fulfilment's data could move to another database without rewriting one.

A module also owns the lifecycle of its schema. Each store carries the statements that create its tables, and the production profile's `migrate` role runs them for both modules before the web and worker roles start, as Chapter 25 shows. A business change uses one connection and one transaction inside its module, so a case change and the outgoing message staged with it commit together (Chapter 12). A change that needs two modules is two transactions joined by a message.

Tests carry the rest of the rule. An architecture test in the companion reads the host's SQL and fails the build when a statement names a table that another component owns, as Chapter 26 describes. That is a check, not a lock. One database login serves both modules in the companion, so a developer could still write the forbidden query. Separate logins, each granted only its own schema, would make the database refuse it, and Chapter 27 lists that grant among the deployment work.

**Alternatives.** A team that uses EF Core can keep the same ownership with one `DbContext` per module. Declare it `internal` to the module and call `HasDefaultSchema` in `OnModelCreating`, so every table lands in the module's schema. Give each module its own migrations history table with `MigrationsHistoryTable("__EFMigrationsHistory", "requests")` in the provider options, so the modules migrate independently. Keep the entity types internal as well: a public `DbSet` or `IQueryable` lets another module join across the boundary that this chapter forbids. Apply migrations from one deployment step, as the `migrate` role does, rather than racing from every replica as it starts. [EF Core migrations history table](https://learn.microsoft.com/ef/core/managing-schemas/migrations/history-table)

## Add a reader without changing the decision

Timeline can be added as an independent observer of accepted facts. It needs a contract, subscription and owned projection. It should not require approval policy changes.

Historical data needs a separate answer. A newly created subscription does not automatically contain yesterday's decisions. Chapter 14 distinguishes retained delivery from missing history; Chapter 35 develops the backfill migration. Here, the module's obligation is to expose an authorised history source if that use case requires it.

This is a useful test of the boundary. Can a new reader obtain selected facts without acquiring private write access? If not, improve the published contract before making the reader a dependency of approval.

### Exercise the design

A support screen needs to show whether a database is usable. Fulfilment can establish that Ref7 exists, while Requests can establish that R42 currently permits its use.

Choose an authoritative query to Requests when the screen needs current state. Choose a derived view when visible delay is acceptable. In either case, the support component writes only its own state.

## Run, expect, break

**Run.** Save the listing from "Make the source boundary reviewable" as ModuleBoundary.cs in an empty directory outside another project, then run it from that directory.

```powershell
dotnet run --file ModuleBoundary.cs
```

**Expect.** Eight lines and no exception. Timeline's published route stays open while the shortcut from the opening is refused:

```text
Timeline -> Requests.Contracts: Allowed
Timeline -> Requests.Store: Forbidden
```

**Break.** Add `"Requests.Store"` to the `published` array, as a developer might to make the shortcut compile, and run it again. The fifth line becomes `Timeline -> Requests.Store: Allowed`, and the program stops with `System.InvalidOperationException: Timeline -> Requests.Store`. One line in the published list removed the boundary, so changes to that list deserve the same review as the store itself. The support screen in the exercise above should need only the published contracts.

The module map says who may write each fact, but a folder or project boundary cannot refuse a call while the application runs. Chapter 8, *Building the first complete feature with Sinew*, sends a request that should be refused and traces it from the web endpoint to the point where Sinew decides whether to invoke the handler.

[Book contents](../CONTENTS.md) · [Previous chapter](06-combining-vertical-slices-with-clean-architecture.md) · [Next chapter](08-building-the-first-complete-feature-with-sinew.md)
