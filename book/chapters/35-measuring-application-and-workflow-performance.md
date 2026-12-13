# Chapter 35. Measuring application and workflow performance

**Manuscript draft · Proposed design and exercise**

A native executable looks smaller than a regular application directory in one view. Does that mean it starts sooner in a container or uses less memory under load? Those questions need controlled measurements of the same program.

## The design

Build two self-contained releases for the same target using the same SDK and source. Start cold runs from fresh processes. Report readiness at the first successful eligibility response, so an early log entry cannot hide slow initialization. For warm runs, measure latency distributions and throughput with an identical load generator. Treat image pull time as a separate deployment observation.

Set the relevant performance budget before seeing results. Native AOT may improve startup or idle memory while changing peak throughput, build time or package constraints. Decide whether the observed benefits solve an actual problem.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Experiment runner
    participant B as Fresh process
    participant C as HTTP probe
    participant D as Warm load runner
    participant E as Results
    A->>B: Launch alternating build
    C->>B: Probe real eligibility path
    B-->>C: First verified response
    C->>E: Record readiness time
    D->>B: Run fixed warm workload
    D->>E: Record percentiles, errors and throughput
```

*Figure 35.1. A fresh-process probe measures readiness. A separate load run measures warmed work.*

## Walk through the steps

1. **Fix the environment.** Use the same machine, OS and CPU or container limits. Keep files present locally for the process test. Document caches, runtime flags and any differences in artifacts.

2. **Alternate fresh starts.** Use at least the planned 30 starts per build. Rotate order to reduce changing machine conditions. Record failures and time to first useful response.

3. **Separate warm traffic.** Warm the tested route before measurement. Run fixed request mixes at 1, 16 and 64 concurrent clients. Give both runs the same duration and timeouts. Collect latency by outcome.

4. **Measure resource costs.** Report idle and peak resident memory, sustained CPU and the shipped artifact footprint, including all files used. Record publish duration separately.

5. **Review confidence.** Publish raw values and repeat if drift is large. Discuss median, tails and error rate together. Keep the least complex option that meets the stated constraints.

### Design the result sheet first

Record build type, target and source revision, process start number, timestamp of first successful response, process memory after the idle window, peak memory under load, and errors. For warm runs add client concurrency, offered rate and achieved throughput. Capture build size with the same unit of deployment. Comparing a single native executable to one JIT DLL omits the self-contained files the JIT host needs. Present readiness and warm throughput in separate figures so the reader sees which trade-off matters.

## Exercise and expected evidence

Run a pilot at one concurrency level after checking parity from Chapter 34. Confirm timestamps cover the same intervals and that the client is not saturated. Expand only after verifying the harness. Report p50, p95 and p99 with counts rather than a single “faster” claim.

## Trade-offs and limits

Cold start latency measured on a laptop cannot predict a specific cloud activation event. Environment, registry access and throttling matter. Warm throughput reflects the tested configuration. Use the benchmark as evidence for an explicit decision with a scope.

## Carry the decision forward

the working note “Onboard a cohort” expands from one HTTP call to completion of an entire onboarding workflow.

[Book contents](../CONTENTS.md) · [Previous · 34. Source generation, Sinew and Native AOT](34-source-generation-sinew-and-native-aot.md) · [Next · 36. Scaling event consumers and AI workloads](36-scaling-event-consumers-and-ai-workloads.md)
