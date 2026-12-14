# Chapter 35. Measuring application and workflow performance

Both eligibility executables return the same tested answers. Alex can now ask whether their startup behaviour differs. Maya has a different question: how long does it take before all required onboarding resources are usable?

Both are legitimate performance questions. They require different clocks, workloads and completion rules.

A **measurement boundary** defines when timing starts and ends. **Latency** measures elapsed time for one defined operation. **Throughput** counts completed work per unit of time. **Offered load** describes attempted arrivals. Use the percentile definition from Chapter 33 when reporting a distribution. Define those quantities before comparing results.

## Measure the first useful response

The existing startup script measures from immediately before process creation to the first decoded eligible HTTP response. It includes process launch, host startup, loopback HTTP, dispatch, the duration rule and response decoding. It also includes the harness observing the listening announcement.

A listening message ends an earlier interval. A response accepted by Azure after a replica is scheduled ends a wider one. Neither is automatically the same as this local measurement.

```mermaid
flowchart TB
    Clock[Start clock before process creation] --> Launch[Launch selected executable]
    Launch --> Listen[Observe host listening]
    Listen --> Http[Send fixed manager request]
    Http --> Decode[Decode and verify eligible response]
    Decode --> Stop[Stop clock for this sample]
    Stop --> Pair[Alternate build order in the next paired sample]
```

*Figure 35.1. The observed interval ends at a useful answer, not merely an open process. Build and publication occur before the timed exercise.*

Use the Windows x64 binaries from Chapter 34 and Python 3. From the repository root, run the recorded procedure.

```powershell
python benchmarks/startup.py artifacts/jit/ServiceMind.Eligibility.exe artifacts/aot/ServiceMind.Eligibility.exe --pairs 12 --output artifacts/startup-observations.json
```

The script starts fresh processes on new loopback ports and alternates which build runs first. It checks matching decision bodies and stops on a failed sample. A failed run needs its diagnostic output retained and investigated, rather than being silently treated as a completed comparison.

| Build | Recorded samples | Median | Observed range |
| --- | ---: | ---: | ---: |
| Self-contained JIT | 12 | 298.80 ms | 286.85–2,360.06 ms |
| Native AOT | 12 | 58.04 ms | 52.15–119.70 ms |

These are recorded observations from one Windows 11 x64 machine with an Intel Core i7-10700K, Python 3.14.5 and the stated .NET 10 artefacts. The first JIT sample was the longest and remains in the record. The exercise did not control operating-system file caches or identify the cause of that observation. [Ordered samples and executable hashes](../../benchmarks/startup-observations.json)

Read the result in order.

1. **Identify the exact binaries.** Compare their hashes with the record and retain build settings.
2. **Inspect ordered samples.** Find the first pair before looking only at the summary.
3. **Confirm useful behaviour.** Both builds must return the declared manager result.
4. **Keep the long observation.** Explain uncertainty instead of discarding it without a documented reason.
5. **Limit the claim.** This comparison concerns a fresh process and one request shape on that machine.

Twelve observations per build are useful evidence of that exercise. They are insufficient to establish a stable tail under every host condition. An adopting team should repeat the relevant workload on its intended platform.

## Design a warmed comparison separately

A **median** is the middle ordered observation; with an even sample count, the usual sample median averages the central pair. Tail latency concerns the slower observations an average can hide. A sustained HTTP experiment should record a declared case mix, warmup, arrival model, successful answers, denials, failures and timeouts.

A **closed-loop client** waits for a response before sending more work from that client. An **arrival-rate workload** attempts requests according to a schedule. Under overload, a closed loop can reduce arrivals precisely because responses are slow. The two models answer different questions.

Use the same proportions of manager, employee, agent, malformed and ambiguous inputs for both runtime forms. Watch the generator's CPU, connections and scheduling misses. A client that cannot offer the intended load measures its own limit as well as the server's.

Keep that warmed experiment separate from the first-response record. The existing measurements do not contain a sustained mixed HTTP load.

## Define the plan's actual finish line

For the wider ServiceMind journey, use a cohort of independent plans based on P12's required-task template. Give every plan, task and operation its own identity. Reusing the template does not reuse another employee's O7.

Start at the committed plan approval when measuring approval-to-completion. The finish is the accepted completion of every required task under that plan. Human review wait and interpretation time belong to separately named intervals.

Use deterministic candidate fixtures, automated review actors and a provider simulator to isolate application processing. Add live inference and human timing in separate experiments before combining their effects.

Consider ten plans requiring five tasks each. Forty-nine distinct tasks are ready and one required workspace task is blocked. Nine plans can be complete and one remains actionable. If a successful task replies twice, counting fifty-one messages does not change either result.

The plan ledger in Chapter 22 supplies the accounting rule. Its owner-versioned outcomes distinguish progress from repeated communication.

## Predict recovery before timing it

A small calculation helps establish what a recovery curve should look like. Save the Python 3 listing as `backlog_lesson.py`.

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

Run `python backlog_lesson.py`. With no service for sixty seconds, forty accepted operations per second produce 2,400 pending operations. Recovery at sixty completions per second leaves twenty per second after continuing arrivals. Under those idealised assumptions, drain takes 120 seconds.

This is arithmetic, not a measured broker or provider capacity. It assumes constant rates, immediate recovered capacity and no permanently blocked work. If actual service is at or below continuing arrival, the backlog cannot drain under the same model.

```mermaid
sequenceDiagram
    participant H as Cohort harness
    participant A as Approval path
    participant W as Worker and simulator
    participant L as Outcome ledger
    H->>A: Submit fixed independent plans
    A->>L: Record accepted intentions
    Note over A,W: Pause downstream work for the chosen interval
    A-->>W: Retain outgoing obligations
    H->>W: Restore the selected capacity
    W->>L: Report original task outcomes
    H->>L: Reconcile all accepted plans
    L-->>H: Completion times, blocks, uncertainty and cleanup
```

*Figure 35.2. A recovery measurement pairs the drain curve with an identity ledger. An empty queue cannot account for work that was lost or isolated elsewhere.*

## Implement the workflow experiment

1. **Freeze the workload.** Record plan template, task mix, input fixtures and simulator behaviour.
2. **Set the timing boundaries.** State whether the interval starts at submission, accepted terms or approval.
3. **Record accepted identities.** Retain the set against which results will be reconciled.
4. **Run an uninterrupted control.** Establish the ordinary completion pattern before adding a fault.
5. **Pause one stage.** Choose publisher, consumer, provider or inference and record its exact interval.
6. **Restore capacity and observe.** Measure stage age and useful completions, not only message settlement.
7. **Reconcile outcomes.** Classify each accepted plan exactly once in its current business state, while tracking cleanup obligations separately.
8. **Retain raw evidence.** Save configuration, source revision, timing and identity accounting together.

A cancelled plan can still owe release. Counting it once as cancelled should not erase that separate operational liability. A quarantined instruction can leave the main queue empty while an approved case remains unresolved.

### Exercise the claim

Explain why the recorded native startup median cannot establish faster completed onboarding. Then use the forty-per-second model to predict what happens if recovered capacity is only forty per second. The backlog remains because there is no spare drain capacity.

That second result is the starting condition for Chapter 36. Adding replicas helps only if the constrained stage can actually perform more useful work.

[Book contents](../CONTENTS.md) · [Previous chapter](34-source-generation-sinew-and-native-aot.md) · [Next chapter](36-scaling-event-consumers-and-ai-workloads.md)
