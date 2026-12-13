# Chapter 31. Inject failure under load

**Manuscript draft · Proposed design and exercise**

At steady load, the team stops the broker for one minute. The HTTP API still accepts approvals. When the broker returns, retries collide with fresh traffic. Recovery time includes draining the accumulated work and confirming that no operation was stranded.

## The design

Test a clearly defined outage under a repeatable workload and record each phase. In a storage-backed architecture, outbox age may climb while published queue depth stays low. After restoration, publication, delivery, database writes and external limits decide how fast the system can catch up. Plot stage boundaries and inspect state as well as speed.

Use a disposable environment and safe simulations. An outage exercise should have a clear stop condition and recovery path. Validate the recovery drill on a small data set before increasing the load.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Load generator
    participant B as Requests
    participant C as Outbox
    participant D as Broker
    participant E as Worker
    participant F as Evidence store
    A->>B: Maintain fixed intake
    B->>C: Commit approved tasks
    C->>D: Send blocked during interruption
    D-->>C: Broker restored
    C->>D: Drain pending messages
    D->>E: Deliver backlog and new traffic
    E->>F: Record results, duplicates and pending operations
```

*Figure 31.1. The interruption creates work owed in the outbox. Recovery finishes when the measured work drains and the business records reconcile.*

## Walk through the steps

1. **Record steady state.** Run the same workload until queue age and throughput are stable. Capture baseline latencies, resources and case counts.

2. **Create one interruption.** Suspend broker access for the planned interval. Continue the scheduled intake. Record exact times and check the HTTP and outbox behaviours.

3. **Restore and observe.** Measure time to first recovered delivery and time to the agreed backlog threshold. Verify retry behaviour remains bounded.

4. **Prove correctness.** Reconcile intended operation IDs against results. Investigate missing or extra effects. If the workload continues, compare completion rates until the drain is clearly finished.

5. **Publish the timeline.** Report the injection method, configuration, resource limits and recovery checkpoints. Show user-visible symptoms and how an operator diagnoses them.

### Estimate what the drill needs to reveal

If intake continues at 40 operations per second during a one-minute interruption, about 2,400 operations are newly pending in this illustrative model. If the recovered system can complete 60 per second while intake remains 40, the backlog drops at about 20 per second after transient effects settle. That suggests a two-minute drain under simplified assumptions. The experiment measures the real curve. Startup, retries, queue constraints and provider saturation can change it. Reconcile operation IDs at the end so fast drain cannot hide unfinished work.

## Exercise and expected evidence

Repeat the 60-second broker interruption twice at the same load. Deploy no changes between runs. Compare pending age, count of unresolved operations, recovery throughput and eventual effects. Follow with one provider-timeout exercise to show why restoring the broker alone cannot settle every pending job.

## Trade-offs and limits

Recovery at a given load does not prove recovery during a larger burst or a different failure. Keep fault classes separate. Be explicit when a quarantine, expired lease or incomplete operation requires manual action.

## Carry the decision forward

Chapter 32 turns this evidence into an operating decision readers can revisit.

[Previous chapter](30-cost-of-ai-assistance.md) · [Book contents](../CONTENTS.md) · [Next chapter](32-capacity-decision.md)
