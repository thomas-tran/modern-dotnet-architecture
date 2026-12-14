# Chapter 33. Understanding the cost of application architecture

**Performance engineering** measures the cost of meeting an application's requirements. A **baseline** is a comparable starting implementation. A **microbenchmark** isolates a small operation, while an **end-to-end benchmark** includes a user or business journey. **Allocation** measures managed memory allocated during work; it differs from total process memory.

Architecture adds mechanisms with real cost: authorisation, validation, mapping, persistence and delivery. The question is whether each cost is justified and where it matters. ServiceMind needs evidence about dispatch separately from provider and model latency.

This chapter defines the comparison. It provides no new measured claim that Sinew is faster than an alternative. The pinned upstream harness is a reference for constructing the ServiceMind experiment.

## Build a cost model for the actual path

An **allocation** reserves memory for an object or buffer. **Garbage collection** reclaims managed memory that is no longer reachable. Allocation counts help explain runtime work, but bytes allocated by a process are different from the total memory that process retains.

**Dependency injection**, or DI, supplies a component's collaborators through configured registrations. Resolving a handler through a container can have a different cost from calling an already constructed object. **Setup** is work performed before the timed measurement. State which registrations, resolutions and inputs are in setup.

For the eligibility path, a useful cost model names HTTP handling, input binding, caller establishment, dispatch, access checks, the duration rule and response serialisation. A microbenchmark can isolate dispatch. An HTTP benchmark includes more of the path. Neither automatically measures the delayed provider workflow.

## Name the measured operation

A direct call to EligibilityHandler performs the catalogue calculation. Dispatch through Sinew can also read caller context and apply configured access checks. Comparing them without equivalent work answers “what do these two paths cost?” but cannot attribute the whole difference to dispatch.

Use separate cases for pure invocation overhead and the practical protected operation. Include dependency-resolution scope and object creation consistently. Observe the result so the compiler cannot remove unused work.

```mermaid
flowchart LR
    Input[Same prevalidated input] --> Direct[Direct handler path]
    Input --> Dispatch[Generated dispatch path]
    Direct --> Rule[Same duration rule]
    Dispatch --> Rule
    Caller[Equivalent caller and checks] --> Direct
    Caller --> Dispatch
```

*Figure 33.1. A matched practical comparison includes equivalent authority work. A smaller invocation-only comparison should state explicitly which checks are outside its timed region.*

A benchmark report needs SDK, runtime, architecture, package version, source revision, hardware and configuration. It also needs the timed boundary. A number without those details is hard to reproduce or apply.

## Explain units and distributions

Elapsed time per operation can be expressed in nanoseconds or microseconds for a small in-process path. Allocated bytes per operation describe one aspect of garbage-collection pressure. Neither value establishes whole-application throughput.

Report central values with variability and sample information. A small difference below run-to-run noise is weak evidence for a design decision. Ratios are useful when both baseline and comparison include the same responsibilities.

For HTTP workloads, use latency distributions and error counts. A mean hides slow tails. Failed and timed-out calls must remain part of the result rather than disappearing from the sample.

## Use a suitable harness

