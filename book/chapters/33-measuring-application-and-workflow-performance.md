# Chapter 33. Measuring application and workflow performance

Both eligibility executables return the same tested answers. Alex can now ask whether their startup behaviour differs. Maya has a different question: how long does it take before all required onboarding resources are usable?

Both are legitimate performance questions. They require different clocks, workloads and completion rules.

A **measurement boundary** defines when timing starts and ends. Chapter 1 defined latency and throughput; each needs a measurement boundary before it means anything. **Offered load** describes attempted arrivals. Use the percentile definition from Chapter 31 when reporting a distribution. Define those quantities before comparing results.

## Measure the first useful response

The existing startup script measures from immediately before process creation to the first decoded eligible HTTP response. It includes process launch, host startup, loopback HTTP, dispatch, the duration rule and response decoding. It also includes the harness noticing the listening announcement. The harness polls for that line with a 10 ms sleep, which Windows can stretch to about 15 ms, so up to one polling interval falls inside each sample. That delay matters more for the 60 ms native result than for the 300 ms JIT result.

A listening message ends an earlier interval. A response accepted by Azure after a replica is scheduled ends a wider one. Neither is automatically the same as this local measurement. Figure 33.1 marks where this one starts and stops.

```mermaid
flowchart TB
    accTitle: Figure 33.1
    accDescr: Start the clock before launching the executable. After the host listens, send the fixed manager request and decode its eligible result. Stop the clock only after validation. Reverse the build order in the next pair.
    Clock[Start clock before process creation] --> Launch[Launch selected executable]
    Launch --> Listen[Observe host listening]
    Listen --> Http[Send fixed manager request]
    Http --> Decode[Decode and verify eligible response]
    Decode --> Stop[Stop clock for this sample]
    Stop --> Pair[Reverse the build order in the next pair]
```

*Figure 33.1. The observed interval ends at a useful answer, not merely an open process. Build and publication occur before the timed exercise.*

Use the Windows x64 binaries from Chapter 32 and PowerShell 7. From the repository root, run the recorded procedure.

```powershell
& ./benchmarks/Measure-Startup.ps1 -Jit artifacts/jit/ServiceMind.Eligibility.exe -Aot artifacts/aot/ServiceMind.Eligibility.exe -Pairs 12 -Output artifacts/startup-observations.json
```

It ends with one line per build, for example `jit: 12 starts, median 302.47 ms, range 279.27–359.39 ms`; your values will differ.

The script starts fresh processes on new loopback ports and reverses the build order in each new pair. It checks matching decision bodies and stops on a failed sample. It still writes its record, marked incomplete, with every sample taken before the failure and the failure itself. A failed run needs that record and its diagnostic output retained and investigated, rather than being silently treated as a completed comparison.

A **median** is the middle ordered observation; with an even sample count, the usual sample median averages the central pair.

| Build | Recorded samples | Median | Observed range |
| --- | ---: | ---: | ---: |
| Self-contained JIT | 12 | 302.47 ms | 279.27–359.39 ms |
| Native AOT | 12 | 60.45 ms | 55.95–76.80 ms |

These observations were recorded on one Windows 11 x64 machine with an Intel Core i7-10700K and PowerShell 7.7.0. All ordered samples, including the first pair, remain in the record. The exercise did not control operating-system file caches. Harness setup and client initialisation occurred before timing; per-sample process creation, readiness observation and request handling remained inside it. [Ordered samples, environment and executable hashes](../../benchmarks/startup-sinew-1.0.0-observations.json)

The record predates the fields the harness now writes. It identifies the processor only by family, model and stepping, and it names no SDK, runtime, Sinew version or source revision. The self-contained JIT build with the recorded hash lists runtime 10.0.16 and Sinew 1.0.0 in its dependency manifest; the SDK and the source revision were not kept.

Suppose Alex writes in the release notes, “Maya gets her database about 240 milliseconds sooner.” You can reproduce his arithmetic from the two medians. Now point to the first database allocation in the timed request. There isn’t one. What Alex observed was a shorter wait for an eligibility answer from a freshly started process. To find out when Maya can start Monday's pairing session, he needs a different finish line.

When reviewing a result like this, work back from the claim to the evidence.

1. **Identify the exact binaries.** Compare their hashes with the record and retain build settings.
2. **Inspect ordered samples.** Find the first pair before looking only at the summary.
3. **Confirm useful behaviour.** Both builds must return the declared manager result.
4. **Keep every observation.** Explain uncertainty instead of discarding a slow result without a documented reason.
5. **Limit the claim.** This comparison concerns a fresh process and one request shape on that machine.

Here the first JIT sample, 359.39 ms, is the slowest of all 24. It is also the harness's first request, so client warm-up may contribute. It stays in the record; dropping it would move the JIT median by about 5 ms.

Twelve observations per build are useful evidence of that exercise. They are insufficient to establish a stable tail under every host condition. An adopting team should repeat the relevant workload on its intended platform.

## Design a warmed comparison separately

Tail latency concerns the slower observations an average can hide. A sustained HTTP experiment should record a declared case mix, warmup, arrival model, successful answers, denials, failures and timeouts.

A **closed-loop client** waits for a response before sending more work from that client. An **arrival-rate workload** attempts requests according to a schedule. Under overload, a closed loop can reduce arrivals precisely because responses are slow. The two models answer different questions.

Use the same proportions of manager, employee, agent, malformed and ambiguous inputs for both runtime forms. Watch the generator's CPU, connections and scheduling misses. A client that cannot offer the intended load measures its own limit as well as the server's.

Keep that warmed experiment separate from the first-response record. The existing measurements do not contain a sustained mixed HTTP load.

## Define the plan's actual finish line

