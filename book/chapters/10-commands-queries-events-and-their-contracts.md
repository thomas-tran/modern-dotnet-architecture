# Chapter 10. Commands, queries, events and their contracts

Priya's three-day approval is now a precise local decision. Fulfilment must allocate the database, Notifications must arrange an update and Timeline must retain activity. A single message called ProcessRequest would leave their responsibilities unclear.

A **query** asks for information, a **command** asks an owner to perform work, and an **event** states that something happened. These meanings hold for a method call and a broker message alike. **Event-driven architecture** lets producers publish facts and consumers react independently. The producer owns the fact and each consumer owns its reaction. ServiceMind adds directed commands because an approved request also creates a specific allocation obligation.

A published fact also owes its readers a contract that survives the producer's next release. This chapter classifies ServiceMind's messages, then designs the RequestApproved contract and tests an older reader against it. Both C# exercises run without a broker. Chapters 11 and 12 supply the dispatch and outbox mechanisms behind the diagrams.

## Recognise an intention in the message

After Priya approves Maya's database request, ServiceMind sends two messages. M9, the fulfilment command FulfilRequest, tells Fulfilment to carry out the database allocation O7. E9, the approval event RequestApproved, tells Notifications and Timeline that Priya's decision D4 has been recorded. The identifiers let a recipient recognise a repeated delivery. The names tell it how to respond.

| Message | Meaning | Responsible participant |
| --- | --- | --- |
| GetRequestStatus | Return information the caller may see. | Requests owns the answer. |
| ApproveRequest | Attempt a decision about expected terms. | Requests may accept or reject it. |
| FulfilRequest | Perform the allocation associated with O7. | Fulfilment owns progress and reconciliation. |
| RequestApproved | D4 accepted revision 2. | Requests owns the fact; each subscriber owns its response. |
| ResourceProvisioned | The provider returned a resource for O7. | Fulfilment establishes the outcome; Requests reconciles readiness. |

Imperative names suit commands and past-tense names suit events, but a name cannot guarantee the meaning. A consumer that reads a message called Approved as permission to approve something else still needs a clearer contract.

## Distinguish authority from notification

A command recipient can reject work for a documented reason. Priya's approval may lose a revision race, and FulfilRequest may arrive after cancellation. An event reports a fact its producer has already established. If Notifications is down, Priya's decision D4 still exists and only one reaction waits, so Requests can confirm the approval honestly while subscribers catch up.

A rejected command therefore produces no event. If Priya approves revision 1 after revision 2 was saved, Requests returns the documented conflict and publishes nothing, because no approval fact exists. A protected security audit may record the denied attempt, but Timeline shows only accepted changes. For an accepted approval, a required decision-audit record belongs inside the commit because the acceptance is not valid without it, while a derived activity can lag and be rebuilt.

Do not give the command and the event the same external effect. If Fulfilment allocated on both RequestApproved and FulfilRequest, one decision could start two allocations. Here the command M9 starts allocation O7 and the event E9 serves observers. In each case, ask what a consumer is entitled to believe after reading the message. If it would need logs to learn whether the producer committed, the contract is unclear.

## Classify the messages without a broker

The listing below turns these rules into checks. Each row records a message's name, its declared kind, whether it asks for a change, whether its producer committed the fact, and how many recipients receive it. The first five rows come from the table above. The last four each break one rule. Predict their results before you run the listing as *Run, expect, break* describes.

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

The stale-revision row is the one a naming rule cannot catch. RequestApproved is a proper past-tense name, so only the producer's commit decides whether the message reports a fact.

## Read the collaboration

Worker instances that share a queue divide its work, while separate subscriptions deliver independent copies to different owners.

```mermaid
flowchart TB
    accTitle: Figure 10.1
    accDescr: Committed decision D4 creates M9 and E9. M9 directs Fulfilment through its queue. E9 reports an approval to two independent subscriptions, one for Notifications and one for Timeline.
    D[Decision D4 committed] --> C[FulfilRequest M9]
    D --> E[RequestApproved E9]
    C --> F[Fulfilment queue]
    E --> N[Notifications subscription]
    E --> T[Timeline subscription]
    class F,N,T messaging
```

*Figure 10.1. One directed obligation and two independent reactions follow the decision. Multiple notification workers share notification work; Timeline receives its own copy.*

