# Chapter 35. Measuring application and workflow performance

A **measurement boundary** defines when timing starts and stops. A **latency percentile** describes the value below which a stated proportion of observations falls. **Throughput** counts completed work per unit of time. **Offered load** describes what clients attempt to send. These quantities answer different questions.

ServiceMind needs two experiments: a small HTTP runtime comparison and a workflow completion test. This chapter specifies both and provides an executable accounting lesson. Performance numbers remain unmeasured until the harness and environment produce raw results.

## Compare the same program fairly

Build the same source, target and functionality in self-contained JIT and Native AOT form. Establish the contract parity from Chapter 34 first.

For startup, create a fresh process and measure time to the first useful successful eligibility response. A listening log may appear before all relevant first-request work is complete. Keep image download and infrastructure activation separate from the process-only interval.

For warm traffic, use the same input mix, resource limits, duration and client policy. Record warmup, failures, timeouts and achieved throughput. A load generator that is itself saturated can cap both results and hide a server difference.

```mermaid
flowchart TB
    Source[Same source and target] --> J[JIT output]
    Source --> A[AOT output]
    J --> Cold[Fresh-process useful-response experiment]
    A --> Cold
    J --> Warm[Warmed HTTP workload]
    A --> Warm
    Cold --> Results[Raw observations with environment]
    Warm --> Results
```

*Figure 35.1. Startup and warmed load have separate boundaries. Both compare equivalent behaviour and retain failures.*

## Understand sampling limits

Thirty fresh starts can reveal a median and variability, but a high percentile from such a small sample has limited resolution. Report raw observations and sample size. Do not label the largest of a few starts a stable p99 prediction.

Alternate build order where practical to reduce drift from background activity or thermal conditions. Record machine state and repeat when results vary enough to affect the conclusion.

Process memory also needs a definition. Idle resident memory, peak resident memory and managed allocated bytes differ. Artifact size should include all shipped files needed for the self-contained output, not just one DLL or executable.

## Define workflow completion independently

A cohort benchmark generates a fixed set of cases and required task identities. It separates acceptance from completion and counts terminal failures, blocked work and unresolved operations.

Use deterministic suggestions, automated approval fixtures and a provider simulator when measuring application throughput. Live inference and human review add different variables. Report their costs in separate experiments before combining them.

A case completes only when its required outcomes satisfy the agreed rule. Counting responses or queue acknowledgements can overstate successful onboarding.

## Run a backlog accounting lesson

Save this as backlog_lesson.py and run it with Python 3. It is a discrete illustrative calculation, not a benchmark of ServiceMind.

```python
arrival = 40
service = 60
outage_seconds = 60
pending = arrival * outage_seconds
assert pending == 2400
elapsed = 0
while pending:
    pending = max(0, pending + arrival - service)
    elapsed += 1
assert elapsed == 120
print("Illustrative backlog: 2400 operations; idealised drain: 120 seconds.")
```

The model assumes constant arrival and service, no startup delay and no additional retries. The net drain is 20 operations per second. If sustained completion is at or below continuing arrival, the backlog will not drain under those assumptions. A real drill measures the curve and reconciles identities.

## Walk the measurement programme

```mermaid
sequenceDiagram
    participant H as Harness
    participant A as Application
    participant O as Operator
    participant S as Simulator
    H->>A: Repeatable arrival schedule
    A->>S: Intended operations
    O->>A: Interrupt broker access for defined interval
    H->>A: Continue stated intake
    O->>A: Restore dependency
    A->>S: Drain pending work
    H->>H: Reconcile expected identities and raw timings
```

*Figure 35.2. Recovery includes both resumed processing and backlog drain. The result must account for every intended operation.*

1. **State the question.** Choose startup, HTTP latency, task throughput or recovery time.
2. **Fix the workload.** Record seed, tenant distribution, resource mix and offered rate.
3. **Define completion.** Identify the durable or provider outcome that stops timing.
4. **Run a small accounting case.** Reconcile every intended task before scaling the cohort.
5. **Observe each stage.** Capture pending age, queues, contention and provider outcomes.
6. **Inject one failure.** Record its precise start and end.
7. **Export raw results.** Include unresolved and failed operations.
8. **Interpret scope.** Compare only configurations the experiment actually exercised.

## Keep cost and quality visible

A fast AI suggestion that often needs correction is a different unit of useful work from an accepted correct draft. Record model quality, abstention and review load alongside inference latency.

Likewise, a workflow with many early denials can show high HTTP throughput while completing few useful cases. Report outcomes by category and include the intended request mix.

Cost estimates should identify rates, date and assumptions. Local model energy or human effort should remain unmeasured when no supporting data exists rather than being filled with a convenient estimate.

## Detect a load-generator limit

If increasing client concurrency no longer raises offered work but the server has spare resources, inspect the generator. Connection limits, CPU, serialization and client-side queuing can cap the experiment.

Record the scheduling model. A closed-loop client waits for a response before sending its next request. An arrival-rate workload attempts requests according to a schedule and exposes queueing differently. The two can produce different latency pictures under overload.

Include timeouts and rejected requests in the report. Counting only completed successes can make a saturated system appear to have stable latency while callers fail outside the sample.

## Preserve accounting across an outage

At the end of the drill, reconcile the expected operation set against committed outcomes. A queue that drained to zero may have delivered malformed messages into quarantine. A completed HTTP call may have created a case that never received an allocation instruction.

Use identities and outcome classes to distinguish successful completion, authorised rejection, blocked work and unresolved uncertainty. The time-series chart becomes interpretable only when those classes account for the intended workload.

Raw measurements and reconciliation output belong together. A fast graph without an operation ledger can hide lost work.

## Exercise and worked reasoning

A ten-case cohort requires five tasks each. Forty-nine tasks succeed and one is blocked. Report successful cases, blocked cases and task outcomes separately. A total of fifty responses cannot establish ten successful cases if one response duplicates another task.

Then change the simulator's service time. The result is a sensitivity experiment for the application configuration. It cannot establish the capacity of a real provider with different limits. Use the next chapter to identify the stage that scaling can actually help.

[Book contents](../CONTENTS.md) · [Previous chapter](34-source-generation-sinew-and-native-aot.md) · [Next chapter](36-scaling-event-consumers-and-ai-workloads.md)
