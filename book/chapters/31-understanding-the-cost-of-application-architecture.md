# Chapter 31. Understanding the cost of application architecture

Alex proposes making eligibility faster by calling its handler directly. His prototype avoids the dispatcher and returns the same favourable duration answer. Sarah asks whether it still checks the caller. The benchmark did not include that work.

A performance comparison is useful only after the operation is defined. **Performance engineering** measures the cost of satisfying requirements. A **baseline** is a comparable starting implementation. A **microbenchmark** isolates a small operation. An **end-to-end benchmark** measures a wider path with its actual boundaries.

The first question in this part concerns the cost of invoking the eligibility calculation. It is separate from startup, provider throughput and completed onboarding.

## Write down what each path does

The current HTTP path binds input, establishes a caller, dispatches CheckEligibility, checks declared access, evaluates the duration and serialises a result. A direct EligibilityHandler call performs only the calculation unless the caller supplies the other responsibilities.

Use three explicit comparisons.

| Case | Included work | Decision it can inform |
| --- | --- | --- |
| Pure handler | Preconstructed input and duration rule | Cost of the calculation itself |
| Generated invocation | Equivalent local operation under the declared benchmark configuration | Cost of dispatch and configured surrounding stages |
| Protected operation | Equivalent caller, policy, input and result handling | Cost of the application's usable protected path |

**Setup** is work performed before timing. For dependency injection (DI), distinguish service resolution from the later invocation. Resolving a handler inside one timed case while reusing an already resolved handler in another measures a lifetime difference as well as invocation.

Keep input construction, scope creation, service resolution and access work consistently placed or explicitly separated. Observe the returned value so the compiler cannot discard unused calculation.

```mermaid
flowchart TB
    accTitle: Figure 31.1
    accDescr: Define the shared result and the work included in the clock before comparing implementations. Preparation occurs outside the interval and the equivalent operation inside it. Changing which side of that boundary does the work changes the interpretation of the measurement.
    Setup[Declared setup outside timing] --> Input[Same input and caller facts]
    Input --> Direct[Timed direct path with stated checks]
    Input --> Generated[Timed generated path with equivalent checks]
    Direct --> Rule[Same observable duration rule]
    Generated --> Rule
    Rule --> Consume[Consume and validate returned result]
```

*Figure 31.1. The comparison names the timed work and the shared result. Moving a responsibility across the setup boundary changes what the number means.*

A **managed allocation** creates managed objects or buffers. **Garbage collection** reclaims objects that are no longer reachable. Allocated bytes per invocation differ from retained heap, native memory, model memory and total process footprint. Report the quantity actually measured.

## Start with an inspectable harness

BenchmarkDotNet supplies controlled warmup, measurement and environment reporting. **Warmup** runs untimed invocations before collecting the comparison samples. It serves a different purpose from measuring a fresh process start. Use a Release build without an attached debugger, consume results and interpret observations within their tested environment. [BenchmarkDotNet good practices](https://benchmarkdotnet.org/articles/guides/good-practices.html)

The pinned Sinew source includes a runnable dispatch fixture. In a separate checkout of that tag, run its declared benchmark command.

```shell
git clone --branch v1.0.0 https://github.com/thomas-tran/sinew.git sinew-benchmark-reference
cd sinew-benchmark-reference
dotnet run -c Release --project benchmarks/Sinew.Benchmarks -- --filter "*DispatchBenchmarks*" --memory
```

The fixture includes its direct baseline and configured dispatcher comparisons. Read setup and each selected method before interpreting a ratio. Message construction and service lifetimes affect the measured boundary. This command runs the upstream experiment, not ServiceMind's protected HTTP workload. [Pinned fixture](https://github.com/thomas-tran/sinew/blob/v1.0.0/benchmarks/Sinew.Benchmarks/DispatchBenchmarks.cs)

For a ServiceMind-specific harness, use the same eligibility input and return Decision. Keep two groups if necessary: isolated invocation and equivalent protected work. Include both successful and denied caller cases in the latter's correctness checks.

## Build the comparison in dependency order

1. **Fix the source and environment.** Record SDK, runtime, package, architecture, machine and build configuration.
2. **Choose one result contract.** Use the seven-day manager input and its expected advisory answer as a control.
3. **Declare setup.** State whether input creation, DI scope and service resolution occur inside timing.
4. **Match required checks.** A protected direct path must evaluate equivalent access before the rule.
5. **Warm and measure each case.** Retain the harness output and repeated-run variability.
6. **Inspect allocation.** Identify what the bytes represent before attributing them to the dispatcher.
7. **Test the changed path through HTTP.** If a proposed optimisation changes wiring, confirm denied and invalid-input behaviour before adopting it.

Correctness checks belong outside the timed method unless their cost is part of the stated operation. Their result must still be established before treating the timing as evidence for a usable alternative.

A ServiceMind-specific result requires running the protected workload under its declared conditions. The worked interpretation below uses explicitly illustrative values to teach the decision without inventing a framework result.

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
    D->>H: Repeat the same measurement
    D->>R: Explain effect and remaining trade-off
```

*Figure 31.2. A performance change is judged through behaviour and the declared timing boundary. The experiment can support retaining the original design.*

An avoidable collection or repeated resolution may be worth fixing. Removing the authorisation check would change the operation. A reusable cache may reduce work while introducing freshness requirements. Keep those consequences in the decision.

Operating complexity also has cost. A separate host adds deployment and identity work. An inbox adds retention duties. Those responsibilities cannot be expressed solely in nanoseconds, but they should be justified by the behaviour they protect.

### Exercise the misleading comparison

Imagine moving construction of the input object outside the timer for direct calls and leaving it inside for dispatch. A faster direct row would now have two explanations. Change the harness so both paths receive an already constructed input and run both with a denied caller before timing them. If the direct path returns a duration verdict while the dispatched path refuses the call, the benchmark still compares different operations. Only after the results agree does it make sense to ask what the remaining dispatch machinery costs.

Finally retain all required checks and suppose both paths meet the application's budget comfortably. Readability and consistent policy may be more valuable than the small measured difference. The useful result is a decision supported by equivalent work.

## Run, expect, break

**Run.** In the `sinew-benchmark-reference` clone from above, run the same fixture with BenchmarkDotNet's short job. It takes about two minutes: enough to check the harness, not to settle a decision.

```powershell
dotnet run -c Release --project benchmarks/Sinew.Benchmarks -- --filter "*DispatchBenchmarks*" --memory --job short
```

**Expect.** On the book's machine the baseline `'Direct: DI-resolved handler call'` took `35.31 ns` (ratio `1.00`) and `'Sinew: query, no behaviors'` took `108.08 ns` (ratio `3.06`), with no managed allocation for either. The Error column for those rows was `17.11 ns` and `33.79 ns`, and an earlier run gave a ratio of `2.85`, so three iterations show the shape of the comparison, not a number to adopt.

**Break.** Run the same command with `-c Debug`. BenchmarkDotNet prints `Assembly Sinew.Benchmarks which defines benchmarks is non-optimized` and `Please, build it in RELEASE.`, then stops without a summary table. The harness refuses to time a program you would not ship. It has no such check for the unequal setup in the exercise above, so that comparison stays your responsibility.

The next chapter changes the question from invocation cost to executable composition. Before measuring a native build, Alex must prove that it preserves the same public behaviour.

[Book contents](../CONTENTS.md) · [Previous chapter](30-reliability-security-and-production-readiness.md) · [Next chapter](32-source-generation-sinew-and-native-aot.md)
