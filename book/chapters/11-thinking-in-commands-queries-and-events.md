# Chapter 11. Thinking in commands, queries and events

Priya's three-day approval is now a precise local decision. Fulfilment must allocate the database, Notifications must arrange an update, and Timeline must retain activity. A single message called ProcessRequest would leave their responsibilities unclear.

A **query** asks for information, a **command** asks an owner to perform work, and an **event** states that something happened. These meanings describe the relationship between participants. They remain useful whether the interaction is a method call or a message delivered through a broker.

**Event-driven architecture** lets producers publish facts and consumers react independently. A producer owns the fact. A consumer owns its reaction. ServiceMind combines that collaboration with directed commands because an approved request also creates a specific allocation obligation.

This chapter establishes the vocabulary for Part III. Its diagrams describe the target durable workflow. You can work through the classification and responsibility exercises without running a broker. The concrete dispatch and outbox mechanisms appear in Chapters 13 and 14.

## Recognise an intention in the message

ServiceMind sends two messages after Priya approves Maya’s database request. M9 is the fulfilment command, named FulfilRequest. It tells the Fulfilment module to carry out the original database allocation (O7). E9 is the approval event, named RequestApproved. It tells Notifications and Timeline that Priya’s decision (D4) has been recorded. The message identifiers let each recipient recognise a repeated delivery. The command and event names tell the recipient how to respond.

| Message | Meaning | Responsible participant |
| --- | --- | --- |
| GetRequestStatus | Return information the caller may see. | Requests owns the answer. |
| ApproveRequest | Attempt a decision about expected terms. | Requests may accept or reject it. |
| FulfilRequest | Perform the allocation associated with O7. | Fulfilment owns progress and reconciliation. |
| RequestApproved | D4 accepted revision 2. | Requests owns the fact; each subscriber owns its response. |
| ResourceProvisioned | The provider returned a resource for O7. | Fulfilment establishes the outcome; Requests reconciles readiness. |

An imperative name is a useful convention for commands, and a past-tense name is useful for events. Names alone cannot guarantee correct semantics. A message called Approved that a consumer interprets as permission to approve something else still needs a clearer contract.

## Distinguish authority from notification

A command recipient can reject work for a documented reason. Priya's approval command may lose a revision race. FulfilRequest may arrive after cancellation. The message expresses intention, while the owner checks whether that intention can still be executed.

An event describes a fact already established by its producer. A notification consumer's outage does not make D4 cease to exist. It delays one reaction. This distinction is what allows Requests to return an honest approval confirmation while a subscriber catches up.

Avoid giving both the command and the event the same external effect. If Fulfilment creates a database when it receives RequestApproved and also when it receives FulfilRequest, one decision can initiate two allocations. Choose the initiating path and test it. In this reference design, the directed command initiates O7; the approval fact supports independent observers.

## Classify the messages without a broker

Save the complete listing as Chapter11.cs outside another project. With .NET 10, run `dotnet run --file Chapter11.cs`.

Each row gives a message's name, its declared kind, whether it asks the recipient to change state, whether its producer has committed the fact it reports, and how many recipients receive it. The first five rows are the messages from the table above. Predict the last four before running the listing. A read that also assigns Maya's case R42 to Priya changes state. AllocateDatabase is published as an event but tells Fulfilment what to do. A RequestApproved for Priya's stale revision 1 has the right name and no committed decision behind it. The allocation instruction M9, published to two subscriptions, gives one allocation two owners.

```csharp
var cases = new (string Label, Message Message, string Expected)[]
{
    ("Maya reads R42", new("GetRequestStatus", Kind.Query, false, false, 1), "query"),
    ("Priya approves revision 2", new("ApproveRequest", Kind.Command, true, false, 1), "command"),
    ("M9 asks Fulfilment for O7", new("FulfilRequest", Kind.Command, true, false, 1), "command"),
    ("E9 reports D4", new("RequestApproved", Kind.Event, false, true, 2), "event"),
    ("Fulfilment reports Ref7", new("ResourceProvisioned", Kind.Event, false, true, 1), "event"),
    ("read that also assigns R42", new("GetPendingReview", Kind.Query, true, false, 1),
        "refused: a query must not change state"),
    ("event telling Fulfilment to allocate", new("AllocateDatabase", Kind.Event, true, true, 2),
        "refused: an event must not instruct"),
    ("fact for stale revision 1", new("RequestApproved", Kind.Event, false, false, 2),
        "refused: no committed fact"),
    ("M9 published to two subscriptions", new("FulfilRequest", Kind.Command, true, false, 2),
        "refused: a command needs one owner")
};

foreach (var (label, message, expected) in cases)
{
    var actual = Messages.Classify(message);
    Console.WriteLine($"{label}: {message.Name} -> {actual}");
    if (actual != expected)
        throw new InvalidOperationException(label);
}

enum Kind { Query, Command, Event }

record Message(string Name, Kind Declared, bool AsksForChange, bool FactCommitted, int Owners);

static class Messages
{
    public static string Classify(Message message) => message.Declared switch
    {
        Kind.Query when message.AsksForChange => "refused: a query must not change state",
        Kind.Command when message.Owners != 1 => "refused: a command needs one owner",
        Kind.Event when message.AsksForChange => "refused: an event must not instruct",
        Kind.Event when !message.FactCommitted => "refused: no committed fact",
        _ => message.Declared.ToString().ToLowerInvariant()
    };
}
```

