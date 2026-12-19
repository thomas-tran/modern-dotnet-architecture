# Chapter 34. Scaling event consumers and AI workloads

Suppose the sixty-second outage modelled in Chapter 33 happens, and Alex adds a second Fulfilment replica. The broker queue shrinks, but Maya's database still takes just as long to arrive. Waiting has moved into the provider-job table. The provider allows forty operations per second across the account, and new work is still arriving at forty per second.

There is no spare capacity to clear the backlog. Two workers each configured for forty operations per second do not increase the provider's allowance. They can instead produce refusals, retries and more waiting. The companion's production plan keeps one Fulfilment worker per ServiceMind database, and this chapter shows why a second would not shorten the drain.

This chapter follows that bottleneck through worker admission, ordering and local inference. Its calculations are illustrative. The experiment at the end specifies the evidence needed before choosing a production setting.

## Distinguish the work that can scale

Concurrency, from Chapter 9, here means the number of operations allowed to overlap. **Parallelism** is simultaneous execution using separate processing resources. Throughput, defined in Chapter 1, is completed work per unit of time. Increasing concurrency can improve throughput while a dependency has spare capacity. Once that dependency is saturated, additional overlap can increase waiting and memory without increasing useful completion.

A **competing consumer** is one of several workers receiving work for the same logical recipient. Fulfilment replicas share allocation instructions. An **independent subscriber** receives its own copy of a fact. Notifications and Timeline each need their own delivery of Priya’s approval event (E9), regardless of how many workers either module runs. Figure 34.1 separates the two.

```mermaid
flowchart TB
    accTitle: Figure 34.1
    accDescr: Two Fulfilment replicas compete for one queue and share an inbox and operation store. Both consume the same provider account capacity. Approval events still reach Notifications and Timeline independently.
    Q[Fulfilment queue] --> F1[Replica one]
    Q --> F2[Replica two]
    F1 --> S[(Shared inbox and operation records)]
    F2 --> S
    F1 --> P[Provider account quota]
    F2 --> P
    A[Approval topic] --> N[Notifications subscription]
    A --> T[Timeline subscription]
    class Q,A,N,T messaging
    class S store
    class P external
```

*Figure 34.1. Replicas share work within one logical recipient. Separate subscribers retain independent delivery, while all Fulfilment replicas remain subject to the same provider quota.*

Keep the inbox identity Fulfilment across replicas. A process identifier can describe which instance handled a delivery, but it must not create a new deduplication scope. Otherwise a repeated delivery of M9 on replica two may appear new even though replica one already committed its handling and started O7.

The same rule applies to provider operations. The retry remains an attempt at O7. Starting another replica must not turn that retry into a fresh allocation intention.

## Calculate the capacity that can drain a backlog

Chapter 33's model accumulated 2,400 operations during a sixty-second outage at forty arrivals per second. At sixty completions per second after recovery, twenty per second remain available for draining. The ideal drain time is 120 seconds.

Change the available completion rate to forty. New arrivals consume the whole capacity, so the backlog stays at 2,400. Keep the 2,400 already pending, reduce arrivals to thirty and retain forty completions per second: the ideal drain time becomes 240 seconds. The listing later in this chapter checks that case with the 2,400 pending allocations held fixed.

These calculations assume steady rates, no retries and equally sized operations. Use them to expose an impossible expectation before running a test. Real drain time also depends on the distribution of provider delays, database contention and failures.

Measure completed resource outcomes as well as queue settlement. A consumer may settle a delivery after saving a durable job. That is correct when the job remains discoverable, but it means broker depth no longer measures all outstanding allocations. Keep oldest pending age for the outbox, consumer jobs and provider reconciliation separately.

## Bound admission at the constrained resource

**Backpressure** limits admission when a downstream stage cannot safely accept more work. A bounded queue or concurrency limit gives waiting a defined place and prevents unbounded resource consumption.

The provider may impose an operation rate, a concurrent-call limit, or both. A rate limit controls starts per interval. A concurrency limit controls calls still in progress. Ten slow calls can exhaust a concurrency allowance even when the start rate is low.

A process-local limiter coordinates one process. If two replicas each use the account's full allowance, the combined starts can exceed it. Choose an admission mechanism whose scope matches the quota. A shared coordinator, a conservative partition of a fixed allowance, or a dedicated provider dispatcher can serve different workloads. Each needs failure and ownership rules.

Transport **prefetch** receives deliveries ahead of available handlers. It can reduce receive latency but also retains work inside a busy client. Large prefetch cannot repair provider saturation. It can make redistribution slower and consume message-lock time before useful processing begins.

Start with bounded handler concurrency and prefetch, then inspect the chosen Sinew transport's actual controls. In Sinew 1.0.0, RabbitMQ's prefetch equals `MaxInFlight`, and Service Bus `PrefetchCount` defaults to 0, so `MaxInFlight` is the setting to bound first. The pinned adapters have different settlement and ordering behaviours. Do not assume that an option name carries identical guarantees across RabbitMQ and Service Bus. [RabbitMQ adapter](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/transports/rabbitmq.md) · [Service Bus adapter](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/transports/azure-service-bus.md)