Each subscriber brings its own queue or subscription, a compatible contract, access to the data it needs and a recovery path. Chapter 14 follows what a lagging subscriber means for consistency. [Event-driven architecture style](https://learn.microsoft.com/en-us/azure/architecture/guide/architecture-styles/event-driven)

## Follow the same decision through different message kinds

```mermaid
sequenceDiagram
    accTitle: Figure 10.2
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

*Figure 10.2. The command and events may arrive in any order. Message labels identify their meanings; line style alone does not establish durability.*

1. **Inspect the incoming command.** Requests checks the trusted caller's authority, the expected revision and the current state.
2. **Commit the local outcome.** Priya's decision, D4, and the outgoing records become durable together. A failed transaction establishes no approval fact.
3. **Acknowledge the decision.** Priya sees an accepted approval, with no claim that the provider has succeeded.
4. **Deliver the obligation.** Fulfilment receives the allocation, O7, and records a job in its own transaction.
5. **Deliver the fact independently.** Notifications and Timeline update their own records, and either can lag behind the other.
6. **Reconcile the result.** Requests accepts the provisioning outcome only if the case still permits availability.

That last check stops an authentic late outcome from reviving cancelled work. A fact can be historically true and still fail to justify a current transition.

## Choose a delivery path by asking who needs the work

Alex wants the approval to start allocation, update Maya's activity list and inform her. Before configuring a broker, ask what the browser must wait for, who owns each delayed action and what a new consumer must learn about the past. A **retained stream** answers the last question by keeping messages for a defined period, so consumers can read them again from a recorded position. [Designing Event-Driven Architecture](https://www.grizzlypeaksoftware.com/books/designing-event-driven-architecture)

| ServiceMind requirement | Starting choice | Test the choice |
| --- | --- | --- |
| Decide whether seven days fits a catalogue rule. | Call the rule in the current process. | The answer creates no pending work. |
| One owning worker takes responsibility for allocation O7. | Persist an allocation job, then use a work queue if another process must receive it. | Stop the worker; the obligation is waiting when it returns. |
| Notifications and Timeline react independently. | Publish the approval fact to separate subscriptions. | Pause Timeline; Notifications still progresses. |
| Show decisions accepted before Timeline existed. | Backfill from authoritative history, or use a retained stream if replay is ongoing. | Compare the rebuilt view with the decision records, including approvals that arrive during the backfill. |

## Separate local events from integration events

A local domain event expresses a change within one module, under that module's transaction policy. Suppose Requests renames its internal approval property tomorrow. A local handler changes in the same build, but an approval event E9 already waiting for Timeline still holds yesterday's bytes. An **integration event** crosses that ownership and release boundary, so it needs a stable wire name and chosen fields.

The agreement around such a fact is its **event contract**: the identity, shape and meaning a producer promises its consumers. The **wire format** is the representation transmitted, a **schema** describes the allowed fields and types, and a **version** identifies a compatible interpretation. The contract also says who may publish the fact and what a missing field means. ServiceMind needs one even while every module deploys together, because a queued message outlives the build that wrote it.

```mermaid
flowchart TB
    accTitle: Figure 10.3
    accDescr: An explicit mapping projects the internal Requests entity into the RequestApproved wire format. Notifications interprets those fields as a notification job. Timeline interprets the same public fields as an activity entry.
    Entity[Internal Requests entity] --> Map[Explicit mapping]
    Map --> Event[RequestApproved wire contract]
    Event --> N[Notifications contract reader]
    Event --> T[Timeline contract reader]
    N --> Job[Notification job]
    T --> View[Activity entry]
```

*Figure 10.3. Mapping exposes selected facts. Internal entity fields stay inside Requests, while each consumer interprets the public contract into its own model.*

Do not serialise the entity that Requests' **object–relational mapper**, or **ORM**, persists. A new navigation property could leak private data, and a renamed internal status could change a consumer's interpretation. An explicit mapping makes such changes reviewable.

Sinew 1.0.0 keeps the two kinds apart. It publishes an IEvent in process and an IIntegrationEvent through configured messaging, and a local command's SendAsync invokes a local handler without involving a broker. In the pinned sample, a Message declaration on the IIntegrationEvent type fixes its wire name and version, so a renamed C# class keeps its wire identity. If staging the message is part of the business transaction, a missing contract registration should fail before the work is acknowledged instead of silently dropping the fact. [Pinned Sinew sending and publishing guide](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/messaging/sending-and-publishing.md) · [Pinned producer contract in the OutboxShop sample](https://github.com/thomas-tran/sinew/blob/v1.0.0/samples/OutboxShop/Orders.cs)

## Establish the invariant meaning

RequestApproved means that Requests committed a human decision about one revision. It does not mean the provider created the resource, that the case is still active or that every recipient may read the original ticket. Nor is it an execution grant. Fulfilment acts on its directed instruction and still checks the policy's prerequisites.

The **payload** carries the fact: Priya's decision D4 approved revision 2 of Maya's case R42 at a recorded time. A subscriber may keep it far longer than the web request lasted, so raw ticket text, private reviewer notes, prompts and credentials stay out. A smaller fact may force a consumer to query for current details, while a richer one creates a copy that can go stale, so decide field by field. The **envelope** carries what delivery needs: the event identity E9, the tenant, the contract name and version, and a correlation. Here is an illustrative decoded envelope with abbreviated identities.

```json
{
  "messageId": "E9",
  "contract": "requests.request-approved",
  "version": 1,
  "tenant": "Inventory",
  "correlationId": "R42",
  "payload": {
    "requestId": "R42",
    "revision": 2,
    "decisionId": "D4",
    "decidedAt": "2026-12-14T00:12:00Z"
  }
}
```

Each identifier has one job. The **message identifier** survives redelivery, so a retried E9 is still E9 and a new decision produces a new event. The **correlation identifier** groups related work for investigation: E9 and the fulfilment command M9 both carry R42. A **causation identifier** names the record that directly caused another, here D4. The allocation O7 keeps its own operation key, even when Fulfilment reports its outcome in a new message. A consumer that substitutes the current delivery ID for a missing operation key makes a redelivery look like new work.

The tenant field needs provenance too. A string naming Inventory cannot prove that a producer may publish into that scope. Authentication, permitted destinations and receiver policy decide that, and the consumer checks business scope before writing effects.

**Alternatives.** CloudEvents, a Cloud Native Computing Foundation specification, standardises the envelope so each team does not invent its own field names. The illustrative envelope above uses its own names. Sinew's default wire profile follows CloudEvents 1.0 and would carry the message identity as `id`, the contract name as `type`, and the name and version together in `dataschema`, with tenant and correlation as extension attributes. AsyncAPI answers a different question. It describes message-driven APIs as a machine-readable document of channels, operations and messages. Write one when a team outside your release needs a published catalogue to review. [CloudEvents 1.0.2 specification](https://github.com/cloudevents/spec/blob/v1.0.2/cloudevents/spec.md) · [AsyncAPI specification](https://www.asyncapi.com/docs/reference/specification/latest)

## Distinguish event time from receipt time

Priya approves on Friday and Timeline is paused until Monday. Maya should find the decision under Friday, the event time that decidedAt records in **Coordinated Universal Time**, or **UTC**, as its Z suffix shows. Monday is Timeline's receipt time, which helps Oliver, who supports the service, explain the delay. Keep both, and never stamp a rebuilt projection with the current clock.

Clocks on different machines disagree, so time is a weak ordering token. A producer-owned sequence orders one case better, but only if consumers know what it counts and whether they see every member. If sequence numbers 4 and 6 are consecutive approvals while 5 was a private change, a consumer waiting for 5 strands its projection.

## Distinguish compatible shape from compatible meaning

Alex proposes two changes to the payload Timeline already reads: an optional display reason, and a revision sent as text instead of an integer. The reason is additive if old readers ignore it and new readers define what its absence means. The text revision is a shape break.

A **semantic change** is harder to see, because it alters what a value means while its type stays the same. Suppose a new producer reuses revision for the raw input version instead of the terms Priya reviewed. Both are integers and may both equal 2 in a demonstration, so the old consumer parses the message and attaches D4 to the wrong terms. A fixture in which input version 4 produced review revision 2 exposes the change: ask each consumer which terms D4 approved. Keep the old meaning and add an explicitly named field, or introduce a new contract version whose old messages stay readable for their retention period.

| Change | Expected treatment |
| --- | --- |
| Add optional display-only reason | Old consumers may ignore it. New readers handle absence. |
| Rename decisionId | Supply an explicit migration or new contract version. |
| Change revision meaning | New semantic contract and controlled migration |
| Add private ticket text | Review disclosure and recipient scope before publishing. |
| Make an optional field mandatory | Backfill/default strategy or a new version |

Document field rules too, such as case sensitivity, whether decidedAt may be absent and whether an optional value is missing or null, because a permissive deserialiser does not decide business meaning. Even an additive field can cause trouble through message size or logging.

## Test an older reader

`src/ServiceMind.Lessons/ContractLesson.cs` plays Timeline's version-1 reader. It selects the fields it needs, ignores new optional ones and rejects a revision that is not a positive integer.

```csharp
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ServiceMind.Lessons;

internal static class ContractLesson
{
    public static (string Case, int Revision, string Decision) Read(string json)
    {
        using var document = JsonDocument.Parse(json);
        var body = document.RootElement;
        if (body.GetProperty("contract").GetString() != "requests.request-approved" ||
            body.GetProperty("version").GetInt32() != 1)
            throw new InvalidDataException("Unsupported contract.");
        var payload = body.GetProperty("payload");
        var revision = payload.GetProperty("revision");
        if (revision.ValueKind != JsonValueKind.Number ||
            !revision.TryGetInt32(out var number) || number < 1)
            throw new InvalidDataException("Invalid revision.");
        return (payload.GetProperty("requestId").GetString()!, number,
            payload.GetProperty("decisionId").GetString()!);
    }

    public static void Run()
    {
        var body = JsonNode.Parse("""
            {"contract":"requests.request-approved","version":1,
             "payload":{"requestId":"R42","revision":2,"decisionId":"D4"}}
            """)!.AsObject();
        var before = Read(body.ToJsonString());
        body["payload"]!["decisionReason"] = "Within current catalogue terms";
        Check.That(Read(body.ToJsonString()) == before,
            "An additive field changed the interpretation.");
        body["payload"]!["revision"] = "2";
        Check.Throws<InvalidDataException>(() => Read(body.ToJsonString()));
        body["payload"]!["revision"] = true;
        Check.Throws<InvalidDataException>(() => Read(body.ToJsonString()));
        Console.WriteLine("Additive field accepted; changed revision type rejected.");
    }
}
```

The kind check rejects strings and Booleans before TryGetInt32 tests the range, so a field containing true is never read as revision 1. A full consumer also verifies envelope integrity, required identifiers, time representation and trusted tenant context.

## Walk a migration across deployments

Readers upgrade on their own schedules, so roll out even an additive change in steps.

1. **Publish the baseline.** Keep a representative version-1 fixture and its expected consumer records.
2. **Prepare tolerant readers.** Check that old readers accept the optional field and new readers handle its absence.
3. **Change the producer mapping.** Emit the additive field without changing the approval's identity.
4. **Run mixed versions.** Deliver old and new examples to both readers. Inspect effect identities and failure reasons.
5. **Observe rejection.** Send revision as a string. Require a classified contract failure with no business effect.
6. **Retire deliberately.** Before removing an old reader for a new major contract, record how outstanding old messages are drained or adapted.

Never rewrite stored or queued payloads in place to suit a new consumer, because that changes the evidence of what the producer committed.

## Make unknown contracts an observable failure

An older consumer that receives an unsupported version should classify the failure, keep enough safe context to explain it and create no partial effect. Retrying the same bytes under a transient retry policy only delays diagnosis. Keep rejected messages for at least the recovery and replay windows the team promises, or operators cannot explain a missing projection.

An adapter may translate a known old contract into the consumer's current model if it preserves the old fact's meaning and provenance. Defaulting a missing display reason to an empty explanation is safe. Inventing a newly required evidence reference is not, because it would claim the old decision met the new policy. The execution boundary applies the documented grandfathering or renewal rule instead.

Keep fixtures beside the consumer tests for the original contract, additive changes, malformed data, unsupported versions, private fields, an impossible revision, a missing decision identity, one envelope identity with two payloads and a valid event from an unaccepted producer. Each states the expected result and whether a durable effect may be committed, so together they test what the reader will believe after parsing, which a schema cannot.

Finance now wants the approved cost in RequestApproved. If it is the binding amount Priya accepted, it needs a currency and pricing context. Decide whether an older consumer, an omitted cost, a different currency and a late replay are accepted, defaulted or rejected.

## Run, expect, break

**Run.** Save the listing from *Classify the messages without a broker* as MessageKinds.cs in an empty directory and run it there with .NET 10.

```powershell
dotnet run --file MessageKinds.cs
```

Then, from the companion repository root and after the Release build of the lessons project in Chapter 9, run the old-reader exercise.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- contracts
```

**Expect.** The listing prints nine lines, one per row, and ends with these two.

```text
fact for stale revision 1: RequestApproved -> refused: no committed fact
M9 published to two subscriptions: FulfilRequest -> refused: a command needs one owner
```

The old-reader exercise prints one line: `Additive field accepted; changed revision type rejected.`

**Break.** Delete the listing's line `Kind.Event when !message.FactCommitted => "refused: no committed fact",` and run it again. The stale-revision row prints `fact for stale revision 1: RequestApproved -> event`, and the program stops with `Unhandled exception. System.InvalidOperationException: fact for stale revision 1`. The name passes every remaining check, so only Priya's committed decision makes RequestApproved a fact.

Then delete `revision.ValueKind != JsonValueKind.Number ||` from `ContractLesson.cs` and run the contracts command again, which rebuilds the project first. It fails with `InvalidOperationException: The requested operation requires an element of type 'Number', but the target element has type 'String'.` The string is still refused, but as an unclassified runtime error rather than the reader's `InvalidDataException`. The kind check is what turns a shape break into a classified contract failure. Restore the line afterwards.

Each message now has one meaning, and RequestApproved has a contract that survives a release. Neither settles how long Priya's browser should wait. Chapter 11, *Moving from synchronous calls to asynchronous messaging*, decides which outcome must be complete before Priya receives confirmation.

[Book contents](../CONTENTS.md) · [Previous chapter](09-modelling-business-rules-approvals-and-concurrency.md) · [Next chapter](11-moving-from-synchronous-calls-to-asynchronous-messaging.md)
