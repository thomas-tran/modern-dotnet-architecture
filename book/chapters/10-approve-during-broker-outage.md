# Chapter 10. Approve while the broker is down

**Manuscript draft · Proposed design and exercise**

Priya clicks Approve at 9:12. The database commits. RabbitMQ was stopped a moment earlier. The employee can see an approval, yet nothing reaches Fulfilment. Repeating approval should not be the recovery procedure.

## The design

A database write and a broker send are separate operations. If the app commits and exits before sending, the approved request can remain stranded. If it sends before commit, Fulfilment can act on a decision that rolls back. A transactional outbox adds a pending message row to the same database transaction that records the approval.

A relay later claims and sends committed rows. A lease limits how long a publisher owns a claim. A fencing value lets the store reject writes from a stale owner after a successor takes over. If the broker accepted the message before the old relay crashed, the next send can repeat the same message ID. That is why successful publication and unique consumption must be treated separately.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Manager
    participant B as Requests
    participant C as PostgreSQL
    participant D as Relay
    participant E as RabbitMQ
    A->>B: Approve R42 revision 1
    B->>C: Commit decision and FulfilRequest O7
    C-->>B: Committed
    B-->>A: Approved, waiting for fulfilment
    D->>C: Claim pending row
    D->>E: Send message M9
    E-->>D: Send unavailable
    D->>C: Record pending retry
    D->>E: Retry M9 after broker recovers
    E-->>D: Accepted
    D->>C: Mark sent if claim is still current
```

*Figure 10.1. The successful business commit precedes delivery. The relay can continue after a broker outage without another human decision.*

## Walk through the steps

1. **Prepare the case.** Let R42 reach review. Stop the broker after analysis completes. Keep the database and web path available so the approval attempt isolates the delivery failure.

2. **Commit both writes.** Guard the decision by tenant, revision and state. Stage `FulfilRequest` with Sinew's PostgreSQL transaction integration in that transaction. Return only once the local commit succeeds.

3. **Inspect pending work.** Confirm the decision and command exist. The employee should see an honest pending state. A relay unable to send should expose age and retry evidence without changing approval.

4. **Restore the broker.** Allow the relay to claim or retry the committed row. Follow the stable message ID to Fulfilment. Check its result independently of the pending marker.

5. **Move the crash.** Add a second scenario where the relay stops after send and before marking sent. Confirm a stale owner cannot update the successor's claim and verify that duplicate delivery is tolerated.

### The rows worth inspecting

```text
Request R42     revision 1       approved
Operation O7    destination      Fulfilment
Outbox M9       attempt 0        pending
```

Read those rows in a separate database session after approving with RabbitMQ offline. The pending row is evidence of a local commitment. It gives the relay something it can discover after a restart. If an exception escapes before commit, the approval and M9 must both be absent. If M9 disappears without evidence of a send or an operator action, the design lost work between two durable boundaries. If a relay takes over from another, the store should reject an update using the old fencing value.

## Exercise and expected evidence

Acceptance requires one durable approval during the outage, no provider action while delivery is blocked, and one logical fulfilment operation after recovery. Add a transaction-rollback case. No consumer should see a command from the uncommitted decision. Use the [Sinew outbox example](https://github.com/thomas-tran/sinew/tree/v1.0.0-rc.2/samples/OutboxShop) as upstream reference. The ServiceMind broker exercise is proposed.

## Trade-offs and limits

The outbox protects the relationship between a write and an outgoing record. Eventual delivery still depends on an operating relay, accessible infrastructure and a retry or operator policy. Record the oldest pending age and watch for backlog growth. Keep the web path able to save work through the scenario or document why the deployment couples readiness to the broker.

## Carry the decision forward

Chapter 11 moves to the receiving end, where the same publication can be delivered twice.

[Previous chapter](09-commands-and-facts.md) · [Book contents](../CONTENTS.md) · [Next chapter](11-duplicate-deliveries.md)