**Alternatives.** Azure Container Apps scales replicas through KEDA rules. A custom rule such as the Service Bus scaler sets the desired replica count to the queue length divided by a `messageCount` target, up to `maxReplicas`. It measures waiting work, not provider capacity, so under this chapter's quota it would add replicas that only wait. Use it where the downstream stage has spare capacity, with `maxReplicas` times each replica's allowance kept within the shared quota. `System.Threading.RateLimiting` provides token bucket, fixed window, sliding window and concurrency limiters. Sinew 1.0.0 has no consumer-side rate limiter, so a limiter around the provider call is a reasonable addition. Its counters live in each process, so give each replica a share of the account's allowance. [Set scaling rules in Azure Container Apps](https://learn.microsoft.com/azure/container-apps/scale-app) · [Rate limiting with multiple app instances](https://learn.microsoft.com/aspnet/core/performance/rate-limit#rate-limiting-with-multiple-app-instances)

## Preserve order where the business needs it

**Per-key ordering** serialises related work while allowing other keys to proceed. A case identifier is one possible key. A single global lock would instead let a slow operation for R42 delay unrelated onboarding.

Route R42's deliveries through one ordered lane, such as a Service Bus session keyed by the case, and follow two inputs. The provider is preparing a success reply while Maya cancels through the web host. The lane can preserve the order of the messages it observes. It cannot force the provider reply to arrive before the web transaction commits. When the reply finally arrives, check the current state, record the reference and follow the cancellation branch. Meanwhile a different employee’s allocation can proceed under its own key.

Transport features also differ in scope. In the pinned Sinew adapters, an ordered RabbitMQ queue has one active consumer and handles one message at a time, so every case waits behind the slowest one unless you split queues by key. A Service Bus destination mapped with `requiresSession` orders each key, while other keys run in parallel up to `MaxInFlight`. Neither establishes that every path changing the same case has joined one global ordering mechanism.

Test one slow case alongside many independent cases. Require unrelated work to progress within the declared objective. Then deliver a late success for the cancelled operation and require the original cleanup obligation to survive. A throughput improvement that revives a cancelled case fails the experiment.

## Check a replica setting before changing it

Before Alex changes a replica count, the capacity, quota and ordering rules can be checked together. Save the complete listing as ConsumerScaling.cs outside another project. With .NET 10, run `dotnet run --file ConsumerScaling.cs`.

Each case is a replica setting: how many Fulfilment replicas run, how many provider starts each may make per second, the arrival rate, and whether deliveries for one case reach one handler at a time, on any replica. The backlog is the 2,400 pending allocations from Chapter 33. The model counts each start as a completion within the same second; slow provider calls break that assumption, as the concurrency limit above explains.

```csharp
// May Fulfilment run this replica setting against the provider account's quota?
const int AccountLimit = 40; // provider starts per second, across the whole account
const int Backlog = 2400;    // pending allocations after Chapter 33's outage

var cases = new (string Name, ReplicaSetting Setting, string Expected)[]
{
    ("one replica, arrivals 30/s", new(1, 40, 30, OrderedByCase: true), "drains in 240 s"),
    ("two replicas at 40/s each", new(2, 40, 30, true),
        "refused: 80 starts/s exceeds the account's 40"),
    ("two replicas sharing 40/s", new(2, 20, 30, true), "drains in 240 s"),
    ("two replicas, arrivals 40/s", new(2, 20, 40, true),
        "refused: no spare capacity, 2400 stay pending"),
    ("two replicas, no per-case order", new(2, 20, 30, false),
        "refused: R42's deliveries could overtake each other"),
};

foreach (var (name, setting, expected) in cases)
{
    var actual = Capacity.Check(setting, AccountLimit, Backlog);
    Console.WriteLine($"{name} -> {actual}");
    if (actual != expected)
        throw new InvalidOperationException(name);
}

record ReplicaSetting(int Replicas, int StartsPerReplica, int Arrivals, bool OrderedByCase);

static class Capacity
{
    public static string Check(ReplicaSetting setting, int accountLimit, int backlog)
    {
        var starts = setting.Replicas * setting.StartsPerReplica;
        if (starts > accountLimit)
            return $"refused: {starts} starts/s exceeds the account's {accountLimit}";
        if (!setting.OrderedByCase)
            return "refused: R42's deliveries could overtake each other";
        var spare = starts - setting.Arrivals;
        if (spare <= 0)
            return $"refused: no spare capacity, {backlog} stay pending";
        return $"drains in {(backlog + spare - 1) / spare} s";
    }
}
```

Two replicas sharing the allowance drain in the same 240 seconds as one replica. The second replica may help availability, but it cannot shorten the drain while the provider remains the limit. Refusing the other settings here costs less than discovering them as provider refusals during recovery.

