# Chapter 2. Understanding the forces that shape software architecture

Alex demonstrates a simple approval screen to the ServiceMind team. It saves Priya's decision, asks another system to create the database and sends Maya an email. On the first run, everything works. Oliver, who supports the service when something goes wrong, asks Alex to repeat the demonstration while the email system is unavailable. Priya's screen now reports an error. She has no way to tell whether her decision was saved.

Sarah, the security architect, spots a different problem. The example looks up the case from the number in the browser address. What prevents a manager from another tenant from opening the same case? The approval button can work correctly in a demonstration while the system still mishandles a failure or reveals a private request.

An **architectural force** is a requirement or constraint that shapes a design. Letting a manager approve a request is a **functional requirement**. Keeping that decision recoverable during an email outage is a **quality attribute** of the operation. A **constraint** limits the team's choices. For example, developers must be able to run the first exercise on their own computers.

## Identify the part that can fail

A **component** is an identifiable part of the software with a responsibility. A **dependency** is something it needs to do its work. A calculation may depend on code in the same running program, called a **process**. A notification depends on an email service that may be unreachable. Those two dependencies fail differently.

A **client**, such as a browser, asks the application to perform work through an **endpoint**. An endpoint is an address the application accepts requests at. The browser and application exchange those requests and responses using the web protocol **HTTP**. If the browser stops waiting, the application may already have saved the decision.

**State** is recorded information about the application's current or past condition. Work the application has accepted but still owes is a **pending obligation**. A **worker** can discover that work and continue it after the browser interaction ends. A **projection** is a view of selected information, such as the items shown in Maya's activity list. The view may reflect a different point in time from the record that holds Priya's decision.

## Functional behaviour and quality attributes

Apply the functional and quality distinction to the same operation. The application lets a manager approve a request. The approval may need to preserve tenant isolation, remain available during a notification outage, or be understandable enough for an operator to diagnose a delay.

The same feature can satisfy its functional requirement in a demonstration and fail a quality requirement in ordinary use. If the approval endpoint can reach every case by identifier, it may approve successfully while exposing another tenant’s records. If email runs inside the HTTP request, it may work until the mail provider becomes slow.

Describe quality in the context of an operation. “Secure” offers little guidance until the team specifies who must be denied and what information the response may expose. “Reliable” needs a definition of which work must survive which interruption.

| Attribute | Question for ServiceMind | Observation that supports an answer |
| --- | --- | --- |
| Maintainability | How widely does a catalogue-rule change spread? | The team can identify the rule’s owner and the affected tests. |
| Reliability | Can accepted work disappear after restart? | Approval and the pending allocation remain recoverable. |
| Availability | Can a reviewer act while notifications are unavailable? | Approval can commit and notification remains pending. |
| Security | Can a manager read a case in another tenant? | The lookup and response preserve that boundary. |
| Performance | How long does an operation take under a stated load? | Measured latency and error rate for the specified workload |
| Operability | Can support locate a delayed allocation? | The case leads to its operation and latest known outcome. |

Each observation has a scope. A local restart experiment says something about that recovery path. It does not establish behaviour for every possible infrastructure failure. The book will report results at the level the exercises can demonstrate.

## Maintainability begins with reasons to change

Suppose ServiceMind changes the maximum development database duration from seven days to five. A developer should be able to find the authoritative rule, update it and identify which behaviours require rechecking. If three endpoints each contain their own limit, the change can leave inconsistent answers.

Now suppose the review page needs an extra display column. Reusing the same object for intake, approval and display can cause that small UI change to affect several contracts. Sharing has reduced duplicate declarations while increasing coordination.

**Maintainability** concerns the effort and confidence involved in changing the application. **Cohesion** describes how closely the responsibilities within a component belong together. A feature with its input, validation and result is cohesive when those pieces change for the same business reason. **Coupling** describes dependencies between components. A shared mutable request object can couple several features because each must accommodate changes needed by the others.

The design goal is to make expected changes understandable. ServiceMind shares catalogue policy where several operations must agree on it. A review projection can own the fields its screen needs. A model suggestion has its own version and history because it can change without altering an accepted approval.

These decisions require judgement. A new interface for every method can make navigation harder without protecting a meaningful boundary. Equally, placing every operation in one service can hide dependencies until a small change breaks unrelated work. **Vertical slices** group code around individual application operations. They and explicit dependency boundaries give us tools for managing those situations in Part II.

## Reliability changes the meaning of success

**Reliability** concerns whether the application preserves its intended behaviour under the conditions it is designed to handle. For approval, that includes remembering a committed decision and recovering accepted follow-up work. A favourable response on one healthy run establishes much less than that requirement.

Consider the approval endpoint again. The database accepts the decision, then email fails. If the endpoint returns a generic server error, Priya may click Approve again. What should a repeat do? The answer depends on what already committed.

ServiceMind treats the recorded decision as durable. Email delivery can catch up independently. The status presented to Priya should therefore distinguish accepted approval from delayed notification.