The checks follow the questions this chapter asks. A query is refused if answering it changes state. A command is refused unless exactly one owner receives it. An event is refused if it instructs its recipients, and then if no committed fact stands behind it. The stale-revision row is the one a naming rule cannot catch. RequestApproved is a proper past-tense name, so only the producer's commit decides whether the message reports a fact.

## Read the collaboration

A topology view shows logical delivery paths. An arrow labelled with a message identifies what a recipient receives. A queue shared by several worker instances distributes work among them. Separate subscriptions deliver independent copies to different owners.

```mermaid
flowchart TB
    accTitle: Figure 11.1
    accDescr: Committed decision D4 creates M9 and E9. M9 directs Fulfilment through its queue. E9 reports an approval to two independent subscriptions, one for Notifications and one for Timeline.
    D[Decision D4 committed] --> C[FulfilRequest M9]
    D --> E[RequestApproved E9]
    C --> F[Fulfilment queue]
    E --> N[Notifications subscription]
    E --> T[Timeline subscription]
    class F,N,T messaging
```

*Figure 11.1. One directed obligation and two independent reactions follow the decision. Multiple notification workers share notification work; Timeline receives its own copy.*

Adding a subscriber also adds operational responsibilities. It needs a queue or subscription, a compatible contract, access to its required data and a recovery path. A subscriber introduced after publication needs history or backfill if it must show earlier decisions. Chapter 16 follows the consistency consequences. [Event-driven architecture](https://learn.microsoft.com/en-us/azure/architecture/guide/architecture-styles/event-driven)

## Follow the same decision through different message kinds

```mermaid
sequenceDiagram
    accTitle: Figure 11.2
    accDescr: Priya approves revision 2. Requests commits the decision and outgoing records before replying. Fulfilment receives an instruction about O7 and later reports its result. Notifications and Timeline independently receive the fact about D4.
    participant P as Priya
    participant R as Requests
    participant F as Fulfilment
    participant N as Notifications
    participant T as Timeline
    P->>R: Approve revision 2
    R->>R: Commit decision and outgoing records
    R-->>P: Approval accepted
    R-->>F: FulfilRequest O7
    R-->>N: RequestApproved D4
    R-->>T: RequestApproved D4
    F-->>R: ResourceProvisioned O7
```

*Figure 11.2. The event and command may arrive in different orders. Message labels identify their meanings; line style alone does not establish durability. The sequence shows responsibilities rather than a global ordering guarantee.*

1. **Inspect the incoming command.** Requests receives the expected revision and trusted caller. It checks authority and current state.
2. **Commit the local outcome.** D4 and the outgoing records become durable together. A failed transaction establishes no approval fact.
3. **Acknowledge the decision.** Priya sees accepted approval. That response has no claim that a provider already succeeded.
4. **Deliver the obligation.** Fulfilment receives O7 and records a job under its own transaction.
5. **Deliver the fact independently.** Notifications and Timeline update their own records. Either can lag while the other progresses.
6. **Reconcile the result.** Requests accepts the provisioning outcome only when the case still permits availability.

The last check prevents an authentic late outcome from reviving cancelled work. A fact can be historically true and still fail to justify a current transition.

## Choose a delivery path by asking who needs the work

Alex wants the approval to start allocation, update Maya's activity list and inform her. Before configuring a broker, ask which results the browser must wait for, who owns each delayed action and what a new consumer needs to learn about the past. A **retained stream** keeps messages for a defined period so consumers can revisit them by reading from a recorded position. That is a separate requirement from delivering a message to the current subscribers.

| ServiceMind requirement | Starting choice | Test the choice |
| --- | --- | --- |
| Decide whether seven days fits a catalogue rule. | Call the rule in the current process. | The user gets the answer without creating pending work. |
| Ensure one owning worker takes responsibility for O7. | Persist an allocation job, then use a work queue if another process must receive the instruction. | Stop the worker and confirm the accepted obligation is available when it returns. |
| Let Notifications and Timeline react independently. | Publish the approval fact to separate subscriptions. | Pause Timeline and check that Notifications can still progress. |
| Build an activity view for decisions accepted before Timeline existed. | Backfill from authoritative history. Consider a retained stream if replay is an ongoing requirement. | Compare the rebuilt view with the decision records across the cutover, including approvals that arrive during the backfill. |

The first three choices serve different needs within one application. A local calculation has no reason to wait for a remote subscriber. A directed command needs one owner even if several worker processes share the queue. An approval event can have several legitimate readers, each with its own recovery path. For a deeper comparison of queues, subscriptions and retained history, see [Designing Event-Driven Architecture](https://www.grizzlypeaksoftware.com/books/designing-event-driven-architecture).

## Separate local events from integration events

A local domain event can express a change within one module. Its handlers might update related in-memory state before the owning transaction completes. Its lifetime and transaction policy belong to the module.

Suppose Requests renames its internal approval property tomorrow. A local handler can change in the same build. An E9 already waiting for Timeline still contains yesterday’s bytes. An **integration event** crosses that ownership and release boundary. Give it a stable wire name and chosen fields so Timeline can interpret the queued copy after Requests has shipped. A serialised mutable entity would quietly turn each internal rename into a migration for another team.

Sinew 1.0.0 distinguishes in-process IEvent publication from IIntegrationEvent publication configured through messaging. Local command SendAsync invokes a local handler. It does not send a remote command to a broker. The outbox and explicit message staging provide the durable handoff. Verify which API matches the promise before writing a handler. [Pinned sending and publishing guide](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/messaging/sending-and-publishing.md)

## Choose facts with useful information

RequestApproved should identify the case, revision, decision and decision time within the trusted tenant scope. It should give consumers enough information to identify their own logical work. Raw ticket text, private reviewer notes and credential presentations expose additional information to every subscriber.

A small fact may require a permitted lookup for current recipient details. That adds an availability dependency to the consumer. A richer fact reduces lookups but creates another copy of information that can become stale. Make that trade-off explicit for each field.

Current readiness is a different question from historical approval. A consumer must not assume that receiving RequestApproved means the case remains active forever. A notification can truthfully say that a decision occurred while linking to a current status view.

## Decide whether a reaction belongs in the commit

A required local decision-audit record can belong in Requests' approval transaction. A derived reporting activity can lag and be rebuilt. Calling both records audit does not settle their consistency requirements.

State whether acceptance is valid without the record. That answer determines whether it is part of the owning commit or an independent reaction.

## Reuse the command and query distinction

Chapter 6 separated submission and read contracts, which is command–query separation. CQRS adds a read model of its own. Neither requires a broker, and a broker does not require separate read and write databases. A costly derived view is an additional choice with a refresh and recovery path, developed in Chapter 16.

A command can return a receipt. Its purpose remains a requested change. A query returns information without intentionally changing authoritative business state.

## Resolve a failed command without inventing an event

Suppose Priya attempts revision 1 after revision 2 has been saved. The command is validly formed, but the attempt cannot be accepted. Return the documented conflict through the authorised operation. Do not publish RequestApproved because no such fact exists.

An audit record can describe an attempted action. Its contract and visibility differ from the business event for a committed decision. Timeline may show accepted business changes while a protected security audit records denied attempts. Combining those records without a distinction can make a failed attempt appear to have changed the case.

This is a general naming test. Ask what a consumer is entitled to believe after reading the message. If the answer depends on consulting logs to discover whether the producer actually committed, the contract needs a clearer meaning.

## What does the recipient owe?

Priya clicks Approve once. Fulfilment and Timeline are both online. Sketch what each should do if it receives a second copy of the same message. Then try giving Timeline the allocation instruction and Fulfilment the approval activity. Which recipient now has enough information and authority to do its job?

Use the four proposals below to check your sketch. Each row names the promise its recipient is being asked to keep.

| Proposed operation | Suitable meaning | Design question |
| --- | --- | --- |
| Send Maya the latest case status | Query for current state, then a notification command | Who may read the status, and who owns delivery? |
| Record that a manager approved | Event after the owning commit | Which decision and terms does it identify? |
| Allocate the approved database | Directed command | What operation key survives retry? |
| Show team approval activity | Independent event reaction | How does the view catch up after an outage? |

Now require training completion before a particular access task starts. An event saying the course was assigned does not establish completion. The coordinator needs a current prerequisite result before issuing the access instruction. Chapter 22 applies that distinction to the onboarding plan.

## Run, expect, break

**Run.** Save the listing from *Classify the messages without a broker* as Chapter11.cs in an empty directory, then run it from that directory.

```powershell
dotnet run --file Chapter11.cs
```

**Expect.** Nine lines, one per row. The five messages from the opening table keep their declared kinds, and each misclassified row names its refusal. The run ends with these two lines.

```text
fact for stale revision 1: RequestApproved -> refused: no committed fact
M9 published to two subscriptions: FulfilRequest -> refused: a command needs one owner
```

**Break.** Delete the line `Kind.Event when !message.FactCommitted => "refused: no committed fact",` and run the listing again. The stale-revision row now prints `fact for stale revision 1: RequestApproved -> event`, and the program stops with `Unhandled exception. System.InvalidOperationException: fact for stale revision 1`. The name passed every remaining check, which proves that Priya's committed decision, not the past-tense wording, is what makes RequestApproved a fact.

The message meanings are now explicit. Chapter 12 defines the payload and envelope agreements that let recipients interpret them across releases.

[Book contents](../CONTENTS.md) · [Previous chapter](10-modelling-business-rules-approvals-and-concurrency.md) · [Next chapter](12-designing-event-contracts-and-integration-boundaries.md)
