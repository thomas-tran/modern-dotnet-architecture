# Chapter 32. Turn results into a capacity decision

**Manuscript draft · Proposed design and exercise**

The team can handle its planned onboarding cohort in the sandbox. It now needs to choose a deployment shape for the next training programme. The decision must account for burst size, tolerated waiting, worker privileges and the operating burden of another service.

## The design

Capacity planning links observed limits to an expected workload and recovery objective. Use experiments that resemble the proposed workload. Start with a conservative estimate, a reasoned margin and one revisit trigger. A single successful load run gives evidence at that configuration and time. Document which parameters were held constant and which could move the result.

Write the decision as a trade-off. Keeping one worker deployment may simplify rollout. Independent identities or different scaling bottlenecks may justify separating analysis or fulfilment. Costs, evidence and the people who will operate the change belong in the same record.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Product owner
    participant B as Engineering team
    participant C as Evidence
    participant D as Operations
    participant E as Decision record
    A->>B: Define cohort and completion window
    B->>C: Compare measured limits and uncertainty
    C-->>B: Workflow and recovery evidence
    B->>D: Review margin, access and operating effort
    D->>E: Record decision and revisit trigger
    E-->>A: Communicate expected service behaviour
```

*Figure 32.1. The operating decision combines a business objective with measured limits, an owner and a review trigger.*

## Walk through the steps

1. **State the expected envelope.** Describe arrival rate, task mix and allowed completion window. Account for the time spent in human review separately.

2. **Locate the measured constraint.** Use the slowest stage and the outage-drain result. Look at sustained throughput, variability and correctness. Record the test configuration.

3. **Compare feasible options.** Keep the current layout, tune concurrency, provision capacity or split a worker. Identify the new failure and operating costs for each.

4. **Record the limit you cannot prove.** Name missing cloud, identity or provider evidence. Use planning assumptions where necessary and assign an owner to test them.

5. **Define the trigger.** Specify a backlog, cost or latency condition that reopens the decision. Link the evidence and record when it was gathered.

### Draft the decision record the reader can copy

```text
Decision         Keep one worker deployment for the next cohort.
Evidence         Link the tested cohort, outage-drain run and cost assumptions.
Consequence      Accept shared scaling until the stated queue-age threshold.
Revisit when     Oldest pending age exceeds the agreed target at the planned load.
Owner            Name the team that will operate and re-test the decision.
```

This is an illustrative record, not a ServiceMind sizing recommendation. Replace the evidence and thresholds after measurement. If the resource worker needs a different identity, record that reason independently of throughput. A clean performance result cannot remove an authorisation boundary.

## Exercise and expected evidence

Write a one-page decision record for a larger cohort with the same business rules. Include baseline load, assumed growth, recovered throughput, cost and at least one competing design. State exactly what evidence would reverse the choice. Do not copy synthetic throughput into a production promise.

## Trade-offs and limits

Capacity estimates expire as workload, providers and runtime change. Keep versioned tests and runbooks with the application. Treat the published numbers as reproducible observations that inform a decision.

## Carry the decision forward

Return to the opening ticket. You can now explain whose decision ServiceMind records, what work it owes after a crash, how it verifies a provider outcome and what evidence supports its deployment.

[Previous chapter](31-failure-injection-under-load.md) · [Book contents](../CONTENTS.md)