```mermaid
sequenceDiagram
    accTitle: Figure 2.1
    accDescr: The approval operation receives confirmation that both the decision and the notification obligation committed, then answers Priya. A worker later discovers the pending notification. Delivery can fail and be attempted again while the recorded approval stands.
    participant P as Priya
    participant A as Approval operation
    participant D as Durable store
    participant N as Notification worker
    P->>A: Approve current terms
    A->>D: Record decision and notification obligation
    D-->>A: Commit confirmed
    A-->>P: Approval recorded
    N->>D: Discover pending notification
    N->>N: Delivery fails
    Note over D,N: Decision remains recorded and notification remains pending
    N->>N: Retry when the dependency recovers
```

*Figure 2.1. The design records accepted work before acknowledging it. Notification recovery happens after the reviewer has received confirmation. The outbox exercise in Chapter 14 tests the local commit that makes later delivery possible.*

This arrangement introduces more state and operational responsibility than a direct email call. Someone must monitor pending work and investigate persistent failures. The trade-off is worthwhile here because a notification outage should not require a manager to repeat a business decision.

A different application can reasonably choose another policy. If an emergency workflow promises confirmed delivery to an on-call responder, delivery is part of the outcome the caller requires. An architecture review must establish the promise before choosing the handoff.

## Availability has a boundary

**Availability** concerns whether an operation can be used when it is needed. Discuss it for a particular operation and its required dependencies. Reading an existing case, recording approval and allocating a resource can have different availability during the same outage.

Disconnect the resource provider and leave the case database online. Give Maya, Priya and Oliver one action each. Maya can read her existing case. Priya can approve its current terms if the system can commit the decision and retain the allocation instruction. Oliver can see the instruction waiting. Now disconnect the case database as well. Priya’s browser can still draw the Approve button, but the service can no longer promise a saved decision. These two outages need different replies and different availability measurements.

This is more informative than declaring the entire service healthy or unhealthy. Oliver needs to observe the approval path, pending allocations and provider outcomes separately. A **health probe**, a request that checks whether a service is running or ready, gives limited information about work that has waited for an hour.

Data-store availability is a different constraint. If Requests cannot establish that its decision committed, it cannot confidently confirm approval. Telling Priya that an uncertain decision succeeded would make the interface easier to use briefly and harder to reconcile later.

Use the business operation as the unit of discussion. Identify the dependencies it needs to complete now and those it can wait for. Then ensure that waiting work has an owner and a durable representation.

## Security depends on relationships

Authentication establishes a caller’s identity. Authorisation determines what that caller may do in a given context. A manager role can be a useful input, but approval also depends on which resource and requester are involved.

Sarah’s question about team membership changes the lookup. ServiceMind needs the caller’s verified tenant and a trusted assignment to the relevant team. It also prevents a reviewer from approving their own request. Those facts come from the application and identity boundary.

The assistant adds a delegation relationship. Acting for Priya does not erase the assistant’s identity. The application needs to decide which operations an assistant may invoke and which require a human decision. Restricting the buttons shown in a tool interface can help users understand the intended flow. The server still checks each attempted operation.

Security also shapes the data returned. A caller who cannot read a case should not learn its current revision from a conflict response. The team must choose the public response and verify its contents as well as its status code.

## Performance and complexity require a stated workload

**Latency** is the time between a defined start and finish for one operation. **Throughput** is the number of completed operations per unit of time. A **workload** specifies the operations, data and arrival pattern being measured. State these boundaries before comparing results.

“Fast onboarding” combines several different waits. An eligibility calculation may finish quickly, a manager may review tomorrow, and a resource provider may take minutes. Timing the initial HTTP response alone cannot establish how long onboarding takes.

Define a measurement interval before optimising. For the local eligibility exercise, measure a request from HTTP input to its response. For fulfilment, measure approval commit to visible readiness. Human review time is a separate part of the user journey. A system can improve worker throughput while users still wait for approval.

The measurements can justify different choices. A model consuming most of a worker’s memory may deserve its own host. A few extra microseconds of dispatch may be irrelevant to a provider operation taking seconds. The runtime is the software that executes the application. Chapter 35 measures a first response separately from the allocation journey.

Every mechanism also adds complexity. A message broker creates delivery, retry and monitoring responsibilities. A local model creates versioning and evaluation work. The design should connect each cost to a requirement the team has chosen to satisfy.

## Walk through an architectural review

An **architectural scenario** makes a quality requirement concrete. Identify an actor, an action or disturbance, the affected operation, the expected response and the evidence that would establish it. The scenario below follows that structure.

Use the following review for the proposed approval path.

