# Chapter 31. Understanding the cost of application architecture

Alex proposes making eligibility faster by calling its handler directly. His prototype avoids the dispatcher and returns the same favourable duration answer. Sarah asks whether it still checks the caller. The benchmark did not include that work.

A performance comparison is useful only after the operation is defined. **Performance engineering** measures the cost of satisfying requirements. A baseline, as in Chapter 16, is the simpler alternative measured against the same task; here it is the comparable starting implementation. A **microbenchmark** isolates a small operation. An **end-to-end benchmark** measures a wider path with its actual boundaries.

The first question in this part concerns the cost of invoking the eligibility calculation. Startup, provider throughput and completed onboarding are separate costs, which Chapters 33 and 34 take up. Operating the architecture has a cost too, counted in other units later in this chapter.

## Write down what each path does

The current HTTP path binds input, establishes a caller, dispatches CheckEligibility, checks declared access, evaluates the duration and serialises a result. A direct EligibilityHandler call performs only the calculation unless the caller supplies the other responsibilities.

Use three explicit comparisons.

| Case | Included work | Decision it can inform |
| --- | --- | --- |
| Bare handler | Preconstructed input and duration rule | Cost of the calculation itself |
| Manual protected path | The declared caller and policy checks written by hand, then the rule | Cost of protection without the dispatcher |
| Generated protected path | The same checks and rule through Sinew's generated route | Cost the dispatcher adds to equivalent work |

**Setup** is work performed before timing. For dependency injection (DI, Chapter 6), distinguish service resolution from the later invocation. Resolving a handler inside one timed case while reusing an already resolved handler in another measures a lifetime difference as well as invocation.

Keep input construction, scope creation, service resolution and access work consistently placed or explicitly separated. Observe the returned value so the compiler cannot discard unused calculation. Figure 31.1 shows which side of the clock each step sits on.

```mermaid
flowchart TB
    accTitle: Figure 31.1
    accDescr: Declared setup prepares the same input and caller facts, and both paths are checked against the control, before the clock starts. Inside the Timed interval subgraph, the direct path with stated checks and the generated path with equivalent checks reach the same observable duration rule, and the harness consumes the returned value. Moving work across that boundary changes what the measurement means.
    Setup[Declared setup outside timing] --> Input[Same input and caller facts]
    Input --> Validate[Check both paths against the control outside timing]
    subgraph Timed[Timed interval]
        direction TB
        Direct[Direct path with stated checks]
        Generated[Generated path with equivalent checks]
        Rule[Same observable duration rule]
        Consume[Harness consumes the returned value]
        Direct --> Rule
        Generated --> Rule
        Rule --> Consume
    end
    Validate --> Direct
    Validate --> Generated
```

*Figure 31.1. The comparison names the timed work and the shared result. Moving a responsibility across the setup boundary changes what the number means.*

A **managed allocation** creates managed objects or buffers. **Garbage collection** reclaims objects that are no longer reachable. Allocated bytes per invocation differ from retained heap, native memory, model memory and total process footprint. Report the quantity actually measured.

## Start with an inspectable harness

