# Chapter 1. The architecture behind a simple request

Put yourself at Alex's desk when Maya's ticket arrives, before she shortens the duration to three days. Two phrases sit beside each other on his screen.

> “a development database for seven days”
>
> “Priya said the onboarding was fine”

Alex could put both into the same notes field. He could also copy the first into “Requested duration” and tick “Approved” on the strength of the second. Imagine Priya, Maya's manager, opening that record tomorrow. Which parts could she trace to Maya, and where would she look for a decision of her own?

ServiceMind starts by keeping a **case**, the saved record of the request. The **terms** are the details someone can review, such as the type of database and the number of days. The original ticket stays with the case, so if Maya revises her request, Priya can still see which terms she reviewed. The book follows this one request from its first terms through approval, interruption and recovery.

The company **catalogue** allows this development database for up to seven days. That rule answers the **eligibility** question. The separate **approval** question asks whether someone with authority agrees to let this request go ahead. Once both are answered, **fulfilment** obtains the resource from a **provider**, the system that creates and manages the database.

**Architecture** describes how an application divides responsibilities, how the parts work together and which decisions guide changes to the design. In ServiceMind, recognising a resource, judging its eligibility and creating it are separate responsibilities because each depends on different information. This chapter follows the request through those decisions, then asks what must survive a failure and which qualities each operation needs.

## Name the people, accounts and boundaries

Priya uses an **account**, the identity the application recognises. One person can hold more than one account, and software acting for Priya has an identity of its own, so a record names the account that acted. A **tenant** is an organisational boundary that keeps cases and permissions separate. Inventory and Finance are separate tenants in the examples, and Maya is joining the Inventory development team, which belongs to the Inventory tenant. A Finance manager with Priya's job title therefore has no access to Maya's case. A tenant may contain several teams, so matching the tenant does not establish a reviewer assignment.

A **boundary** marks a point where information or responsibility changes hands, such as Priya's browser sending a decision or ServiceMind asking the provider for a database. Creating the database is an **external effect** because it changes something outside ServiceMind's own records. A **business rule** determines whether terms or an action are acceptable, and a **policy** groups the rules used for one decision. A **use case**, also called an application operation, carries out one intention, such as recording approval.

## Follow the information through four decisions

Maya's ticket supplies a proposed resource and duration, plus a claim about approval. Each decision needs different evidence.

| Decision | Question | Information needed |
| --- | --- | --- |
| Interpretation | What does Maya want? | Her ticket and the available catalogue |
| Eligibility | Are those terms permitted? | The selected resource, duration and current policy |
| Approval | May this request proceed? | A verified reviewer, their authority and the terms they reviewed |
| Fulfilment | Has the resource been allocated? | The outcome of the provider operation |

An assistant, software such as a language model that reads Maya's text, can suggest the catalogue entry and a duration of seven days. The application still checks those values against policy, because a correct interpretation establishes only candidate terms. The approval claim needs another source. Priya may have agreed in conversation, but ServiceMind needs a decision tied to a reviewer and the exact terms they accepted, so the organisation can answer later questions about access, cost and responsibility. The provider's result may then arrive long after Priya's decision. Recording the two facts separately lets Maya see progress during the wait.

## Identify the participants

A **context diagram** shows the application, the people using it and the external systems it exchanges information with. Figure 1.1 draws one for ServiceMind, and Chapter 3 shows what runs separately.

```mermaid
flowchart LR
    accTitle: Figure 1.1
    accDescr: The employee sends a resource request to ServiceMind and receives status and next actions. The manager reviews and decides in ServiceMind. The assistant returns proposed terms. Only an authorised allocation request goes to the provider, which returns its outcome.
    Maya[Employee] -->|Requests<br>a resource| Desk[ServiceMind]
    Priya[Manager] -->|Reviews<br>and decides| Desk
    Desk -->|Ticket for<br>interpretation| Assistant[Assistant]
    Assistant -->|Proposed terms| Desk
    Desk -->|Authorised<br>allocation request| Provider[Resource provider]
    Provider -->|Allocation<br>outcome| Desk
    Desk -->|Status and<br>next action| Maya
    class Maya,Priya person
    class Provider,Assistant external
```

