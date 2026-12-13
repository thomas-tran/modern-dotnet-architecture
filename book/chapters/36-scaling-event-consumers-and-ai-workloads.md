# Chapter 36. Scaling event consumers and AI workloads

**Concurrency** allows multiple operations to overlap. **Parallelism** executes work simultaneously when resources permit. **Competing consumers** share deliveries for one logical recipient. **Independent subscribers** each process their own copy of an event. **Backpressure** limits new work when downstream capacity is constrained.

Scaling increases capacity only where independent work and sufficient downstream resources exist. ServiceMind must preserve deduplication, state guards and provider limits while adding workers. This chapter designs the scaling experiment rather than claiming a measured capacity.

## Identify the logical recipient

Two Fulfilment replicas reading the same queue share allocation work. Two Notifications replicas share notification work. Timeline needs a separate subscription because it must observe approvals independently.

Their inbox scope follows the logical consumer, not the process instance. Giving every replica a new consumer name can make a repeated delivery look like unhandled work and create unintended effects.

```mermaid
flowchart TB
    Q[Fulfilment queue] --> F1[Fulfilment replica 1]
    Q --> F2[Fulfilment replica 2]
    F1 --> Store[Shared Fulfilment inbox and operations]
    F2 --> Store
    X[Approval destination] --> N[Notifications subscription]
    X --> T[Timeline subscription]
```

*Figure 36.1. Replicas cooperate within one recipient. Independent subscribers retain their own delivery and inbox scopes.*

## Define the ordering requirement

An application may require order per case while allowing unrelated cases to proceed. Global ordering can let one slow key block every other request. Per-key delivery can reduce that coupling when the chosen transport supports the required semantics.

Ordering does not eliminate stale facts or retries. External provider replies can arrive late. Guard state by case revision and operation identity even if normal broker delivery is ordered.

The pinned RabbitMQ and Service Bus adapters expose different ordering mechanisms and tested scopes. Verify the actual transport configuration before relying on it. [RabbitMQ transport](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/docs/guide/transports/rabbitmq.md) · [Service Bus transport](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/docs/guide/transports/azure-service-bus.md)

## Locate saturation before adding replicas

Database connections, row locks, provider quotas, CPU and model memory can each become the limiting stage. Adding workers may increase contention or retries without improving useful completion.

Observe wait time and oldest pending age per stage. A low average CPU across hosts does not prove the database or one hot request key has spare capacity.

For local inference, model memory and runner concurrency deserve a separate limit from lightweight message handling. Sharing one thread or connection pool policy across those workloads can make both less predictable.

## Walk a controlled scaling comparison

```mermaid
sequenceDiagram
    participant H as Workload harness
    participant Q as Queue
    participant W as Worker replicas
    participant D as Database
    H->>Q: Same seeded operations
    Q->>W: Distribute deliveries
    W->>D: Commit guarded local effects
    H->>H: Record throughput, pending age and duplicates
    H->>W: Change only replica or concurrency limit
    H->>Q: Repeat equivalent workload
```

*Figure 36.2. One configuration change is compared against the same business work. Correctness remains part of the result.*

1. **Establish one-worker behaviour.** Reconcile intended operations and outcomes.
2. **Set resource limits.** Record connection pools, CPU/memory and provider concurrency.
3. **Add another replica.** Preserve logical consumer identity and inbox scope.
4. **Introduce a hot key.** Stall one case while unrelated keys continue.
5. **Force redelivery and reordering.** Require one intended effect and no invalid transition.
6. **Observe the bottleneck.** Compare useful throughput, age, lock waits and failure rate.
7. **Stop when capacity stops improving.** Diagnose the saturated stage before adding more replicas.

The same procedure can compare 1, 2 and 4 workers without presenting those counts as universally suitable settings.

## Scale the relay consciously

The relay's claim and lease mechanism prevents two active publishers from owning the same row indefinitely, but a crash after send can still cause another delivery. Fencing protects stale state updates; it cannot erase a message already accepted by a broker.

Scaling relays therefore still relies on consumer idempotency and stable message identity. Observe claim contention and oldest pending age rather than assuming more publishers always help.

Keep relay wake-up separate from consumer queue scaling. An empty queue can coexist with unsent outbox work.

## Decide how AI work affects the queue

Long inference tasks can hold capacity needed for quick status work. Use separate logical destinations or hosts when justified by resources and service objectives. Bound requests to the runner and record queue wait separately from generation.

A timeout can lead to repeated inference cost even if no suggestion is accepted. Preserve input version and attempt identity, and suppress stale results after edits. Faster generation of obsolete suggestions does not improve onboarding throughput.

## Set backpressure before overload

A consumer can accept more concurrent deliveries than the database or provider can sustain. Bound in-flight work and align it with connection pools, provider quotas and memory.

A queue is useful for absorbing a burst, but an indefinitely growing backlog indicates an arrival/completion imbalance. Report the oldest age as well as depth because a small number of long-stalled jobs can be significant.

For inference, reject or defer work according to a clear overload policy instead of launching unlimited model requests. Preserve the original case so a later retry or manual path can recover.

## Interpret a failed scale-out

Suppose two workers double database lock waits while useful completion stays flat. The bottleneck may be a shared hot row, a global claim lock or a downstream serial limit. Adding another replica is unlikely to remove it.

Use the evidence to redesign the contested ownership or query where appropriate. Preserve the invariant: avoiding contention by skipping a guarded transition would trade correctness for an attractive throughput figure.

Then repeat the same workload and failure drill. A successful scaling change improves the relevant outcome while retaining one intended effect and valid case transitions.

## Exercise and worked reasoning

One request receives cancellation and two late provider outcomes while a thousand unrelated cases arrive. Compare a single global lock with per-key processing plus state guards. Explain which cases can proceed and which evidence proves the cancelled operation never becomes ready.

Then double inference concurrency while memory is nearly exhausted. Predict possible effects on throughput, tail latency and failures, and measure rather than assuming linear improvement. A scaling decision should state the bottleneck it addresses and the new limit it creates.

[Book contents](../CONTENTS.md) · [Previous chapter](35-measuring-application-and-workflow-performance.md) · [Next chapter](37-evolving-the-modular-monolith.md)
