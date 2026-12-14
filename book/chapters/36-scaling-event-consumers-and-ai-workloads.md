# Chapter 36. Scaling event consumers and AI workloads

Alex adds a second Fulfilment replica after the outage in Chapter 35. The broker queue shrinks, but Maya's database still takes just as long to arrive. Waiting has moved into the provider-job table. The provider allows forty operations per second across the account, and new work is still arriving at forty per second.

There is no spare capacity to clear the backlog. Two workers each configured for forty operations per second do not increase the provider's allowance. They can instead produce refusals, retries and more waiting.

This chapter follows that bottleneck through worker admission, ordering and local inference. Its calculations are illustrative. The experiment at the end specifies the evidence needed before choosing a production setting.

## Distinguish the work that can scale

**Concurrency** is the number of operations allowed to overlap. **Parallelism** is simultaneous execution using separate processing resources. **Throughput** is completed work per unit of time. Increasing concurrency can improve throughput while a dependency has spare capacity. Once that dependency is saturated, additional overlap can increase waiting and memory without increasing useful completion.

A **competing consumer** is one of several workers receiving work for the same logical recipient. Fulfilment replicas share allocation instructions. An **independent subscriber** receives its own copy of a fact. Notifications and Timeline each need their own delivery of Priya’s approval event (E9), regardless of how many workers either module runs.

```mermaid
flowchart TB
    accTitle: Figure 36.1
    accDescr: Two Fulfilment replicas compete for one queue and share an inbox and operation store. Both consume the same provider account capacity. Approval events still reach Notifications and Timeline independently.
    Q[Fulfilment queue] --> F1[Replica one]
    Q --> F2[Replica two]
    F1 --> S[(Shared inbox and operation records)]
    F2 --> S
    F1 --> P[Provider account quota]
    F2 --> P
    A[Approval topic] --> N[Notifications subscription]
    A --> T[Timeline subscription]
```

*Figure 36.1. Replicas share work within one logical recipient. Separate subscribers retain independent delivery, while all Fulfilment replicas remain subject to the same provider quota.*

Keep the inbox identity Fulfilment across replicas. A process identifier can describe which instance handled a delivery, but it must not create a new deduplication scope. Otherwise a delivery repeated on replica two may appear new even though replica one already committed O7.

The same rule applies to provider operations. The retry remains an attempt at O7. Starting another replica must not turn that retry into a fresh allocation intention.

## Calculate the capacity that can drain a backlog

Chapter 35's model accumulated 2,400 operations during a sixty-second outage at forty arrivals per second. At sixty completions per second after recovery, twenty per second remain available for draining. The ideal drain time is 120 seconds.

Change the available completion rate to forty. New arrivals consume the whole capacity, so the backlog stays at 2,400. Reduce arrivals to thirty while retaining forty completions per second and the ideal drain time becomes 240 seconds.

These calculations assume steady rates, no retries and equally sized operations. Use them to expose an impossible expectation before running a test. Real drain time also depends on the distribution of provider delays, database contention and failures.

Measure completed resource outcomes as well as queue settlement. A consumer may settle a delivery after saving a durable job. That is correct when the job remains discoverable, but it means broker depth no longer measures all outstanding allocations. Keep oldest pending age for the outbox, consumer jobs and provider reconciliation separately.

## Bound admission at the constrained resource

**Backpressure** limits admission when a downstream stage cannot safely accept more work. A bounded queue or concurrency limit gives waiting a defined place and prevents unbounded resource consumption.

The provider may impose an operation rate, a concurrent-call limit, or both. A rate limit controls starts per interval. A concurrency limit controls calls still in progress. Ten slow calls can exhaust a concurrency allowance even when the start rate is low.

A process-local limiter coordinates one process. If two replicas each use the account's full allowance, the combined starts can exceed it. Choose an admission mechanism whose scope matches the quota. A shared coordinator, a conservative partition of a fixed allowance, or a dedicated provider dispatcher can serve different workloads. Each needs failure and ownership rules.

Transport **prefetch** receives deliveries ahead of available handlers. It can reduce receive latency but also retains work inside a busy client. Large prefetch cannot repair provider saturation. It can make redistribution slower and consume message-lock time before useful processing begins.

Start with bounded handler concurrency and prefetch, then inspect the chosen Sinew transport's actual controls. The pinned adapters have different settlement and ordering behaviours. Do not assume that an option name carries identical guarantees across RabbitMQ and Service Bus. [RabbitMQ adapter](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/docs/guide/transports/rabbitmq.md) · [Service Bus adapter](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/docs/guide/transports/azure-service-bus.md)

## Preserve order where the business needs it

