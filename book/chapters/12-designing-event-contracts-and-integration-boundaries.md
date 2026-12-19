# Chapter 12. Designing event contracts and integration boundaries

Timeline's current reader accepts the approval payload. Alex adds a harmless display field, but another proposed change turns the revision from an integer into text. The two changes need different compatibility decisions.

An **event contract** is the agreement between a producer and its consumers about the identity, shape and meaning of a published fact. A **wire format** is the representation transmitted between them. A **schema** describes the allowed fields and types. A **version** identifies a compatible interpretation of that representation.

A contract includes more than JSON. It also defines who may publish the fact, which business identity it concerns, what a missing field means, and what changes consumers can tolerate. ServiceMind needs those agreements even when every module initially deploys together.

This chapter designs RequestApproved and follows an older consumer through an additive change. The C# exercise runs in the .NET 10 companion. The broker and Sinew registration described afterwards belong to the target durable integration.

## Establish the invariant meaning

The approval event means that Requests committed a human decision about one revision. Its identifiers must preserve that meaning. It does not mean the provider created the resource, that evidence stays valid indefinitely or that every recipient may read the original ticket.

An event carries both the fact being reported and the information needed to deliver it. The **payload** says that Priya’s decision D4 approved revision 2 of Maya’s database case, R42. The **envelope** identifies the approval event as E9 and includes its tenant, contract name, version and link to the case. If the publisher retries delivery, it sends the same event identity. A new decision produces a new event.

Here is an illustrative decoded envelope with abbreviated identities.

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

**Coordinated Universal Time**, or **UTC**, supplies a common reference for an instant. The Z suffix in decidedAt denotes UTC. A user interface may display that instant in a local time zone without changing the recorded event time. A correlation identifier supports diagnosis. It does not replace an operation key or determine whether a consumer has processed E9.

**Alternatives.** CloudEvents, a specification from a graduated Cloud Native Computing Foundation project, standardises the envelope instead of leaving each team to name its own fields. Every event carries `id`, `source`, `specversion` and `type`, and may add `time`, `subject` and other attributes. Sinew's default wire profile already follows CloudEvents 1.0. With it, the message identity above travels as `id`, the contract name as `type`, and the name and version together in `dataschema`, with tenant and correlation as extension attributes. AsyncAPI answers a different question. It began as an adaptation of OpenAPI and describes message-driven APIs in a machine-readable, protocol-agnostic document of channels, operations and messages. Write one when a team outside your release needs a published catalogue of channels and payloads to review. [CloudEvents 1.0.2 specification](https://github.com/cloudevents/spec/blob/v1.0.2/cloudevents/spec.md) · [AsyncAPI specification](https://www.asyncapi.com/docs/reference/specification/latest)

## Identify the integration boundary

The producer owns its internal request entity. Consumers own their records and deployment lifecycles. A contract is a small shared boundary between those owners.

```mermaid
flowchart TB
    accTitle: Figure 12.1
    accDescr: An explicit mapping projects the internal Requests entity into the RequestApproved wire format. Notifications interprets those fields as a notification job. Timeline interprets the same public fields as an activity entry.
    Entity[Internal Requests entity] --> Map[Explicit mapping]
    Map --> Event[RequestApproved wire contract]
    Event --> N[Notifications contract reader]
    Event --> T[Timeline contract reader]
    N --> Job[Notification job]
    T --> View[Activity entry]
```

*Figure 12.1. Mapping exposes selected facts. Internal entity fields stay inside Requests, while each consumer interprets the public contract into its own model.*

An **object–relational mapper**, or **ORM**, maps program objects to database records. Avoid serializing one of its persistence entities directly. A new navigation property could expose private data or create a larger recursive payload. A renamed internal status could change a consumer's interpretation. An explicit contract makes those changes reviewable.

A contract also establishes authority. An envelope supplied by an arbitrary external client does not become trustworthy because it declares tenant Inventory. The trusted transport and entry integration must establish which producer may publish for that destination. The consumer then checks business scope before writing effects.

## Distinguish compatible shape from compatible meaning

An optional decisionReason field can be additive if old readers ignore it and new readers define a missing value. Changing revision from an integer to a string is a shape break. Reinterpreting revision as input version is a semantic break even if the JSON still deserializes.

Document field-level rules. Are identifiers case-sensitive? Can decidedAt be absent? Is revision positive? Is an optional value missing or explicitly null? A permissive deserializer does not decide the business meaning.

| Change | Expected treatment |
| --- | --- |
| Add optional display-only reason | Old consumers may ignore it. New readers handle absence. |
| Rename decisionId | Supply an explicit migration or new contract version. |
| Change revision meaning | New semantic contract and controlled migration |
| Add private ticket text | Review disclosure and recipient scope before publishing. |
| Make an optional field mandatory | Backfill/default strategy or a new version |

