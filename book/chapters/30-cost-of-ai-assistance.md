# Chapter 30. Measure the cost of AI assistance

**Manuscript draft · Proposed design and exercise**

A local model returns an answer in two seconds. A larger model takes six. If the smaller model repeatedly produces a plausible wrong duration, the operator may spend more time correcting it than the difference in inference time.

## The design

Measure one unit of useful work, such as a proposal a reviewer can accept without correcting its service or duration. Capture accuracy and abstention alongside compute and review effort. A fixture establishes application overhead. A rules baseline establishes how much the model adds. Live models add latency, memory or provider charges and may change reviewer workload.

Segment the timeline so queue delay, inference, validation and human review remain visible. Count retries and invalid outputs. A provider retry can consume time or money even if no usable answer survives.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Evaluation runner
    participant B as Job queue
    participant C as Model adapter
    participant D as Validator
    participant E as Review log
    A->>B: Submit versioned held-out tickets
    B->>C: Record start and run inference
    C-->>D: Candidate, latency and usage
    D->>E: Record correct draft, correction or abstention
    A->>E: Compare cost per usable proposal
```

*Figure 30.1. The evaluation tracks costs on calls and measures usefulness at the accepted proposal boundary.*

## Walk through the steps

1. **Define useful output.** Write criteria before running. Require correct critical fields and explicit clarification when a request is missing information.

2. **Time each boundary.** Record queue arrival, worker start, response and validation outcome. Human feedback belongs to a separate measure.

3. **Account for unsuccessful calls.** Count timeouts, retries and invalid output. For hosted models record reported usage and rates. For local models record hardware, runtime and resource consumption.

4. **Compare the baselines.** Use the same dataset and fixed catalogue revision. Measure corrections and incorrect confident answers alongside raw accuracy.

5. **Select for the task.** Find the smallest configuration that meets the accepted quality and latency objectives. Keep a manual path and publish representative failures.

### Use a denominator the reviewer cares about

If an experiment spends $10 and produces 100 outputs, dividing by 100 describes output cost. If 40 outputs need substantial corrections, dividing the same cost by 60 describes cost per usable draft before human effort. Those numbers answer different questions. Keep a correction log and document which errors the reviewer can fix easily. Never credit a model with an approval or a valid authority decision just because it wrote polished text.

## Exercise and expected evidence

Compare rules, a small local model and a larger candidate on the same labelled decisions. Calculate successful usable drafts per minute and compute cost per usable draft where you have the data. Leave unmeasured human effort or local energy cost explicit rather than filling it with a guess.

## Trade-offs and limits

Local resources can still have real cost. Hosted rates, model versions and usage can change. Re-evaluate when workload or prompts change. Report uncertain measurements and synthetic-fixture limits.

## Carry the decision forward

Chapter 31 asks what happens when an overloaded system loses a dependency during active intake.

[Previous chapter](29-scale-consumers.md) · [Book contents](../CONTENTS.md) · [Next chapter](31-failure-injection-under-load.md)
