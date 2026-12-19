# Chapter 4. Rethinking traditional layered architecture

Priya wants to see the requested duration in her review queue. Alex finds the controller and follows its service call. The returned object is also used to submit a request and save an approval. Adding a display field could change what an employee is allowed to send.

The architecture chosen in Chapter 3 gives ServiceMind one deployment and explicit capability owners. We now need a code structure that makes this small change understandable. Begin with a layered design, trace the change and identify the actual source of coupling before proposing a refactor.

## Understand what a layer protects

Chapter 3 described layered architecture, which groups code by technical responsibility. Each group is a layer. Presentation translates HTTP input and output. Application code coordinates an operation. Domain code expresses business rules. Persistence reads or changes storage.

An **application service** is a component coordinating one or more use cases. A **repository** exposes storage operations. A **data transfer object**, or DTO, carries selected values across a boundary. Those names do not determine whether their contracts are narrow or broad. A repository can promise a conditional approval or expose an unrestricted Save method.

A **source dependency** exists when code refers to another type or API. A **runtime call** happens when an object invokes another object during execution. They can have different directions when an application owns an interface that an outer adapter implements. Chapter 6 develops that arrangement.

Consider this possible organisation.

```text
ServiceMind.Web/
    Controllers/RequestsController.cs
    Models/RequestModel.cs
ServiceMind.Application/
    Services/RequestService.cs
    Ports/IApprovalStore.cs
ServiceMind.Domain/
    ApprovalPolicy.cs
ServiceMind.Infrastructure/
    PostgresApprovalStore.cs
```

This is not the most traditional version. In a strict N-layer design, `RequestService` would reference `PostgresApprovalStore` in Infrastructure directly. This one already gives the application its own storage contract, `Ports/IApprovalStore.cs`, the arrangement Chapter 6 develops. We take the stronger version deliberately, so the criticism that follows is about contracts, not about dependency direction.