Adding a field can still cause operational problems through message size or logging. Compatibility review includes recipients and failure policy as well as type definitions.

## Run an old-reader exercise

Read `src/ServiceMind.Lessons/ContractLesson.cs` below. From the companion repository root, run the old-consumer experiment.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- contracts
```

It deliberately selects required fields while ignoring new optional ones. Expect `Additive field accepted; changed revision type rejected.`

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

The JSON kind check excludes Booleans and strings before TryGetInt32 tests the numeric range. A field containing true is not revision 1. This small detail illustrates why readers should validate domain constraints deliberately. The lesson isolates compatibility. A full consumer also verifies envelope integrity, required identifiers, time representation and trusted tenant context.

## Walk a migration across deployments

1. **Publish the baseline.** Preserve a representative version-1 fixture and its expected consumer records.
2. **Prepare tolerant readers.** Verify old readers accept the proposed optional field and new readers handle its absence.
3. **Change the producer mapping.** Emit the additive field without changing the identity of the underlying approval.
4. **Run mixed versions.** Deliver old and new examples to both readers. Inspect effect identities and failure reasons.
5. **Observe rejection.** Change revision to a string. Require a classified contract failure with no business effect.
6. **Retire deliberately.** If a new major contract is necessary, record how outstanding old messages are drained or adapted before removing the old reader.

Never make the relay rewrite historical payloads in place merely to satisfy a new consumer. That changes the evidence of what the producer committed. A controlled adapter can translate an old contract while preserving provenance and a stable intended effect.

```mermaid
sequenceDiagram
    accTitle: Figure 12.2
    accDescr: An old and a new consumer both process the baseline event. The new one interprets a missing reason using its documented default. With an optional reason present, the old reader ignores it and the new one uses it for display.
    participant P as Producer
    participant O as Old consumer
    participant N as New consumer
    P->>O: v1 baseline
    O->>O: Commit known effect
    P->>N: v1 baseline
    N->>N: Apply documented missing-field default
    P->>O: v1 plus optional reason
    O->>O: Ignore optional field
    P->>N: v1 plus optional reason
    N->>N: Use reason for display
