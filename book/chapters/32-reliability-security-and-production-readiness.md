# Chapter 32. Reliability, security and production readiness

**Manuscript draft · Proposed design and exercise**

The Azure lab runs correctly. The team still has to decide whether to keep a replica active overnight, separate provisioning workers, and retain telemetry for an extended period. A diagram of components tells you what exists. It does not answer how much waiting or exposure the users can accept.

## The design

A service objective should describe an outcome that matters to a reader or operator. Use first successful response for request intake, approved-to-ready latency for fulfilment and oldest pending age for early warning. Report latency separately from availability and data-loss tolerance. A single healthy process cannot prove that the complete service meets an objective.

Translate the design into cost drivers. Database compute and backup, broker capacity, worker uptime, model calls and telemetry can dominate in different usage patterns. A documented estimate should name the region, rates, date and assumptions. Keep measured sandbox usage separate from projected production loads.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Product owner
    participant B as Operator
    participant C as Telemetry
    participant D as Architecture review
    A->>B: Agree response and recovery targets
    B->>C: Gather healthy and outage observations
    C-->>B: Latency, backlog age, costs and failures
    B->>D: Compare observed limits to objectives
    D-->>A: Keep current layout or change a boundary
```

*Figure 32.1. The service objectives and observations give the architecture decision a measurable trigger.*

## Walk through the steps

1. **Choose the important journeys.** List submission, approval, fulfilment and recovery. Define measurement start and finish for each. Never hide the time waiting for a person inside a machine throughput figure.

2. **Attribute resource use.** Measure idle and active replicas, broker load and latency, database saturation and model output. Record cost assumptions without presenting a hypothetical figure as a bill.

3. **Map failure domains.** Draw which components fail together. Trace one worker outage and one database outage. Name the team responsible for restoring each boundary.

4. **Compare a concrete change.** A privilege boundary may justify a separate provisioning worker. Independent scaling may justify isolating analysis. Evaluate added operations, telemetry, and rollback costs as well.

5. **Record the decision.** Write a short record with the evidence, the selected trade-off and a threshold that would make the team revisit it.

### Write a service objective with a measurement boundary

“Fast onboarding” is too vague to test. State a target such as “most approved simulator requests reach a ready or clearly actionable state within a defined window under the documented cohort.” Start timing at the approval commit. Stop when the state is visible to the employee. Separately record requests waiting on human review and resource-provider replies. Choose numeric targets with the team before running the experiment. Link deployment and cost estimates to the same stated window and workload.

## Exercise and expected evidence

Build a one-page operating review with each flow's measurement, budget and owner. Write two projections for steady and burst usage. Include redundant services and telemetry in both. Explicitly leave blank any numbers the sandbox could not establish.

## Trade-offs and limits

A disposable sandbox can establish connectivity and behaviour under a scripted failure. It cannot establish the production load envelope. Requirements for multi-region recovery, data residency and regulated credentials require a separate review before adoption.

## Carry the decision forward

Part VII isolates runtime performance and workflow throughput so the review can use evidence from both.

[Book contents](../CONTENTS.md) · [Previous · 31. Observability, diagnostics and operational recovery](31-observability-diagnostics-and-operational-recovery.md) · [Next · 33. Understanding the cost of application architecture](33-understanding-the-cost-of-application-architecture.md)
