# Chapter 33. Understanding the cost of application architecture

**Manuscript draft · Proposed design and exercise**

An engineer asks whether adding Sinew makes every eligibility call meaningfully slower. A full request passes through the web host and serialisation. That measurement cannot isolate the cost of resolving and invoking a typed handler.

## The design

Start with a microbenchmark. Resolve a direct handler and compare it with dispatching the same message through Sinew. Hold lifetimes, authentication facts, dependency scope and result work constant. A benchmark that times an authorisation pipeline against a direct call without equivalent checks measures a useful whole-path difference, but cannot attribute it all to dispatch.

The existing upstream [dispatch benchmarks](https://github.com/thomas-tran/sinew/tree/v1.0.0-rc.2/benchmarks) provide a reference harness. Use the same published package version and document whether handlers complete synchronously, whether messages are preallocated and whether behaviour instances are created in the timed path.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Benchmark harness
    participant B as DI scope
    participant C as Direct path
    participant D as Sinew path
    participant E as Eligibility rule
    A->>B: Prepare equivalent scope and input
    A->>C: Invoke handler in baseline iteration
    C->>E: Evaluate same rule
    A->>D: Dispatch in comparison iteration
    D->>E: Invoke handler under equivalent conditions
    A->>A: Report time and allocations
```

*Figure 33.1. Both paths reach the same rule. Scope preparation stays explicit and the timing boundary remains small.*

## Walk through the steps

1. **State the comparison.** Choose a pure handler and a controlled dispatch path. Add a second comparison with access or behaviours so readers see the practical configuration separately.

2. **Standardise setup.** Fix SDK, runtime, machine, package version, process settings and input. Specify whether DI resolution is included. Reuse the same validated input and observe the returned value.

3. **Warm and repeat.** Run standard BenchmarkDotNet iterations and record variance. Keep storage, transport and inference outside the microbenchmark.

4. **Report both dimensions.** Show time and allocated bytes per call along with direct-call baseline and raw summaries. Avoid precision that the run-to-run variability does not support.

5. **Interpret only the measured question.** An allocation reduction on the warm in-process path informs library choices. A web app with database contention may see little change in its end-to-end response time.

### Compare cases without bundling costs

| Measurement case | Included in the timed region |
| --- | --- |
| Direct handler | The same pre-resolved handler and input |
| Generated dispatch | Dispatch resolution and invocation on the same scoped workload |
| Protected operation | Equivalent access checks and work on each compared path |

Write the inclusion rules in the report. If reading a caller context allocates on one path and an equivalent direct comparison caches that context outside the timed region, the result still describes those two configurations. It does not isolate the dispatcher. Repeat with matched boundaries before attributing the difference.

## Exercise and expected evidence

Outline three cases: direct call, dispatch with no extra behaviour, and dispatch with an equivalent access path. State exactly which operation each job times. Reproduce the upstream baseline and publish new ServiceMind results only after running the chosen fixture.

## Trade-offs and limits

A microbenchmark describes a particular workload and runtime. It cannot establish network throughput, model speed, cold starts or application capacity. Treat those as separate measurements.

## Carry the decision forward

Chapter 34 checks whether the same feature can be published to native code.

[Book contents](../CONTENTS.md) · [Previous · 32. Reliability, security and production readiness](32-reliability-security-and-production-readiness.md) · [Next · 34. Source generation, Sinew and Native AOT](34-source-generation-sinew-and-native-aot.md)