The layout helps developers find web translation and database implementation. Projects can restrict references as well as group files. Logical layers still run in one application; putting them on different servers would introduce additional communication boundaries. [Application layers and tiers](https://learn.microsoft.com/en-us/dotnet/architecture/modern-web-apps-azure/common-web-application-architectures)

Figure 4.1 shows the source dependencies in this layout.

```mermaid
flowchart TB
    accTitle: Figure 4.1
    accDescr: Web code references the application operation. The operation references domain policy and its own storage contract. The database adapter implements that contract and uses the driver, so the application has no source reference to the database adapter.
    W[Web translation] --> A[Application operation]
    A --> D[Domain policy]
    A --> P[Application-owned storage contract]
    I[Database adapter and driver] --> P
```

*Figure 4.1. Every arrow denotes a source dependency. The database adapter implements the application-owned contract. No network or database call is represented in this view.*

This is a credible layered design. It does not force the policy to depend on a database driver. We should inspect its contracts before blaming the directory structure.

## Trace the approval operation once

In a layered version of the durable approval workflow, a controller accepts a case identifier and the revision Priya reviewed. It obtains her identity from the trusted entry context. The application service loads permitted facts, asks the approval rule for a verdict and attempts the guarded write. Figure 4.2 traces those runtime calls.

```mermaid
sequenceDiagram
    accTitle: Figure 4.2
    accDescr: The controller passes Priya's expected revision and trusted identity to the application operation. The operation loads review facts and checks policy. If the rule permits an attempt, the adapter attempts a conditional write that returns a committed decision or a conflict. If the rule refuses, no write is attempted. Priya receives a confirmation or a classified failure.
    participant P as Priya
    participant C as Controller
    participant A as Application operation
    participant R as Approval rule
    participant S as Storage adapter
    P->>C: Approve case and expected revision
    C->>A: Input with verified caller
    A->>S: Load permitted review facts
    S-->>A: Requester, assignment and terms
    A->>R: Evaluate supplied facts
    alt Rule permits an attempt
        R-->>A: Permit attempt
        A->>S: Attempt current pending revision
        S-->>A: Committed decision or conflict
    else Rule refuses
        R-->>A: Classified refusal
    end
    A-->>C: Application result
    C-->>P: Confirmation or classified failure
```

*Figure 4.2. Runtime calls follow the operation through its responsibilities. The rule permits an attempt; the storage adapter must still enforce the conditions when writing.*

**Atomicity** means a group of changes is accepted together or none is accepted. **Optimistic concurrency** makes a write conditional on an expected version or state. A repository interface alone establishes neither property. Its implementation and tests must support the promise made to the caller.

That persistence question has its full treatment in Chapter 9. The maintenance question here is which contracts a display change should affect.

## Give the queue its own read contract

Sketch Priya’s review row on paper. She needs to see who asked, for how long and which revision is waiting. Now turn the paper over and write what Maya may submit. The duration can appear on both sides for different reasons. The identity of the person who approved belongs on neither input form. Giving the queue its own read contract lets Alex add a display field without silently offering a new way to change the case.

```csharp
public sealed record ReviewQueueItem(
    Guid RequestId,
    string RequesterDisplayName,
    int DurationDays,
    int ReviewRevision);
```

This illustrative DTO describes output. A display name helps Priya recognise Maya. The application still uses stable account identities for self-approval checks.

Compare a shared mutable shape.

```csharp
public sealed class RequestModel
{
    public Guid Id { get; set; }
    public string? Ticket { get; set; }
    public int DurationDays { get; set; }
    public string? Status { get; set; }
    public string? ApprovedBy { get; set; }
}
```

If several endpoints bind this model, each must decide which fields its caller may control. An employee can supply ApprovedBy even though the server must derive it. A new display field can become another input to reject, ignore or validate.

The problem is the shared contract. A layered application can fix it by separating submission input, queue output and approval input without changing deployment or moving every file.

### Walk the display change

1. **Locate the authoritative duration.** Use the current accepted terms, rather than a later unaccepted suggestion.
2. **Define the queue result.** Add DurationDays with its unit and retain ReviewRevision. Decide how cases awaiting complete terms appear.
3. **Scope the read.** Apply the authenticated tenant and reviewer relationship before returning rows.
4. **Update the page.** Display the duration without adding it to approval's writable fields.
5. **Exercise a conflicting history.** Give the case an older seven-day revision and current three-day terms. The queue must show three.
6. **Inspect the change boundary.** Submission and provider code should not change solely because a queue gained a column.

The result is a more precise read contract. It also gives us evidence for choosing a future organisation: the input, query and page changed together for one reason.

## Contrast a policy change

Now run a separate design exercise. The catalogue owner proposes reducing the maximum duration from seven days to five. Use the five-day limit only for this exercise. Maya’s database request and the running eligibility lab still use the seven-day limit.

Eligibility and acceptance of new terms need the revised rule. A display DTO cannot own it. The authoritative calculation belongs to Requests, where operations can call it when their promises require that policy.

| Situation | Decision to specify |
| --- | --- |
| New four-day request | Fits the proposed five-day limit |
| New six-day request | Does not fit that limit |
| Six-day request approved before the change | Honour the old decision, block execution or require renewed review |
| Historical activity entry | Preserve what the reviewer actually accepted |

The third row requires business agreement. Changing a constant cannot settle the treatment of already approved work. Keep the accepted duration and decision context so history still explains the original approval.

In the companion, the Requests module holds the limit that accepts terms in [CatalogueTerms](../../src/Modules/Requests/ServiceMind.Requests/Domain/CatalogueTerms.cs). The eligibility lab keeps its own fixture copy in [RequestPolicy](../../src/ServiceMind.Eligibility/Core/RequestPolicy.cs), and the module's two stores repeat the limit as a check constraint. A change to five days would touch all three, the kind of duplication the next paragraph warns about. A policy-versioned store could give them one source. The ownership question remains the same.

This contrasts two reasons for change. The queue needs a different representation. The catalogue needs a consistent decision. Sharing output models does not solve the second problem, and copying the limit into each endpoint creates disagreement.

## Decide how much structure to change

A small layered application can remain easy to maintain when its operations and contracts are clear. A structural refactor has a cost: references move, developers learn a layout and behaviour must remain stable.

For ServiceMind, several forthcoming operations have different inputs and outcomes. Submission creates a case. Reading returns permitted fields. Approval records a human decision. We want to review each operation from input to result without tracing unrelated methods in a large shared service.

Start with one operation if navigation is the actual problem. Move its input, behaviour and result together while preserving the public contract. Retain a genuinely shared rule in its owning capability. Avoid changing policy and persistence semantics during a file move.

Keep verification at the boundary that owns the promise. A controller test can check response mapping. A pure rule test can check the duration limit. A storage test is needed for competing approval writes. An assertion that a service method was called once cannot establish that the database contains one accepted decision.

### Exercise the refactor

An engineer proposes ExecuteRequest with an action string for submit, approve and cancel. It reduces method count but combines different callers and writable fields.

Write the accepted input, required authority and durable outcome for each action. If the caller must understand several undocumented combinations to invoke the method safely, the abstraction has hidden the operation rather than clarified it.

## Run, expect, break

**Run.** The C# in this chapter shows contract shapes only. This lesson tests the promise Figure 4.2 places on the storage adapter: a stale, interrupted or competing approval must not leave an extra decision. Run it from the repository root. The first run restores and builds the lessons project in Release, so it takes a little longer. Chapter 9 explains the project, its helpers and this lesson's code. [Lessons project README](../../src/ServiceMind.Lessons/README.md)

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- race
```

**Expect.** Three lines, each a property that no interface signature can state:

```text
Stale review: no decision.
Rollback: pending case and no decision.
Competing approvals: one decision.
```

**Break.** Run the variant `race-without-revision-guard` in place of `race`. It calls the same `Approve` method, but its UPDATE replaces the `revision=$revision` condition with one that always holds, so Priya's approval of the old revision 1 changes the case that now holds revision 2. The run stops with `LessonFailure: A stale review was accepted.` The method signature did not change, so a mocked store or a call-count assertion would still pass. Only a test against the storage implementation exposes the lost promise, as the verification paragraph above argues. Chapter 9 reads the SQL line by line.

We have separated contracts within a layered design, but each operation still sits in a shared service. Chapter 5, *Understanding Vertical Slice Architecture*, starts from a new pressure: Maya's submission must still exist tomorrow. It organises the code around each operation and decides what belongs inside a vertical slice.

[Book contents](../CONTENTS.md) · [Previous chapter](03-choosing-an-architecture-for-a-greenfield-dotnet-application.md) · [Next chapter](05-understanding-vertical-slice-architecture.md)