*Figure 1.1. The system context identifies the people and external systems involved. Arrows show information exchanged with ServiceMind. A box in this view can contain several responsibilities.*

Inside ServiceMind, Requests keeps the case and its decisions, Analysis produces suggestions from submitted text, Fulfilment tracks the attempt to obtain a resource and Notifications informs participants. Naming these responsibilities lets developers discuss a change before deciding how many projects or processes to create.

Conway's law describes a pressure from outside the code: a design tends to copy the communication structure of the organisation that produces it. When separate teams will own Requests and Fulfilment, check that division against how those teams communicate. [Conway's law](https://www.melconway.com/Home/Conways_Law.html)

**Alternatives.** Many teams draw these views with the C4 model, Simon Brown's approach to architecture diagramming. Its system context diagram plays the role of Figure 1.1. Adopt it when several teams must read each other's diagrams. This book draws only the view a decision needs. [The C4 model](https://c4model.com/)

## Walk through the successful request

A **sequence diagram** follows interactions over time, from top to bottom, with one column for each participant. Figure 1.2 follows the simplest history, in which Maya never changes the seven-day terms.

```mermaid
sequenceDiagram
    accTitle: Figure 1.2
    accDescr: Maya requests a seven-day database. ServiceMind checks the catalogue and reports that approval is pending. Priya sees the terms and approves them. ServiceMind records the approval and pending allocation, then calls the provider. Maya sees Ready only after the provider returns a resource reference.
    participant M as Maya
    participant S as ServiceMind
    participant P as Priya
    participant R as Resource provider
    M->>S: Request development database for seven days
    S->>S: Identify catalogue item and check duration
    S-->>M: Awaiting manager approval
    P->>S: Open the request
    S-->>P: Display resource, duration and requester
    P->>S: Approve the displayed terms
    S->>S: Record approval and pending allocation
    S-->>M: Approved, awaiting fulfilment
    S->>R: Allocate the authorised resource
    R-->>S: Return resource reference
    S-->>M: Resource ready
```

*Figure 1.2. The target workflow records a decision before requesting allocation. It shows one scenario and does not establish how the pending work survives a restart.*

1. **Receive the request.** ServiceMind creates a case, with Maya's original text, that she can find again.
2. **Establish the terms.** The application identifies the catalogue item and duration, and asks Maya to clarify anything uncertain.
3. **Present the decision.** Priya sees the requester and complete terms, after a check that she may decide this case.
4. **Record approval.** ServiceMind saves what Priya accepted and the allocation it now owes.
5. **Track the provider operation.** ServiceMind ties the provider's reference to the intended operation.
6. **Expose the result.** Maya sees the database as available, with the details she may use.

## Follow the case through a change of terms

Return to the open review between steps 3 and 4. Maya changes seven days to three while Priya still has the seven-day page open. The case keeps its identity, and later chapters follow this changed history. A **review revision** identifies the complete terms presented for a decision, so the seven-day terms are revision 1 and the three-day terms are revision 2.

Priya can be the right manager and still be looking at the wrong version. If she clicks **Approve**, ServiceMind asks her to reopen the case, because her approval names revision 1. The record must later show whether she decided about three days or tried to approve an outdated page. The same separation applies when an assistant suggests a duration, or when Daniel, a contractor, presents evidence that he completed a course. Each source answers a different question, and the application owns the rules for accepting it.

The listing below, ClaimSources.cs, gives each kind of claim one owner. You will run it at the end of the chapter. First, predict the outcome for the ticket's claim that Priya agreed.

```csharp
// Maya changed seven days to three, so her case is at review revision 2.
var pending = new Case(Revision: 2, Approved: false);
var approved = pending with { Approved = true };

(string, Case, Input, Outcome)[] cases =
[
    ("Maya proposes three days", pending, new("Maya", "terms", 2, 3), Outcome.AwaitingReview),
    ("assistant suggests seven days", pending, new("Assistant", "terms", 2, 7), Outcome.Candidate),
    ("Maya asks for eight days", pending, new("Maya", "terms", 2, 8), Outcome.Ineligible),
    ("ticket says Priya agreed", pending, new("Maya", "approval", 2), Outcome.Refused),
    ("Priya approves revision 2", pending, new("Priya", "approval", 2), Outcome.Approved),
    ("Priya approves the seven-day page", pending, new("Priya", "approval", 1, 7), Outcome.Stale),
    ("provider replies before approval", pending, new("Provider", "result", 2), Outcome.Refused),
    ("provider replies after approval", approved, new("Provider", "result", 2), Outcome.Ready)
];

foreach (var (description, state, input, expected) in cases)
{
    var actual = Intake.Accept(input, state);
    Console.WriteLine($"{description} -> {actual}");
    if (actual != expected)
        throw new InvalidOperationException(description);
}

record Case(int Revision, bool Approved);
record Input(string From, string Claim, int Revision, int Days = 0);
enum Outcome { AwaitingReview, Candidate, Ineligible, Refused, Approved, Stale, Ready }

static class Intake
{
    // Each kind of claim has one owner. The catalogue allows one to seven days.
    public static Outcome Accept(Input input, Case current) => (input.From, input.Claim) switch
    {
        (_, "terms") when input.Days is < 1 or > 7 => Outcome.Ineligible,
        ("Maya", "terms") => Outcome.AwaitingReview,
        ("Assistant", "terms") => Outcome.Candidate,
        ("Priya", "approval") when input.Revision != current.Revision => Outcome.Stale,
        ("Priya", "approval") => Outcome.Approved,
        ("Provider", "result") when current.Approved => Outcome.Ready,
        _ => Outcome.Refused
    };
}
```

Maya's report that Priya agreed is refused, because only Priya can supply an approval. Seven days from the assistant is only a candidate. Priya's own approval is stale when it names revision 1. A provider result means Ready only after an approval exists.

## Ask what survives an interruption

Alex demonstrates an approval screen that saves Priya's decision, asks the provider for the database and emails Maya. Oliver, who investigates stalled work, asks him to repeat it with the email system down. Priya's screen now reports an error, and she cannot tell whether her decision was saved or what a second click would do.

A **durable** record survives the application stopping and starting again. A **transaction** groups changes that must become durable together, and a **commit** accepts them as one unit. Work the application has accepted but still owes, such as the email and the allocation, is a **pending obligation**. If only the approval is durable, an operator must guess what should have followed it.

Now move the interruption to the provider, which creates the database but loses its response. A **timeout** means the caller stopped waiting, so ServiceMind cannot tell whether the allocation happened, and repeating the request could create a second database. An operation identity lets Alex query the provider or reconcile the outcome.

| Interruption | What the user needs | What the design must retain |
| --- | --- | --- |
| After submission | A way to find the case | Case identity and submitted information |
| After approval | A truthful pending status | Decision and unfinished allocation |
| After provider acceptance | Protection against a repeated allocation | Operation identity and reconciliation state |

ServiceMind therefore commits the decision with its obligations before it answers Priya. A **worker**, code that runs in the background outside any user's request, then discovers and continues the pending work, as Figure 1.3 shows for the email.

```mermaid
sequenceDiagram
    accTitle: Figure 1.3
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

*Figure 1.3. The design records accepted work before acknowledging it, so notification recovery happens after the reviewer has confirmation. Chapter 12 builds this arrangement, the transactional outbox, and tests the local commit that makes later delivery possible.*

The cost is more state and a backlog that someone must monitor. It is worthwhile here because an email outage should not make a manager repeat a business decision. An emergency workflow that promises confirmed delivery to an on-call responder could reasonably choose otherwise.

## Describe the qualities each operation needs

Alex's demonstration met its **functional requirement**: a manager can approve a request. It failed a **quality attribute**, a property of how the operation behaves, which here is keeping the decision recoverable during an email outage. A **constraint** limits the team's choices, such as requiring ServiceMind to run on a developer's computer without cloud services. Together these are the **architectural forces** that shape a design. A quality guides a design only once it is stated for an operation.

| Attribute | Question for ServiceMind | Observation that supports an answer |
| --- | --- | --- |
| Maintainability | How widely does a catalogue-rule change spread? | The rule has one owner and known tests. |
| Reliability | Can accepted work disappear after restart? | Approval and the pending allocation remain recoverable. |
| Availability | Can a reviewer act while notifications are unavailable? | Approval can commit and notification remains pending. |
| Security | Can a manager read a case in another tenant? | The lookup and response preserve that boundary. |
| Performance | How long does an operation take? | Latency and error rate for a stated workload. |
| Operability | Can support locate a delayed allocation? | The case leads to its operation and latest known outcome. |

**Maintainability** depends on **cohesion**, how closely the responsibilities in a component belong together, and **coupling**, the dependencies between components. Shortening the maximum duration to five days should change one authoritative rule, not three endpoint limits. Chapter 5 groups code around individual operations, called vertical slices.

**Availability** belongs to an operation. With the provider down, Priya can still approve because the decision and allocation instruction commit. With the case database down as well, the service cannot promise a saved decision. A **health probe**, a check that a service is running, says nothing about work that has waited an hour.

**Security** depends on relationships. Authentication establishes who the caller is, and authorisation decides what that caller may do with this case. Sarah, the security architect, notices that the demonstration loads any case from the number in the browser address. Approval needs the caller's verified tenant and team assignment, and reviewers may not approve their own requests. An agent, software acting for Priya, keeps its own identity.

**Performance** needs a stated **workload**, the operations, data and arrival pattern being measured. **Latency** is the time one operation takes, and **throughput** counts operations completed per unit of time. “Fast onboarding” mixes a quick eligibility check, a manager's review and minutes of provider work, so Chapter 33 measures a first response separately from the allocation journey. Every mechanism added for a quality, such as a message broker or a local model, brings its own work, so tie each cost to a requirement.

## Walk through an architectural review

An **architectural scenario** makes a quality requirement concrete. Apply one to the approval path.

1. **Name the operation and disturbance.** Priya approves the current terms while email is down.
2. **Choose the expected behaviour.** Priya receives confirmation and the notification remains recoverable.
3. **Identify the structure.** The decision and notification obligation commit together, and a worker retries the obligation.
4. **Define the evidence and cost.** Repeating approval leaves one decision, the pending work is visible and someone owns the backlog.

The listing below, DesignReview.cs, applies this scenario and the earlier constraint to three designs. Predict which design survives.

```csharp
// Scenario: Priya approves while one dependency is down.
// Constraint: ServiceMind must run on a developer's computer without cloud services.
var direct = new Design("email in the request", KeepsObligation: false, NeedsCloud: false);
var cloud = new Design("managed cloud queue", KeepsObligation: true, NeedsCloud: true);
var outbox = new Design("decision with obligation", KeepsObligation: true, NeedsCloud: false);

var cases = new[]
{
    (direct, Outage.Nothing, Reply.Recorded),
    (direct, Outage.Email, Reply.ErrorAfterSave),
    (cloud, Outage.Email, Reply.BreaksConstraint),
    (outbox, Outage.Email, Reply.RecordedEmailPending),
    (outbox, Outage.Store, Reply.NotRecorded)
};

foreach (var (design, outage, expected) in cases)
{
    var actual = Review.Answer(design, outage);
    Console.WriteLine($"{design.Name}, {outage.ToString().ToLowerInvariant()} down -> {actual}");
    if (actual != expected)
        throw new InvalidOperationException(design.Name);
}

var chosen = new[] { direct, cloud, outbox }.Single(Review.Acceptable);
Console.WriteLine($"Chosen: {chosen.Name}");
if (chosen != outbox)
    throw new InvalidOperationException("Wrong design chosen.");

record Design(string Name, bool KeepsObligation, bool NeedsCloud);
enum Outage { Nothing, Email, Store }
enum Reply { Recorded, RecordedEmailPending, NotRecorded, ErrorAfterSave, BreaksConstraint }

static class Review
{
    public static Reply Answer(Design design, Outage outage)
    {
        if (design.NeedsCloud) return Reply.BreaksConstraint;
        if (outage == Outage.Store) return Reply.NotRecorded;
        if (outage == Outage.Nothing) return Reply.Recorded;
        return design.KeepsObligation ? Reply.RecordedEmailPending : Reply.ErrorAfterSave;
    }

    // A design passes when no outage leaves Priya unsure and no constraint is broken.
    public static bool Acceptable(Design design) => Enum.GetValues<Outage>()
        .All(outage => Answer(design, outage)
            is not (Reply.ErrorAfterSave or Reply.BreaksConstraint));
}
```

Its first two output lines replay Alex's demonstration and Oliver's repeat with email down. With the decision store down, the chosen design reports NotRecorded rather than a confirmation it cannot honour. A cross-tenant read needs a different review: its expected outcome is a denial that discloses nothing, which depends on a scoped lookup rather than a worker.

## Exercise the reasoning

Take a request for repository access whose ticket says the project lead agreed in chat. Write down what the ticket establishes, what the lead must confirm and what the repository provider must report. Then word the employee's status just after approval. “Approved and waiting to be granted” is accurate, but “you can push now” needs the provider's evidence. Finally, write an architectural scenario for a support dashboard that shows an old status because the work that refreshes it has stopped. Decide what its Retry button must check before it acts. One sound answer: the dashboard shows when its status was last refreshed, and Retry rereads the case and its operation identity before acting, so it cannot start a second allocation.

## Run, expect, break

**Run.** Save the two listings as ClaimSources.cs and DesignReview.cs in one empty directory that is not inside another .NET project or repository. With the .NET 10 SDK, run both from that directory.

```powershell
dotnet run --file ClaimSources.cs
dotnet run --file DesignReview.cs
```

**Expect.** Neither program throws an exception. ClaimSources.cs prints eight lines, and its three approval lines show that a decision needs both the right source and the current terms:

```text
ticket says Priya agreed -> Refused
Priya approves revision 2 -> Approved
Priya approves the seven-day page -> Stale
```

DesignReview.cs prints five scenario lines, then the choice:

```text
email in the request, nothing down -> Recorded
email in the request, email down -> ErrorAfterSave
managed cloud queue, email down -> BreaksConstraint
decision with obligation, email down -> RecordedEmailPending
decision with obligation, store down -> NotRecorded
Chosen: decision with obligation
```

**Break.** In `Intake.Accept`, change `("Priya", "approval") => Outcome.Approved,` to `(_, "approval") => Outcome.Approved,` and run ClaimSources.cs again. The fourth line becomes `ticket says Priya agreed -> Approved`, and the program stops with `System.InvalidOperationException: ticket says Priya agreed`. A rule that reads what a message claims, but not who supplied it, turns Maya's report of a conversation into Priya's decision.

Now break DesignReview.cs. Delete `if (design.NeedsCloud) return Reply.BreaksConstraint;` from `Review.Answer` and run it again. The third line becomes `managed cloud queue, email down -> RecordedEmailPending`, and the program stops with `System.InvalidOperationException: managed cloud queue`. Without the constraint, the cloud design looks as reliable as the chosen one, so a review must check stated constraints as well as quality scenarios.

Chapter 2, *Introducing ServiceMind, our reference application*, runs the first part of ServiceMind on your own computer. You will submit Maya's catalogue line as different callers and see two decisions that one HTTP response can blur: whether this caller may run the reviewer's eligibility check, and whether the terms meet the rule.

[Book contents](../CONTENTS.md) · [Introduction](../INTRODUCTION.md) · [Next chapter](02-introducing-servicemind-our-reference-application.md)