```

*Figure 12.2. Both consumers preserve the approval meaning during an additive transition. Independent inbox scopes let each commit its own effect.*

## Keep serialisation and routing explicit in Sinew

The upstream sample uses a Message declaration with a stable wire name and version on an IIntegrationEvent type. Its JSON context declares the serialised payload. These are distinct from routing, which selects a queue or event destination.

Use the pinned sample as API reference when implementing ServiceMind. Register the contract and serialiser metadata alongside its destination. A renamed C# class can retain its wire identity, but consumers still need the documented shape and semantics. [Pinned producer contract](https://github.com/thomas-tran/sinew/blob/v1.0.0/samples/OutboxShop/Orders.cs)

A missing contract registration should fail before accepted business work is acknowledged if staging is part of that transaction. Treat such failure as a composition defect rather than silently discarding the outgoing fact.

## Review retention and privacy

A subscriber may retain a payload much longer than the producer's web response. Include only facts needed for its purpose. Credentials, prompts and private notes rarely belong in a general approval event. A consumer needing additional details can use a permitted query, accepting that query's availability and current-data semantics.

Decide how long rejected messages and inbox entries remain available. Retention must cover the recovery and replay windows the team promises. A schema change introduced after all useful rejection evidence has expired can leave operators unable to explain a missing projection.

## Distinguish event time from receipt time

Priya approves on Friday. Timeline is paused until Monday. When Maya opens the activity list, on which day should she find the decision? Friday belongs to the approval fact. Monday belongs to Timeline’s processing record and helps Oliver explain the delay. Preserve both values. If a rebuild uses its current clock for the approval, replaying an unchanged message moves a historical business decision to a different day.

Clock values across machines can differ, so time alone is a weak ordering token. A producer-owned revision or sequence can establish a stronger relation for one case. That sequence still needs a defined meaning. It might order all case changes, only accepted revisions or only published integration facts.

A consumer cannot infer a missing event from an undocumented gap. If sequence 4 and 6 are consecutive approval decisions while 5 was a private internal change, waiting forever for 5 would strand the projection. Specify what the counter orders and whether consumers can see every member of that sequence.

## Make unknown contracts an observable failure

An older consumer may receive a contract version it does not support after an upgrade. It should classify the failure, retain sufficient safe context and avoid creating a partial business effect. Repeatedly parsing the same incompatible bytes under a transient retry policy only delays diagnosis.

An explicit compatibility adapter can translate a known old contract into the consumer's current internal representation. It must preserve the old fact's meaning. Filling a new mandatory field with a guessed value changes that meaning and should be treated as a business decision, not silent deserialization convenience.

For ServiceMind, an older approval fact might lack a later optional display reason. Defaulting the display to an empty explanation is reasonable. It might also lack a newly required evidence reference for a privileged operation. That cannot automatically establish that the old decision satisfied the new policy. The execution boundary must apply the documented grandfathering or renewal rule.

## Build a contract fixture set

Keep examples of the original contract, additive changes, malformed data, unsupported versions and fields that must stay private alongside the consumer tests. Each fixture should identify the expected reader result and whether any durable effect may be committed.

Include an event with the correct shape but an impossible revision or missing decision identity. Include the same envelope identity with a different payload. Include a valid event from an unaccepted producer context. These cases exercise distinct boundaries that a JSON schema alone cannot establish.

A useful contract review asks both “can this reader parse the message?” and “what will it believe after parsing?” The second question catches semantic changes that survive every type check.

## Walk an incompatible meaning through a release

Assume version 1 defines revision as the accepted terms Priya reviewed. A new producer starts using the same field for the raw input version. Both values are integers. Both may happen to equal 2 in a demonstration. The old consumer parses the message successfully while attaching the decision to the wrong record.

This is a semantic incompatibility. A **semantic change** alters what a value means even if its type stays constant. To expose it, use a fixture in which input version 4 produced accepted review revision 2. Ask each consumer which terms D4 approved. A type-only test cannot answer that question.

A safe transition preserves the old meaning and adds an explicitly named field when needed. Document whether the added field is optional and what absence means. If the old meaning must change, introduce a deliberately versioned contract and migration policy. Keep old queued messages readable for their supported retention period. Test the transition with both old and new readers, then compare the activity against the accepted terms. Successful parsing alone must not be the assertion.

## Give an envelope identity one meaning

A **causation identifier** names the message or operation that directly caused another record. A **correlation identifier** groups related work for investigation. A **message identifier** recognises one logical outgoing message through repeated delivery. These relationships can coexist in the envelope.

For the example, E9 and M9 correlate with R42. Both originate from accepted decision D4, but they represent different communications. O7 identifies the intended allocation. Retrying M9 retains M9. Publishing an outcome of O7 creates a new message identity while retaining the operation and correlation relationships.

These identifiers should be generated by their owner and preserved by transport translation. A consumer should not replace a missing operation key with the current delivery ID. That would make a redelivery or republished command appear to request new business work.

A tenant field also needs provenance. A JSON string identifying Inventory cannot independently prove that a producer may publish into that scope. Authentication, permitted destinations and receiver policy establish the trusted producer boundary. Validate envelope claims against that boundary.

## Avoid treating an integration fact as an execution grant

RequestApproved can support a notification, but it does not grant arbitrary resource creation to every consumer. Fulfilment receives a directed instruction with an intended operation and accepted terms. Its execution path still checks the prerequisites required by the reference policy.

This distinction limits the event payload. A raw session token is unnecessary for explaining approval and may be expired by delivery time. A complete personnel record expands the disclosure to every subscriber. Publish the selected decision facts, preserve ownership and obtain current execution authority through the explicit workflow boundary.

## Can an older reader explain the approved price?

Finance wants the approved resource cost in RequestApproved. Is cost a display estimate or the binding amount Priya accepted? If it is binding, the approved revision must identify its currency and pricing context. Publishing a new estimate later under the same decision identity would change the fact.

Write examples for an older consumer, an omitted cost, a different currency and a late replay. State whether each is accepted, defaulted or rejected. A useful contract review makes those answers explicit before the DTO is committed.

## Run, expect, break

**Run.** From the repository root, after the Release build of the lessons project in Chapter 10, run the old-reader exercise.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- contracts
```

**Expect.** One line: `Additive field accepted; changed revision type rejected.`

**Break.** In `ContractLesson.cs`, delete `revision.ValueKind != JsonValueKind.Number ||` from the revision check, then run the same command again. It rebuilds the project first. The lesson now fails with `InvalidOperationException: The requested operation requires an element of type 'Number', but the target element has type 'String'.` The string revision is still refused, but as an unclassified runtime error instead of the reader's `InvalidDataException`. That proves the explicit kind check is what turns a shape break into the classified contract failure that *Make unknown contracts an observable failure* asks for. Restore the line afterwards.

**Companion lab.** The service-desk companion applies these contract rules to signed monitoring events and discovery batches. [Companion labs and pilot evidence](../COMPANION-LABS.md)

The compatible contract still leaves the browser waiting question unresolved. Chapter 13 decides which outcome must be complete before Priya receives confirmation.

[Book contents](../CONTENTS.md) · [Previous chapter](11-thinking-in-commands-queries-and-events.md) · [Next chapter](13-moving-from-synchronous-calls-to-asynchronous-messaging.md)
