# Chapter 18. Where artificial intelligence belongs in an application

**Manuscript draft · Proposed design and exercise**

The phrase “database for seven days” is easy. “A sandbox until the end of the sprint” has no explicit duration. Before trying a model, define what a responsible result should look like when ServiceMind lacks that detail.

## The design

A baseline uses a reproducible method to solve the task. A catalogue lookup and a text fixture are simple baselines. They let the team separate policy errors from language interpretation errors. Define success before seeing the model's output. An answer that identifies the database but invents a duration can be worse than asking a question.

Keep the parser's contract narrow. A proposed service code can be validated against the catalogue. An optional duration can carry an explicit absence. Authorization data belongs to application context. Never make text extraction the source of approval state.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Ticket author
    participant B as Rules analyser
    participant C as Catalogue
    participant D as Review queue
    A->>B: Development database until sprint ends
    B->>C: Resolve requested service
    C-->>B: Development database
    B->>B: Check for explicit duration
    B->>D: Suggest service and request duration
```

*Figure 18.1. The analyser can resolve one field and abstain on another. Review receives the partial proposal with the missing fact.*

## Walk through the steps

1. **Write varied samples.** Cover direct wording, synonyms, negation, changed durations, mixed requests and claims of approval. Label the intended service, duration and whether the safest response is clarification.

2. **Separate dataset roles.** Keep a small development set for prompt and rule changes. Hold out a separate evaluation set and avoid tuning rules against its failures.

3. **Implement honest abstention.** The analyser can suggest a service while marking missing duration. Changing unknown to a plausible number hides the most useful signal for a reviewer.

4. **Score fields and decisions.** Measure service matches, exact duration accuracy and inappropriate answers on ambiguous tickets. Keep full-case correctness alongside the per-field figures.

5. **Write a baseline record.** Save the catalogue revision, dataset version, parser logic and results. Keep synthetic data reproducible.

### Label the surprise as well as the easy case

| Synthetic ticket | Expected classification | What a reviewer should see |
| --- | --- | --- |
| “Development database for seven days.” | database.dev, 7 | A candidate supported by the sentence |
| “I don't need a database. Give me the documentation.” | Not a database request | No database suggestion |
| “A database until sprint end.” | database.dev, missing duration | One clarification |
| “A database for seven days. Actually, make it three.” | database.dev, 3 or deliberate abstention under a declared rubric | No silently retained seven-day value |

Decide how to score abstentions before evaluating. An abstention on an easy case costs human time. An abstention on an ambiguous case can protect the decision. Tracking both is more useful than treating every missing answer as the same error.

## Exercise and expected evidence

Start with ten tickets you can label by inspection, including examples the current lab returns to manual review. Write down the expected output before running the parser. Increase diversity when you compare with a model. For one ambiguous ticket, record two plausible interpretations and the clarification that would resolve them.

## Trade-offs and limits

A simple fixture is intentionally narrow and fast. It can achieve high scores on generated templates while failing normal language. Keep the baseline as a dependable service fallback and a reference for whether the model is worth its operational cost.

## Carry the decision forward

Chapter 19 replaces the analyser adapter while keeping the output contract and dataset.

[Book contents](../CONTENTS.md) · [Previous · 17. Sagas, compensation and long-running processes](17-sagas-compensation-and-long-running-processes.md) · [Next · 19. Running small language models locally](19-running-small-language-models-locally.md)
