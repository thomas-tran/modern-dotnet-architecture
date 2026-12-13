# Chapter 15. Idempotency, inboxes and duplicate delivery

**Manuscript draft · Proposed design and exercise**

Fulfilment receives M9, adds a pending database job and commits. The connection drops before the broker records its acknowledgement. When M9 arrives again, another worker sees a valid delivery. It needs durable evidence that the local job already exists.

## The design

Use a **client receipt** to recognise a repeated intended HTTP request, an **inbox record** to recognise the same message at a consumer and an **operation ID** to identify one intended external effect. A single request can generate multiple commands, and one message can be delivered more than once. These identifiers cannot replace one another.

Sinew's inbox story depends on joining the business effect to the same transaction. The consumer should add its pending job before completing the broker delivery. Processing the job and calling a provider are subsequent steps with a different transaction boundary.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Client
    participant B as Requests API
    participant C as Broker
    participant D as Consumer store
    participant E as Provider worker
    A->>B: Approve with retry key K5
    B-->>A: Return decision for R42
    C->>D: Deliver M9
    D->>D: Commit inbox entry and queued job O7
    C->>D: Redeliver M9 after lost acknowledgement
    D-->>C: Already handled
    E->>D: Claim job O7
    E->>E: Apply provider operation key O7
```

*Figure 15.1. Client repeats and broker redeliveries have separate records. O7 follows the external action across attempts.*

## Walk through the steps

1. **Handle the HTTP repeat.** Scope K5 to the caller, tenant and operation. Reject the same key with a different body. Recheck access before returning a saved response. Specify the receipt retention window.

2. **Handle the delivery repeat.** Check or claim the consumer inbox record and persist the job in the same store transaction. Deliveries to another independent consumer have a different consumer scope.

3. **Acknowledge after commit.** Only complete delivery after the transaction has succeeded. If it fails, let a retry attempt the whole local transaction again.

4. **Cross the provider boundary.** Make the external call outside the local transaction. Send O7 as the provider operation key if supported. After a timeout, look up or reconcile the effect before repeating it.

5. **Inspect the retained evidence.** Compare request receipt, inbox entry and provider record. Record which retention period and retry window each one protects.

### A timeline with three repeats

At 10:01 the API saves K5 and publishes work later. The browser loses its response and retries K5. The API returns the original authorized decision. At 10:02 the worker records M9 and O7 together. The broker repeats M9 after a lost acknowledgement. The inbox prevents adding a second local job. At 10:03 the provider accepts O7 but its reply never arrives. The worker consults the provider with O7 before attempting another call. Each repeat has a different witness. A successful lookup at one boundary says nothing about the result at the next.

## Exercise and expected evidence

Test lost HTTP response, lost broker acknowledgement, and lost provider response independently. For the first two, inspect committed rows. For the last, configure a simulator that succeeds before timing out and supports lookup by operation ID. Add a provider fixture without lookup and require manual reconciliation when the effect is uncertain.

## Trade-offs and limits

An inbox cannot roll back a provider call or ensure single external billing. Even provider deduplication has scope and retention limits. Long-lived uncertainty needs an operator view. An unrelated semantic duplicate with a new message ID can still require a business constraint.

## Carry the decision forward

Chapter 17 considers a fresh successful reply that arrives after the operation has been cancelled.

[Book contents](../CONTENTS.md) · [Previous · 14. Reliable messaging with the transactional outbox](14-reliable-messaging-with-the-transactional-outbox.md) · [Next · 16. Eventual consistency and distributed workflows](../CONTENTS.md)