## Separate inference admission from fulfilment

The local model introduces a different bottleneck. Loading weights consumes memory even when no request is generating text. Concurrent inference also needs runtime working memory. Those demands depend on model, quantisation, context and runner settings.

Work out the admission limit from memory, as the provider limit was worked out from its quota. Suppose the runner has 16 GB for the model, the weights take 6 GB and one generation at the chosen context needs about 2 GB of working memory. The remaining 10 GB holds five generations, so the runner admits five and the rest wait in a visible state. These figures illustrate the method; measure the real ones for the chosen model and runner before setting the limit.

Give analysis its own bounded admission policy. Lightweight status reads should not wait behind an unlimited number of generations. If the runner is full, keep a visible analysis-pending state or offer the explicit fields or manual triage from Chapter 16. Do not quietly replace a failed interpretation with accepted terms.

Preserve the input version and analysis attempt. A result produced for an old request can be obsolete even if generation succeeds. Rejecting that result prevents a business error, but its compute cost remains part of the capacity result.

Evaluate accepted interpretations, clarification and invalid-output rates alongside generation latency. Doubling token throughput while increasing incorrect terms does not establish a useful improvement.

## Specify one controlled scaling experiment

This is a design walkthrough. The companion's local web and worker hosts run one Fulfilment worker against a provider simulator. No multi-replica harness exists, so use these steps as a test specification. Figure 34.2 shows the experiment's path.

```mermaid
sequenceDiagram
    accTitle: Figure 34.2
    accDescr: Submit fixed independent operations plus a hot case. Each worker requests admission for its original operation and records provider results including cleanup. Change one replica or concurrency setting and compare reconciled outcomes under the same admission rule.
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

*Figure 34.2. A scaling result includes both admitted work and reconciled outcomes. The shared quota and business guards remain in the path for every configuration.*

1. **Record the control configuration.** Include replicas, handler concurrency, prefetch, connection pools, provider rate and model settings.
2. **Run fixed independent work.** Save accepted operation identities and an uninterrupted baseline.
3. **Introduce the limiting rate.** Hold the simulator at forty completions per second while arrivals remain forty. Observe the predicted lack of drain.
4. **Change one variable.** Add a worker without changing the provider allowance. Compare starts, refusals, pending age and useful completion.
5. **Test a hot case.** A hot case is one case receiving many related deliveries while it is slow. Delay R42, cancel it and deliver its late result while unrelated operations continue.
6. **Release capacity deliberately.** Reduce arrival rate or increase a justified downstream allowance. Measure the resulting drain.
7. **Reconcile every operation.** Account for completed, blocked, uncertain and cancelled work, plus outstanding releases.
8. **Repeat inference separately.** Change one runner-admission setting with the same labelled inputs and resource limits.

Retain an improvement only when its stated benefit appears without violating the identity ledger or business guards. Stop adding replicas when the limiting stage cannot do more work.

### Exercise the decision

One Fulfilment replica and the web host compete for memory with local inference. The provider quota is unchanged. Would another Fulfilment replica help?

First separate the hypotheses. Is memory pressure delaying the web path, or is the provider limiting completion? A separate inference host may protect request latency without increasing allocation throughput. A provider quota change may improve completion without fixing memory pressure. These require different measurements and different changes.

## Run, expect, break

**Run.** Save the listing from "Check a replica setting before changing it" as ConsumerScaling.cs in an empty folder outside another project, then run it from that folder.

```powershell
dotnet run --file ConsumerScaling.cs
```

**Expect.** Five lines, one per replica setting. The first three show that sharing the quota between two replicas leaves the drain unchanged, while giving each replica the full allowance is refused. The last two refuse a setting with no spare capacity and one without per-case order:

```text
one replica, arrivals 30/s -> drains in 240 s
two replicas at 40/s each -> refused: 80 starts/s exceeds the account's 40
two replicas sharing 40/s -> drains in 240 s
two replicas, arrivals 40/s -> refused: no spare capacity, 2400 stay pending
two replicas, no per-case order -> refused: R42's deliveries could overtake each other
```

**Break.** In `Capacity.Check`, delete the two lines that compare `starts` with `accountLimit`, so each replica's own setting is trusted. The run stops at the second setting:

```text
two replicas at 40/s each -> drains in 48 s
Unhandled exception. System.InvalidOperationException: two replicas at 40/s each
```

Without the account-wide check, the calculation promises a 48-second drain that the provider would answer with refusals and retries. A limit checked one replica at a time cannot see the other replica's starts.

If a second worker moves waiting jobs from the broker into the provider table, splitting Fulfilment into another service would move the same wait again. If inference bursts exhaust the web host’s memory, moving the model process could protect intake immediately. Chapter 35, *Evolving the modular monolith*, starts from both findings to choose the smallest change that addresses each pressure.

[Book contents](../CONTENTS.md) · [Previous chapter](33-measuring-application-and-workflow-performance.md) · [Next chapter](35-evolving-the-modular-monolith.md)