**Per-key ordering** serialises related work while allowing other keys to proceed. A case identifier is one possible key. A single global lock would instead let a slow operation for R42 delay unrelated onboarding.

Give R42 its own ordered queue and follow two inputs. The provider is preparing a success reply while Maya cancels through the web host. The queue can preserve the order of the messages it observes. It cannot force the provider reply to arrive before the web transaction commits. When the reply finally arrives, check the current state, record the reference and follow the cancellation branch. Meanwhile a different employee’s allocation can proceed under its own key.

Transport features also differ in scope. RabbitMQ's single-active-consumer configuration concerns a queue. Service Bus sessions can group related deliveries under a session identifier when the client and receiver are configured accordingly. Neither establishes that every path changing the same case has joined one global ordering mechanism.

Test one slow case alongside many independent cases. Require unrelated work to progress within the declared objective. Then deliver a late success for the cancelled operation and require the original cleanup obligation to survive. A throughput improvement that revives a cancelled case fails the experiment.

## Separate inference admission from fulfilment

The local model introduces a different bottleneck. Loading weights consumes memory even when no request is generating text. Concurrent inference also needs runtime working memory. Those demands depend on model, quantisation, context and runner settings.

Give analysis its own bounded admission policy. Lightweight status reads should not wait behind an unlimited number of generations. If the runner is full, keep a visible analysis-pending state or offer the manual terms path introduced earlier. Do not quietly replace a failed interpretation with accepted terms.

Preserve the input revision and analysis attempt. A result produced for an old request can be obsolete even if generation succeeds. Rejecting that result prevents a business error, but its compute cost remains part of the capacity result.

Evaluate accepted interpretations, clarification and invalid-output rates alongside generation latency. Doubling token throughput while increasing incorrect terms does not establish a useful improvement.

## Implement one controlled scaling experiment

Use the provider simulator and a fixed set of intended operations when the durable host is available. Keep this as a test specification while working only with the printed local lessons.

```mermaid
sequenceDiagram
    accTitle: Figure 36.2
    accDescr: Submit fixed independent operations plus a busy case. Each worker requests admission for its original operation and records provider results including cleanup. Change one replica or concurrency setting and compare reconciled outcomes under the same admission rule.
    participant H as Experiment harness
    participant W as Fulfilment replicas
    participant G as Shared admission boundary
    participant P as Provider simulator
    participant L as Outcome ledger
    H->>W: Fixed independent operations plus one hot case
    W->>G: Request permission for original operation
    G->>P: Start within account allowance
    P-->>W: Outcome or controlled delay
    W->>L: Retain outcome and any cleanup
    H->>H: Change one concurrency or replica setting
    H->>L: Compare useful completions and identities
```

*Figure 36.2. A scaling result includes both admitted work and reconciled outcomes. The shared quota and business guards remain in the path for every configuration.*

1. **Record the control configuration.** Include replicas, handler concurrency, prefetch, connection pools, provider rate and model settings.
2. **Run fixed independent work.** Save accepted operation identities and an uninterrupted baseline.
3. **Introduce the limiting rate.** Hold the simulator at forty completions per second while arrivals remain forty. Observe the predicted lack of drain.
4. **Change one variable.** Add a worker without changing the provider allowance. Compare starts, refusals, pending age and useful completion.
5. **Test a hot case.** Delay R42, cancel it and deliver its late result while unrelated operations continue.
6. **Release capacity deliberately.** Reduce arrival rate or increase a justified downstream allowance. Measure the resulting drain.
7. **Reconcile every operation.** Account for completed, blocked, uncertain and cancelled work, plus outstanding releases.
8. **Repeat inference separately.** Change one runner-admission setting with the same labelled inputs and resource limits.

Retain an improvement only when its stated benefit appears without violating the identity ledger or business guards. Stop adding replicas when the limiting stage cannot do more work.

### Exercise the decision

One Fulfilment replica and the web host compete for memory with local inference. The provider quota is unchanged. Would another Fulfilment replica help?

First separate the hypotheses. Is memory pressure delaying the web path, or is the provider limiting completion? A separate inference host may protect request latency without increasing allocation throughput. A provider quota change may improve completion without fixing memory pressure. These require different measurements and different changes.

If a second worker moves waiting jobs from the broker into the provider table, splitting Fulfilment into another service would move the same wait again. If inference bursts exhaust the web host’s memory, moving the model process could protect intake immediately. Chapter 37 uses those two findings to choose the smallest change that addresses each pressure.

[Book contents](../CONTENTS.md) · [Previous chapter](35-measuring-application-and-workflow-performance.md) · [Next chapter](37-evolving-the-modular-monolith.md)