1. **Name the operation.** Priya accepts the complete terms currently displayed for Maya’s case. Identify the recorded decision as the immediate outcome.
2. **Name one disturbance.** Stop notification delivery while keeping the decision store available.
3. **Choose the expected behaviour.** Priya receives confirmation of approval. Maya can see that allocation is pending. Notification remains recoverable.
4. **Identify the necessary structure.** The decision and notification obligation must survive together. A worker needs to discover and retry the obligation.
5. **Define the evidence.** Inspect the saved decision, pending work and eventual delivery. Repeating approval must leave one intended decision.
6. **Record the cost.** The team accepts a worker and backlog monitoring. Agree who investigates work that remains pending.

Save the complete listing as Chapter02.cs outside another project. With .NET 10, run `dotnet run --file Chapter02.cs`.

The listing applies this scenario to three designs for the approval path. It also applies the constraint from the start of the chapter: the first exercise must run on a developer's computer. Predict which design survives before running it.

```csharp
// Scenario: Priya approves while one dependency is down.
// Constraint: the first exercise must run on a developer's computer.
var direct = new Design("email in the request", KeepsObligation: false, NeedsCloud: false);
var cloud = new Design("managed cloud queue", KeepsObligation: true, NeedsCloud: true);
var outbox = new Design("decision with obligation", KeepsObligation: true, NeedsCloud: false);

var cases = new[]
{
    (direct, Outage.Nothing, Reply.Recorded),
    (direct, Outage.Email, Reply.ErrorAfterSave),
    (cloud, Outage.Email, Reply.BreaksConstraint),
    (outbox, Outage.Email, Reply.RecordedEmailPending),
    (outbox, Outage.Database, Reply.NotRecorded)
};

foreach (var (design, outage, expected) in cases)
{
    var actual = Review.Answer(design, outage);
    Console.WriteLine($"{design.Name}, {outage.ToString().ToLower()} down -> {actual}");
    if (actual != expected)
        throw new InvalidOperationException(design.Name);
}

var chosen = new[] { direct, cloud, outbox }.Single(Review.Acceptable);
Console.WriteLine($"Chosen: {chosen.Name}");
if (chosen != outbox)
    throw new InvalidOperationException("Wrong design chosen.");

record Design(string Name, bool KeepsObligation, bool NeedsCloud);
enum Outage { Nothing, Email, Database }
enum Reply { Recorded, RecordedEmailPending, NotRecorded, ErrorAfterSave, BreaksConstraint }

static class Review
{
    public static Reply Answer(Design design, Outage outage)
    {
        if (design.NeedsCloud) return Reply.BreaksConstraint;
        if (outage == Outage.Database) return Reply.NotRecorded;
        if (outage == Outage.Nothing) return Reply.Recorded;
        return design.KeepsObligation ? Reply.RecordedEmailPending : Reply.ErrorAfterSave;
    }

    // A design passes when no outage leaves Priya unsure and no constraint is broken.
    public static bool Acceptable(Design design) => Enum.GetValues<Outage>()
        .All(outage => Answer(design, outage)
            is not (Reply.ErrorAfterSave or Reply.BreaksConstraint));
}
```

The first two lines replay Oliver's request from the opening: the same design passes with nothing down and fails when email is down. The managed queue would keep the obligation, but the review refuses it first because it breaks a stated constraint. With the decision store down, the chosen design reports NotRecorded rather than a confirmation it cannot honour.

Repeat the review with a cross-tenant read. This time the expected outcome is a denial with no disclosed case details. The design needs a trusted caller context and a scoped lookup. A worker or retry policy contributes little to that particular requirement.

## Exercise the trade-off

A support dashboard lists approved requests awaiting resources. The dashboard receives updates asynchronously. An allocation completes while its update consumer is paused.

Should the dashboard temporarily show an old status? For an investigation screen, that may be acceptable if the delay is visible. Should clicking Retry from that screen create another resource? That action must consult current authoritative state and the original operation before proceeding.

## Run, expect, break

**Run.** Save the listing from "Walk through an architectural review" as Chapter02.cs in an empty directory outside another project, then run it from that directory.

```powershell
dotnet run --file Chapter02.cs
```

**Expect.** Five scenario lines, then the choice:

```text
email in the request, nothing down -> Recorded
email in the request, email down -> ErrorAfterSave
managed cloud queue, email down -> BreaksConstraint
decision with obligation, email down -> RecordedEmailPending
decision with obligation, database down -> NotRecorded
Chosen: decision with obligation
```

**Break.** Delete the line `if (design.NeedsCloud) return Reply.BreaksConstraint;` from `Review.Answer` and run it again. The third line becomes `managed cloud queue, email down -> RecordedEmailPending`, and the program stops with `System.InvalidOperationException: managed cloud queue`. Without the constraint, the cloud design looks as reliable as the chosen one, so a review has to check stated constraints as well as quality scenarios.

Explain the dashboard distinction from the exercise in a review note. Name the tolerated delay, the operation whose correctness must hold, and the evidence a test would collect. This gives a concrete foundation for the local application tour in Chapter 3.

[Book contents](../CONTENTS.md) · [Previous chapter](01-the-architecture-behind-a-simple-request.md) · [Next chapter](03-introducing-servicemind-our-reference-application.md)
