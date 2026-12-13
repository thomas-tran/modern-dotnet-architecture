# Chapter 28. Onboard a cohort

**Manuscript draft · Proposed design and exercise**

A graduate hiring programme starts on Monday. Thousands of submitted forms can succeed quickly while none of the required follow-up tasks are delivered. Measuring intake alone would miss the unfinished work.

## The design

Generate deterministic cohorts of 10, 100, 1,000 and 10,000 synthetic starters. Give each case a documented mix of five tasks. With automated approval fixtures and a simulated provider the exercise can measure system throughput without measuring human review or inference. Define completion from required business outcomes. Count terminal failure separately from successful completion.

Track intake, waiting, active work and the observable provider result using stable IDs. Keep command and job counts alongside cases because a case can fan out to several downstream operations.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Load generator
    participant B as Requests
    participant C as Relay and broker
    participant D as Workers
    participant E as Case audit
    A->>B: Submit cohort with unique case identities
    B->>B: Apply scripted decisions
    B->>C: Stage and deliver task commands
    C->>D: Hand out pending work
    D->>E: Record task outcome for each operation
    A->>E: Compare expected and completed cases
```

*Figure 28.1. A case completes only after its required operations are accounted for.*

## Walk through the steps

1. **Generate repeatable data.** Seed names, tenant distribution, task mix and submission rate. Keep synthetic records stable across runs so capacity comparisons use the same work.

2. **Separate acceptance and completion.** Measure when a case is stored and when all required tasks reach the chosen result. Report pending and rejected cases explicitly.

3. **Observe every queue.** Record oldest pending age and backlog per stage. Average CPU across the system can hide a single full consumer or a database lock bottleneck.

4. **Verify effects.** Check each logical task ID in the provider simulator. A duplicate delivery is expected in some runs. An unintended duplicate operation is a failure.

5. **Grow in stages.** Run small cohorts first to check accounting. Increase load until it meets your objective or a resource becomes saturated. Record what refused, slowed or accumulated.

### Reconcile a ten-case dry run

Ten synthetic starters each require five tasks. If 49 tasks succeed and one fails, the total may represent nine successful cases and one incomplete case. If a duplicate delivery yields an extra completed task record, a total of 50 can still conceal a missing case. Group by expected task ID and case. Record missing, repeated and intentionally skipped outcomes individually before converting results to cases per minute. This check should run at every cohort size.

## Exercise and expected evidence

For a ten-case dry run, account for every one of 50 tasks. Add a known failure and classify its case correctly. Then repeat known arrival rates for larger cohorts and publish successful cases per minute alongside latency, queue age and incomplete work.

## Trade-offs and limits

Deterministic analysis and a simulator keep results repeatable. They omit real model and provider latency. Report the number of tasks, operation durations and simulated failure rate so another reader can judge what the experiment represents.

## Carry the decision forward

Chapter 29 tests whether adding consumers makes progress faster while preserving ownership and order.

[Previous chapter](27-jit-aot-comparison.md) · [Book contents](../CONTENTS.md) · [Next chapter](29-scale-consumers.md)