For a test of the wider workflow, create a group of synthetic employees. Give each one a plan with the same five task types as Maya’s onboarding plan. Each employee still has a separate plan and separate operations to allocate or grant resources.

For a worked timing example, suppose a plan is submitted at 08:00, approved at 09:00 and its last required resource becomes usable at 09:12. Maya waited 72 minutes from submission. A measure starting at committed approval reports 12 minutes. An optional notification arriving at 09:15 changes neither result. Put the name of the starting event and the completion condition beside each number before comparing two deployments. These times illustrate the measurement rule.

Use deterministic candidate fixtures, automated review actors and a provider simulator to isolate application processing. Add live inference and human timing in separate experiments before combining their effects.

Consider ten plans requiring five tasks each. Forty-nine distinct tasks are ready and one required workspace task is blocked. Nine plans can be complete and one needs intervention, the status Chapter 20 gives a plan with a blocked task. If a successful task replies twice, counting fifty-one messages does not change either result.

The plan ledger in Chapter 20 supplies the accounting rule. Each task owner versions its outcomes, so the ledger can tell progress from a repeated message.

## Predict recovery before timing it

A small calculation helps establish what a recovery curve should look like. The .NET companion's `BacklogLesson.cs` calculates a constant-rate model in whole seconds. Adding `spare - 1` before integer division rounds a partial final second up; checked arithmetic rejects overflow.

```csharp
namespace ServiceMind.Lessons;

internal static class BacklogLesson
{
    public static (long Pending, long Seconds) Calculate(int arrival, int service,
        int outageSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(arrival);
        ArgumentOutOfRangeException.ThrowIfNegative(service);
        ArgumentOutOfRangeException.ThrowIfNegative(outageSeconds);
        var pending = checked((long)arrival * outageSeconds);
        if (pending == 0) return (0, 0);
        if (service <= arrival)
            throw new InvalidOperationException(
                "Backlog cannot drain without spare completion capacity.");
        var spare = (long)service - arrival;
        // Round up to whole seconds, as in the constant-rate discrete model.
        return (pending, checked((pending + spare - 1) / spare));
    }

    public static void Run(int arrival = 40, int service = 60, int outageSeconds = 60)
    {
        var result = Calculate(arrival, service, outageSeconds);
        if ((arrival, service, outageSeconds) == (40, 60, 60))
            Check.That(result == (2400, 120), "Unexpected baseline arithmetic.");
        Console.WriteLine($"Illustrative backlog: {result.Pending} operations; " +
            $"idealised drain: {result.Seconds} seconds.");
    }
}
```

Run from the companion repository root.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- backlog
```

With no service for sixty seconds, forty accepted operations per second produce 2,400 pending operations. Recovery at sixty completions per second leaves twenty per second after continuing arrivals. Under those idealised assumptions, drain takes 120 seconds.

This is arithmetic, not a measured broker or provider capacity. It assumes constant rates, immediate recovered capacity and no permanently blocked work. If actual service is at or below continuing arrival, the backlog cannot drain under the same model.

## Specify the workflow experiment

This is a design walkthrough; the companion has no cohort harness. To watch one plan pause and recover, use the relay and provider pause controls in the [demo guide](../../guide/02-servicemind-demo.md). Figure 33.2 shows the experiment's path.

```mermaid
sequenceDiagram
    accTitle: Figure 33.2
    accDescr: Record each accepted plan, pause downstream work and then resume the selected worker capacity. Reconcile all original task identities against the ledger to account for completions, blocks, uncertainty and cleanup along with elapsed time.
    participant H as Cohort harness
    participant A as Approval path
    participant W as Worker and simulator
    participant L as Outcome ledger
    H->>A: Submit fixed independent plans
    A->>L: Record accepted intentions
    Note over A,W: Pause downstream work for the chosen interval
    Note over A: Retain outgoing obligations in the outbox
    H->>W: Restore the selected capacity
    A->>W: Deliver retained obligations
    W->>L: Report original task outcomes
    H->>L: Reconcile all accepted plans
    L-->>H: Completion times, blocks, uncertainty and cleanup
```

*Figure 33.2. A recovery measurement pairs the drain curve with an identity ledger. An empty queue cannot account for work that was lost or isolated elsewhere.*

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

Explain why the recorded native startup median cannot establish faster completed onboarding. Then predict the result when continuing arrivals consume the full service capacity.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- backlog 40 40 60
```

This deliberate failure exits with `InvalidOperationException: Backlog cannot drain without spare completion capacity.` The existing backlog cannot shrink. Run the default `backlog` command again to reproduce the 120-second drain.

## Run, expect, break

**Run.** From the repository root, run the backlog lesson with its default rates. The startup table needs no rerun; its ordered samples are in the recorded file linked above.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- backlog
```

**Expect.** One line that matches the arithmetic in "Predict recovery before timing it": `Illustrative backlog: 2400 operations; idealised drain: 120 seconds.`

**Break.** The exercise above removes all spare capacity. Change one input instead and leave one completion per second of headroom.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- backlog 40 41 60
```

Nothing throws, yet the two-minute expectation fails: `Illustrative backlog: 2400 operations; idealised drain: 2400 seconds.` One more completion per second than the exercise turns an impossible drain into a forty-minute one, not a two-minute one. Recovery depends on spare capacity, not on the service rate alone, so a slightly optimistic capacity estimate can hide a much longer recovery.

A service rate equal to the arrival rate, the backlog that cannot drain, is where Chapter 34, *Scaling event consumers and AI workloads*, begins. Adding replicas helps only if the constrained stage can actually perform more useful work.

[Book contents](../CONTENTS.md) · [Previous chapter](32-source-generation-sinew-and-native-aot.md) · [Next chapter](34-scaling-event-consumers-and-ai-workloads.md)
