# Chapter 35. Measuring application and workflow performance

A **measurement boundary** defines when timing starts and stops. A **latency percentile** describes the value below which a stated proportion of observations falls. **Throughput** counts completed work per unit of time. **Offered load** describes what clients attempt to send. These quantities answer different questions.

ServiceMind needs a small HTTP runtime comparison and a workflow completion test. This chapter reports a measured first-response exercise for the existing eligibility lab and specifies the later workflow experiment. An executable accounting lesson explains the expected shape of recovery.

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

## Reproduce the measured first-response exercise

Use the Windows x64 binaries from Chapter 34 and Python 3. Run the command from the repository root. The script starts each application on a fresh loopback port, waits for the listening announcement, submits a manager's ticket and checks the decoded response. Each pair alternates which build runs first.

```powershell
python benchmarks/startup.py artifacts/jit/ServiceMind.Eligibility.exe artifacts/aot/ServiceMind.Eligibility.exe --pairs 12 --output artifacts/startup-observations.json
```

The clock starts immediately before launching the process and stops after decoding an eligible HTTP response. It includes process launch, host startup, localhost transport, dispatch, the duration rule and serialisation. It also includes the harness observing the listening announcement. The script checks matching response bodies across both builds and stops on a failed sample.

| Build | Samples | Median | Observed range |
| --- | ---: | ---: | ---: |
| Self-contained JIT | 12 | 298.80 ms | 286.85–2,360.06 ms |
| Native AOT | 12 | 58.04 ms | 52.15–119.70 ms |

These observations are from one Windows 11 x64 machine with an Intel Core i7-10700K, Python 3.14.5 and the documented .NET 10 lab artifacts. The first JIT observation was the longest. It remains in the raw record. This experiment did not control operating-system file caches or establish which component caused the outlier. [Raw ordered samples and executable hashes](../../benchmarks/startup-observations.json)

1. **Check the reported environment.** Keep SDK, build flags and target consistent with Chapter 34.
2. **Read the samples in order.** Find the first pair and compare it with subsequent pairs before drawing conclusions.
3. **Compare equivalent outputs.** Confirm the bodies match and both runs exercise the declared manager path.
4. **Describe the scope of the result.** This observation concerns a first useful response from a fresh process on this machine. Broker processing, model loading and Azure activation each require a separate boundary.
5. **Repeat when selecting a runtime.** Collect more samples and add the warmed case mix if the decision also depends on steady HTTP load.

The lesson reports the measured difference for this small host. The workflow section defines how to build a second experiment that tracks complete onboarding.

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

If increasing client concurrency no longer raises offered work but the server has spare resources, inspect the generator. Connection limits, CPU, serialisation and client-side queuing can cap the experiment.

Record the scheduling model. A closed-loop client waits for a response before sending its next request. An arrival-rate workload attempts requests according to a schedule and exposes queueing differently. The two can produce different latency pictures under overload.

Include timeouts and rejected requests in the report. Counting only completed successes can make a saturated system appear to have stable latency while callers fail outside the sample.

## Preserve accounting across an outage

At the end of the drill, reconcile the expected operation set against committed outcomes. A queue that drained to zero may have delivered malformed messages into quarantine. A completed HTTP call may have created a case that never received an allocation instruction.

Use identities and outcome classes to distinguish successful completion, authorised rejection, blocked work and unresolved uncertainty. The time-series chart becomes interpretable only when those classes account for the intended workload.

Raw measurements and reconciliation output belong together. A fast graph without an operation ledger can hide lost work.

## Define cold start and useful completion

A **cold-start experiment** begins from a deliberately specified unready state. For a process-only comparison, that can mean the application process is absent while its binaries and dependencies are already present. A cloud activation experiment can also include scheduling, image retrieval, network setup and dependency access.

Do not combine those intervals under one unlabeled number. Native compilation can affect process behaviour without controlling every cloud activation stage. Record the experiment's starting state and the first useful response that ends the measurement.

For the workflow, useful completion means the required business outcomes satisfy the approved policy. Receiving five responses is insufficient if one task responded twice and another never completed. Reconcile stable task and operation identities before calculating complete cases.

## Understand a latency distribution

A **median** is the middle observation in an ordered sample. A percentile such as p95 identifies a boundary below which a stated proportion of observations falls, under the chosen calculation. Report the sample count and calculation because small samples cannot establish a stable tail.

Tail latency describes slower observations that an average can hide. A system with many quick responses and a few very long waits can have an acceptable average while frustrating some users. Timeouts and failures must remain visible in the report rather than disappearing from the timing set.

A **closed-loop workload** waits for a response before sending more work from that client. An **open-loop workload** attempts arrivals according to a schedule independent of previous completion. They answer different capacity questions. When a slow server causes a closed-loop client to send less, the experiment may reduce offered load precisely when the system is overloaded.

## Walk a fair runtime comparison

1. **Fix the artifacts.** Use the same source revision, target architecture, configuration and contract checks.
2. **Isolate the process-start interval.** Avoid including build or model download on only one side.
3. **Repeat fresh starts.** Save each useful-response duration and any failed start.
4. **Warm both applications.** Define the warmup condition before measuring steady requests.
5. **Offer the same case mix.** Include denied, eligible, ineligible and malformed cases in the declared proportions.
6. **Watch the generator.** Record scheduling misses and local resource saturation.
7. **Publish the complete set.** Include raw timing, counts, environment and the limits of inference.

The reported first-response exercise covers fresh processes and one successful case. Apply the warmed case mix above in a separate experiment to measure sustained HTTP behaviour.

## Read backlog arithmetic as a model

The executable lesson uses fixed arrival and completion rates. During a complete 60-second outage at 40 incoming operations per second, 2,400 operations accumulate. With continued arrivals of 40 per second and recovered completion capacity of 60, the spare drain rate is 20 per second. The idealised backlog therefore takes 120 seconds to clear.

This arithmetic assumes stable rates, immediately available capacity and no permanently blocked work. It does not measure RabbitMQ, Service Bus or the provider. A real experiment can reveal variable service time, retry traffic, lock contention or a slower ramp-up.

Use the model to predict the shape of a recovery curve, then compare actual observations. A discrepancy is evidence to investigate, not a reason to adjust the reported workload after the run.

## Keep a conservation check beside the chart

For each accepted operation, report confirmed completion, actionable block, cancellation or unresolved state according to the defined outcome model. Avoid double counting an operation in several current outcome classes. Historical attempts can be counted separately.

A graph showing queue depth returning to zero can coexist with lost or quarantined work. The identity ledger exposes that gap. Performance and correctness become assessable together when the report accounts for the entire accepted workload.

## Exercise and worked reasoning

A ten-case cohort requires five tasks each. Forty-nine tasks succeed and one is blocked. Report successful cases, blocked cases and task outcomes separately. A total of fifty responses cannot establish ten successful cases if one response duplicates another task.

Then change the simulator's service time. The result is a sensitivity experiment for the application configuration. It cannot establish the capacity of a real provider with different limits. Use the next chapter to identify the stage that scaling can actually help.

[Book contents](../CONTENTS.md) · [Previous chapter](34-source-generation-sinew-and-native-aot.md) · [Next chapter](36-scaling-event-consumers-and-ai-workloads.md)
