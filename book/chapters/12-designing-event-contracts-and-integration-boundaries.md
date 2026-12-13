# Chapter 12. Designing event contracts and integration boundaries

An **event contract** is the agreement between a producer and its consumers about the identity, shape and meaning of a published fact. A **wire format** is the representation transmitted between them. A **schema** describes the allowed fields and types. A **version** identifies a compatible interpretation of that representation.

A contract includes more than JSON. It also defines who may publish the fact, which business identity it concerns, what a missing field means, and what changes consumers can tolerate. ServiceMind needs those agreements even when every module initially deploys together.

This chapter designs RequestApproved and follows an older consumer through an additive change. The Python exercise is runnable with Python 3. The broker and Sinew registration described afterwards belong to the target durable integration.

## Establish the invariant meaning

The approval event means that Requests committed a human decision about one revision. Its identifiers must preserve that meaning. It does not mean the provider created the resource, that evidence stays valid indefinitely or that every recipient may read the original ticket.

Separate the business payload from its delivery envelope. The payload names R42, revision 2 and D4. The envelope identifies event delivery E9, tenant, contract name and version, and correlation with the wider request. Repeating E9 preserves the envelope identity. Creating an unrelated later decision creates a different fact.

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

The timestamp expresses an instant, not a manager's local calendar label. Choose and document UTC representation. A correlation identifier supports diagnosis. It does not replace an operation key or determine whether a consumer has processed E9.

## Identify the integration boundary

The producer owns its internal request entity. Consumers own their records and deployment lifecycles. A contract is a small shared boundary between those owners.

```mermaid
flowchart LR
    Entity[Internal Requests entity] --> Map[Explicit mapping]
    Map --> Event[RequestApproved wire contract]
    Event --> N[Notifications contract reader]
    Event --> T[Timeline contract reader]
    N --> Job[Notification job]
    T --> View[Activity entry]
```

*Figure 12.1. Mapping exposes selected facts. Internal entity fields stay inside Requests, while each consumer interprets the public contract into its own model.*

Avoid serializing an ORM entity directly. A new navigation property could expose private data or create a larger recursive payload. A renamed internal status could change a consumer's interpretation. An explicit contract makes those changes reviewable.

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

Save this listing as contract_lesson.py and run it with Python 3. It models an old consumer deliberately selecting required fields while ignoring new optional ones.

```python
import json

def read_v1(text):
    body = json.loads(text)
    if body.get("contract") != "requests.request-approved" or body.get("version") != 1:
        raise ValueError("unsupported contract")
    payload = body["payload"]
    revision = payload["revision"]
    if type(revision) is not int or revision < 1:
        raise ValueError("invalid revision")
    return payload["requestId"], revision, payload["decisionId"]

base = {
    "contract": "requests.request-approved",
    "version": 1,
    "payload": {"requestId": "R42", "revision": 2, "decisionId": "D4"}
}
before = read_v1(json.dumps(base))
base["payload"]["decisionReason"] = "Within current catalogue terms"
assert read_v1(json.dumps(base)) == before
base["payload"]["revision"] = "2"
try:
    read_v1(json.dumps(base))
except ValueError:
    print("additive field accepted; changed revision type rejected")
else:
    raise AssertionError("old reader accepted a changed revision contract")
```

The strict integer check rejects Boolean values too, which Python otherwise treats as integer subclasses. This small detail illustrates why readers should validate domain constraints deliberately. The lesson isolates compatibility. A full consumer also verifies envelope integrity, required identifiers, time representation and trusted tenant context.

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

## Keep serialization and routing explicit in Sinew

The upstream sample uses a Message declaration with a stable wire name and version on an IIntegrationEvent type. Its JSON context declares the serialized payload. These are distinct from routing, which selects a queue or event destination.

Use the pinned sample as API reference when implementing ServiceMind. Register the contract and serializer metadata alongside its destination. A renamed C# class can retain its wire identity, but consumers still need the documented shape and semantics. [Pinned producer contract](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/samples/OutboxShop/Orders.cs)

A missing contract registration should fail before accepted business work is acknowledged if staging is part of that transaction. Treat such failure as a composition defect rather than silently discarding the outgoing fact.

## Review retention and privacy

A subscriber may retain a payload much longer than the producer's web response. Include only facts needed for its purpose. Credentials, prompts and private notes rarely belong in a general approval event. A consumer needing additional details can use a permitted query, accepting that query's availability and current-data semantics.

Decide how long rejected messages and inbox entries remain available. Retention must cover the recovery and replay windows the team promises. A schema change introduced after all useful rejection evidence has expired can leave operators unable to explain a missing projection.

## Distinguish event time from receipt time

A message can arrive long after the decision it describes. Keep the producer's decision time as part of the business fact and the consumer's receipt time as operational evidence. Substituting the current clock when rebuilding an old activity would make historical approval appear to have happened today.

Clock values across machines can differ, so time alone is a weak ordering token. A producer-owned revision or sequence can establish a stronger relation for one case. That sequence still needs a defined meaning. It might order all case changes, only accepted revisions or only published integration facts.

A consumer cannot infer a missing event from an undocumented gap. If sequence 4 and 6 are consecutive approval decisions while 5 was a private internal change, waiting forever for 5 would strand the projection. Specify what the counter orders and whether consumers can see every member of that sequence.

## Make unknown contracts an observable failure

An older consumer may receive a contract version it does not support after an upgrade. It should classify the failure, retain sufficient safe context and avoid creating a partial business effect. Repeatedly parsing the same incompatible bytes under a transient retry policy only delays diagnosis.

An explicit compatibility adapter can translate a known old contract into the consumer's current internal representation. It must preserve the old fact's meaning. Filling a new mandatory field with a guessed value changes that meaning and should be treated as a business decision, not silent deserialization convenience.

For ServiceMind, an older approval fact might lack a later optional display reason. Defaulting the display to an empty explanation is reasonable. It might also lack a newly required evidence reference for a privileged operation. That cannot automatically establish that the old decision satisfied the new policy. The execution boundary must apply the documented grandfathering or renewal rule.

## Build a contract fixture set

Keep synthetic baseline, additive, malformed, unsupported-version and privacy fixtures with the implementation when the milestone adds it. Each fixture should identify the expected reader result and whether any durable effect may be committed.

Include an event with the correct shape but an impossible revision or missing decision identity. Include the same envelope identity with a different payload. Include a valid event from an unaccepted producer context. These cases exercise distinct boundaries that a JSON schema alone cannot establish.

A useful contract review asks both “can this reader parse the message?” and “what will it believe after parsing?” The second question catches semantic changes that survive every type check.

## Exercise and worked reasoning

Finance wants the approved resource cost in RequestApproved. Is cost a display estimate or the binding amount Priya accepted? If it is binding, the approved revision must identify its currency and pricing context. Publishing a new estimate later under the same decision identity would change the fact.

Write examples for an older consumer, an omitted cost, a different currency and a late replay. State whether each is accepted, defaulted or rejected. A useful contract review makes those answers explicit before the DTO is committed.

[Book contents](../CONTENTS.md) · [Previous chapter](11-thinking-in-commands-queries-and-events.md) · [Next chapter](13-moving-from-synchronous-calls-to-asynchronous-messaging.md)
