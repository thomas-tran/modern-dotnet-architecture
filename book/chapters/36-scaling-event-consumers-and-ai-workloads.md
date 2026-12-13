# Chapter 36. Scaling event consumers and AI workloads

**Manuscript draft · Proposed design and exercise**

The backlog grows as two workers compete for the same popular catalogue record. Adding a third worker might increase throughput. It might also increase retries and let two state transitions race.

## The design

A competing consumer shares work with other instances of the same logical recipient. Independent event subscribers each have their own view of the stream. Give each an independent inbox scope. If the application requires order, define the key and necessary guarantee. Updates to the same request may need an ordered path or state guards. Unrelated requests can usually proceed in parallel.

Sinew transport capabilities differ. Verify ordering and settlement against the chosen broker configuration. Per-key order does not eliminate replay or late events from an external provider.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Broker
    participant B as Worker A
    participant C as Worker B
    participant D as Store
    participant E as Audit
    A->>B: Deliver command for R42
    A->>C: Deliver command for R43
    B->>D: Claim inbox and write R42 job
    C->>D: Claim inbox and write R43 job
    A->>C: Repeat R42 after uncertain acknowledgement
    C->>D: Observe existing R42 operation
    D-->>E: Count one result for each logical action
```

*Figure 36.1. Work for different request IDs can run concurrently. The inbox and state checks still protect repeated work.*

## Walk through the steps

1. **Identify the invariant.** Decide whether order matters globally, per request or only at a guarded transition. Global ordering can make one stalled key block unrelated cases.

2. **Set a conservative concurrency limit.** Size database pools and downstream provider limits first. Advertise a worker limit the system can sustain. Monitor wait time and lock contention.

3. **Partition where supported.** If per-request delivery order is required, configure and test key routing explicitly. Use monotonic revision or operation guards even when normal deliveries arrive in order.

4. **Run duplicate and reorder cases.** Force a repeat and swap the arrival order of a stale transition. Verify that committed effects satisfy the business rule under both orderings.

5. **Add workers and compare.** Change one concurrency or instance setting. Report throughput, age and contention. Stop scaling at the point where throughput stops improving or correctness costs rise.

### Explain a hot key before tuning it

Suppose one request receives a cancellation and two valid-looking provider replies while unrelated requests arrive normally. If every message uses one global lock, unrelated requests can wait behind that key. If there is no guard, the first worker to run might activate after cancellation. Use a keyed delivery arrangement when the transport supports the needed semantics and keep guarded state transitions for stale replies. Measure progress on unrelated requests with the hot key deliberately stalled. That reveals whether the improvement is concurrency or just increased retries.

## Exercise and expected evidence

Run one, two and four consumers with the same workload. Include a hot request key and traffic on unrelated keys. Require zero unintended duplicate effects and no invalid transitions. Record whether unrelated requests continue when the hot key stalls.

## Trade-offs and limits

Workers compete for database connections and external limits. Horizontal scale is useful when independent work is available. If the bottleneck is one frequently updated record, address contention or ownership first.

## Carry the decision forward

the working note “Measure the cost of AI assistance” accounts for inference as another constrained resource.

[Book contents](../CONTENTS.md) · [Previous · 35. Measuring application and workflow performance](35-measuring-application-and-workflow-performance.md) · [Next · 37. Evolving the modular monolith](../CONTENTS.md)