BenchmarkDotNet manages warmup, repeated measurements and runtime reporting. Run Release builds without an attached debugger, consume returned values and control background activity. Its guidance also cautions against transferring results to untested environments. [BenchmarkDotNet good practices](https://benchmarkdotnet.org/articles/guides/good-practices.html)

The pinned Sinew benchmarks identify existing cases and methodology. Reproduce those before designing ServiceMind-specific variants. Do not copy an upstream number into the book as a result of this application's workload. [Pinned benchmark source](https://github.com/thomas-tran/sinew/tree/v1.0.0-rc.2/benchmarks)

## Walk the dispatch experiment

```mermaid
sequenceDiagram
    participant A as Author
    participant H as Harness
    participant D as Direct path
    participant S as Sinew path
    A->>H: Fix source, runtime and case definitions
    H->>D: Warm and measure equivalent work
    H->>S: Warm and measure equivalent work
    H-->>A: Timing, allocation and variability
    A->>A: Interpret against application budget
```

*Figure 33.2. The harness compares declared boundaries. Interpretation follows the measured question rather than a framework preference.*

1. **Choose a rule and input.** Keep database, broker and model calls outside the invocation microbenchmark.
2. **Define setup.** State whether message creation, DI resolution and caller construction occur inside or outside timing.
3. **Match work.** Add equivalent policy evaluation to the protected comparison.
4. **Run the harness.** Preserve raw summaries and environment details.
5. **Repeat for stability.** Investigate drift before attributing a difference.
6. **Inspect allocations.** Identify which setup or behaviour creates them rather than assuming every byte is dispatcher overhead.
7. **Relate the result to a budget.** Ask whether the measured contribution matters beside the operation's other costs.

## Avoid false equivalence

A synchronous completed ValueTask differs from a handler that genuinely awaits I/O. An event with several subscribers differs from a single query. Preallocated input differs from constructing input on every call.

Likewise, an authorisation-free route differs from the existing protected CheckEligibility query. Reporting it as the production path would conceal meaningful work. Keep configuration and inclusion rules beside the result table.

A benchmark can also move work outside timing accidentally. If one path reuses a service resolved in setup and the other resolves it on every invocation, the report measures that lifetime difference. That may be relevant, but the interpretation must say so.

## Consider the architectural trade-off

A small overhead can buy a visible contract, consistent checks and easier review. A larger overhead may justify examining lifetimes or an unnecessary behaviour. Measure before changing an access boundary.

The correct response to a performance result may be to reduce database contention or queue delay rather than remove dispatch. End-to-end traces and workload tests identify whether the microbenchmark concerns a meaningful bottleneck.

Keep correctness checks separate from timing. A fast path that returns the wrong duration, omits authorisation or repeats an allocation does not satisfy the same operation.

## Read an allocation result in context

Managed allocated bytes describe objects created during the timed work. They do not directly describe the application's retained heap, native allocations, socket buffers or model memory.

A path can allocate fewer managed bytes while using a larger process footprint because of different runtime or dependency behaviour. Conversely, an allocation visible in a microbenchmark may be insignificant beside database result materialisation in the real request.

Trace the allocation to a responsibility before changing it. An avoidable per-call collection in a hot path may be worth fixing. Removing an authorisation result object without preserving equivalent behaviour changes the comparison.

## Keep performance changes reviewable

Make one measured change at a time and retain correctness cases. If a refactor changes message lifetimes, caller context or serialiser configuration, repeat the public contract before timing it.

Record the source revision associated with raw benchmark output. A result file saved after several untracked edits cannot reliably explain which implementation produced the number.

The eventual book report should show both the result and its decision consequence. If both paths meet the workload budget comfortably, readability and consistency may dominate the choice. If a measured overhead is significant, investigate its specific cause rather than treating a framework name as the explanation.

## Use the experiment that answers the decision

A direct invocation and a dispatched invocation can compare dispatch overhead if they run the same rule and measure the same input setup. This helps when choosing how to call a hot, in-process operation. It does not answer the cost of serving a protected endpoint.

For that second question, match access checks, request decoding and the returned contract. Include one caller that is denied and one that reaches the rule. If one implementation skips a check, the two timings describe different work.

Finally compare the observed difference with the user-facing budget. A small saving on a calculation may matter in a high-volume read loop. An allocation waiting on a provider or a person needs measurements of those stages first. This distinction also prevents a benchmark result for Sinew dispatch from being mistaken for an onboarding throughput result.

## Walk a result from raw observation to a decision

1. **Name the boundary.** Write down the measured start and finish, including whether input construction is timed.
2. **Inspect correctness.** Both paths must return the expected eligibility result for the selected input.
3. **Inspect setup.** Match object lifetimes and explain intentionally excluded work.
4. **Run several measurements.** Preserve distributions and environment, rather than one attractive duration.
5. **Investigate allocation.** Identify which object or branch accounts for observed memory work.
6. **Relate the cost to the operation.** Compare it with the endpoint's relevant budget and other components.
7. **Decide whether to change anything.** Keep readability, authority and runtime compatibility in the decision.

There are no framework speed results in this chapter. These steps specify what evidence a future benchmark must produce.

## Avoid summing incomparable percentiles

The 95th-percentile time for HTTP handling plus the 95th-percentile time for a database call does not generally equal the end-to-end 95th percentile. The slow observations may belong to different requests. Correlation between stages matters.

Use per-operation timing or appropriately linked observations to explain the total path. Component benchmarks help locate costs. End-to-end measurements establish what a client experiences under the stated load.

The same distinction applies to AI. A warmed inference measurement excludes queue wait and model loading unless deliberately included. A fast local inference result can coexist with a slow employee experience if analysis waits behind a backlog.

## Evaluate complexity as an operating cost

A separate host can isolate resources while adding deployment, identity and recovery duties. A generated dispatcher can reduce handwritten wiring while adding generated-source inspection to diagnosis. A retained inbox protects effects while consuming storage and requiring retention policy.

Those costs are real but not interchangeable with nanoseconds per call. Record which requirement each mechanism satisfies and whether that benefit remains useful. Performance engineering improves an established responsibility. Removing an authority or durability check to lower a number changes the responsibility being measured.

## Exercise and worked reasoning

Write the timed boundary for three cases: direct pure handler, generated invocation and protected operation. List every object created and check executed. Then identify one setup choice that could distort the comparison.

Finally, suppose dispatch adds a small measured fraction to an operation dominated by a two-second model call. Explain what that measurement supports and what it cannot improve. Chapter 34 examines a different runtime question: whether the feature can be published with Native AOT and retain its behaviour.

[Book contents](../CONTENTS.md) · [Previous chapter](32-reliability-security-and-production-readiness.md) · [Next chapter](34-source-generation-sinew-and-native-aot.md)