BenchmarkDotNet supplies controlled warmup, measurement and environment reporting. **Warmup** runs untimed invocations before collecting the comparison samples. It serves a different purpose from measuring a fresh process start. Use a Release build without an attached debugger, consume results and interpret observations within their tested environment. [BenchmarkDotNet good practices](https://benchmarkdotnet.org/articles/guides/good-practices.html)

The pinned Sinew source has its own dispatch fixture, which compares a direct handler call with Sinew and three other dispatch libraries. Its query declares no access policy, so it cannot show the cost of the check Sarah asked about. [Pinned fixture](https://github.com/thomas-tran/sinew/blob/v1.0.0/benchmarks/Sinew.Benchmarks/DispatchBenchmarks.cs)

The companion's benchmark times CheckEligibility itself. Its project compiles the eligibility host's own query, handler, duration rule and lab policy, so Sinew's generator emits the same protected route the HTTP host uses. Its methods match the three rows of the first table.

- The bare handler calls EligibilityHandler with a prepared query.
- The manual protected path reads the scope's caller, refuses any kind but a user, asks the lab policy evaluator about `Requests.Review`, then resolves and calls the handler.
- The generated protected path calls `TrySendAsync` on the dispatcher and turns a denial into the same `Decision` the endpoint writes in its 403 body.

Setup builds the query, the container and one scope per caller with that caller already set, as the endpoint does for each request. None of that is timed. Setup then asks both protected paths about three callers. The manager must get the bare handler's eligible answer, the employee `policy-denied` and the assistant acting for the manager `caller-kind-not-allowed`. If either path gives a different answer, setup throws and nothing is timed.

The protected paths are timed twice: once for the manager, who is allowed, and once for the employee, whom the policy denies. A refusal is part of the protected operation, so its cost belongs in the comparison. [Benchmark source](../../benchmarks/ServiceMind.Eligibility.Benchmarks/EligibilityDispatchBenchmarks.cs)

## Build the comparison in dependency order

1. **Fix the source and environment.** Record SDK, runtime, package, architecture, machine and build configuration.
2. **Choose one result contract.** Use the seven-day manager input and its expected advisory answer as a control.
3. **Declare setup.** State whether input creation, DI scope and service resolution occur inside timing.
4. **Match required checks.** A protected direct path must evaluate equivalent access before the rule.
5. **Warm and measure each case.** Retain the harness output and repeated-run variability.
6. **Inspect allocation.** Identify what the bytes represent before attributing them to the dispatcher.
7. **Test the changed path through HTTP.** If a proposed optimisation changes wiring, confirm denied and invalid-input behaviour before adopting it.

Correctness checks belong outside the timed method unless their cost is part of the stated operation. Their result must still be established before treating the timing as evidence for a usable alternative. The companion benchmark writes the source revision, the environment and every timed iteration of a run into one record.

The companion benchmark runs the protected workload at the end of this chapter. First, decide how to read its numbers.

## Interpret a result against the relevant baseline

Suppose a teaching example assigns the following synthetic cost units.

| Path | Illustrative units | Included responsibilities |
| --- | ---: | --- |
| Bare handler | 3 | Duration rule |
| Manual protected path | 7 | Equivalent caller checks and rule |
| Generated protected path | 8 | Equivalent checks and rule through the selected pipeline |

These are invented units for reasoning, not measured timings. Comparing 8 with 3 makes the protected route appear expensive while ignoring the required access work. Comparing 8 with 7 identifies one unit associated with the selected composition under the stated boundary.

Next ask whether that difference matters. If the user operation spends most of its time waiting for a database lock or provider, an in-process saving may have little effect on useful completion. If the operation runs in a high-volume local loop, the same contribution may deserve investigation.

A **distribution** describes the variation in observations. A central value without sample count or spread can conceal noise. A small difference that changes direction across repeated runs is weak grounds for a structural change.

A **percentile** locates a boundary within ordered observations. The 95th percentile, or p95, describes the value at or below which approximately 95% of observations fall under the chosen estimator.

Do not add independent p95 measurements to claim an end-to-end p95. The slow observations may belong to different requests. Use linked per-operation timings to explain a total path.

## Make a measured change without changing the promise

Figure 31.2 shows the order: behaviour first, then the same measurement before and after one change.

```mermaid
sequenceDiagram
    accTitle: Figure 31.2
    accDescr: The developer checks behaviour first, gathers baseline samples and changes one suspected cost. They check the same public behaviour again and repeat the same measurement. The decision records the measured effect and remaining trade-off.
    participant D as Developer
    participant H as Harness
    participant C as Correctness checks
    participant R as Review
    D->>C: Verify both paths return equivalent outcomes
    C-->>D: Allowed and denied cases
    D->>H: Run declared setup and timed cases
    H-->>D: Raw samples, environment and allocation
    D->>D: Change one suspected contribution
    D->>C: Recheck observable behaviour
    C-->>D: Same allowed and denied outcomes
    D->>H: Repeat the same measurement
    D->>R: Explain effect and remaining trade-off
```

*Figure 31.2. A performance change is judged through behaviour and the declared timing boundary. The experiment can support retaining the original design.*

An avoidable collection or repeated resolution may be worth fixing. Removing the authorisation check would change the operation. A reusable cache may reduce work while introducing freshness requirements. Keep those consequences in the decision.

Operating complexity also has cost, and nanoseconds cannot express it. A separate host adds deployment and identity work. An inbox adds retention duties. Count these costs for one accepted plan in their own units: the hosts and identities that must run, the broker messages sent, the outbox and inbox rows kept until their retention period ends, and the provider calls made. Price the counts with the provider's current rates for the deployment Chapter 27 maps. Each cost should be justified by the behaviour it protects.

### Exercise the misleading comparison

Imagine moving construction of the input object outside the timer for direct calls and leaving it inside for dispatch. A faster direct row would now have two explanations. In the companion benchmark, find where the query is built and where each caller is set, and confirm that no timed method does either. Then find where setup runs both protected paths with denied callers. If the direct path returned a duration verdict while the dispatched path refused the call, the benchmark would compare different operations, so setup refuses to time them. Only after the results agree does it make sense to ask what the remaining dispatch machinery costs.

Finally retain all required checks and suppose both paths stay well inside the application's latency target. Readability and consistent policy may be more valuable than the small measured difference. The useful result is a decision supported by equivalent work.

## Run, expect, break

**Run.** From the repository root, run the companion benchmark with BenchmarkDotNet's default job. Each method runs in its own process, and the whole run took about six minutes on the book's machine.

```powershell
dotnet run -c Release --project benchmarks/ServiceMind.Eligibility.Benchmarks
```

**Expect.** The summary table has five rows in three categories: `Calculation only`, `Caller allowed` and `Caller denied`. In each caller category the manual protected path is the baseline, so the generated path's Ratio is the comparison of 8 with 7 from the illustrative table. Comparing the bare handler with a protected row would repeat the comparison of 8 with 3. The run ends by naming its record, `artifacts/eligibility-dispatch-observations.json`.

On the book's machine (Intel Core i7-10700K, .NET 10.0.16), the bare handler took 155.47 ns. For the manager, the manual protected path took 289.22 ns (Error 20.83 ns) and the generated protected path 366.54 ns (Error 8.92 ns), a ratio of 1.33. For the employee, the manual path took 30.14 ns and the generated path 176.16 ns, a ratio of 5.85. Per call, the manual path allocated 440 B for the manager and 32 B for the employee; the generated path allocated 440 B and 192 B. A refusal costs more through the generated route because Sinew's dispatcher returns a failure that carries a problem description with its code, which the hand-written path never builds. Both differences remain far below a millisecond. Your numbers will differ. The [recorded observations](../../benchmarks/eligibility-dispatch-sinew-1.0.0-observations.json) hold every timed iteration, the environment and the source revision.

**Break.** In `benchmarks/ServiceMind.Eligibility.Benchmarks/ProtectedPaths.cs`, delete the three lines of `ManualProtectedPath.CheckAsync` that evaluate the policy. The manual path now checks only the caller kind, like a prototype that skipped the policy. Run again. Setup throws before anything is timed, and the output shows the reason once for each method:

```text
---> System.InvalidOperationException: Manual protected path answered employee with Decision { Status = eligible, Reason = Within the seven-day limit. A separate manager decision is still required. }; expected Decision { Status = denied, Reason = policy-denied }. The paths do not do the same work, so they are not timed.
```

Every row of the table shows `NA`, and the run ends with `The run is incomplete: at least one benchmark failed, so its row has no result.` The record is still written and marked incomplete. A faster number from that path would have answered a different question from Sarah's. Restore the three lines.

Chapter 32, *Source generation, Sinew and Native AOT*, changes the question from invocation cost to executable composition. Before measuring a native build, Alex must prove that it preserves the same public behaviour.

[Book contents](../CONTENTS.md) · [Previous chapter](30-reliability-security-and-production-readiness.md) · [Next chapter](32-source-generation-sinew-and-native-aot.md)
