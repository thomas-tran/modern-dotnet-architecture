# Chapter 19. Running small language models locally

**Manuscript draft · Proposed design and exercise**

The team wants to recognise “I only need it for a week” without requiring a fixed sentence. The first real model experiment should show whether it interprets that language well enough to justify running another service on the developer's machine.

## The design

Use a local inference adapter behind a feature-owned contract. Keep the model responsible for structured suggestions. A schema limits fields and types. Validation still checks that the code exists, the duration is sensible and claimed evidence appears in the input. A model that returns syntactically correct data can still misunderstand “do not create a database”.

Try Qwen3 1.7B as a candidate and compare smaller and larger variants on the same held-out data. Pin the actual model digest, prompt and inference settings. Start in a mode that returns concise structured output. Record throughput, latency and memory from the measured host. The [Ollama structured output guide](https://docs.ollama.com/capabilities/structured-outputs) describes the integration mechanism.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Analysis worker
    participant B as Model adapter
    participant C as Local inference
    participant D as Validator
    participant E as Job store
    A->>B: Analyse saved synthetic ticket
    B->>C: Prompt, allowed schema and settings
    C-->>B: Candidate response
    B->>D: Validate schema, values and evidence
    alt Valid candidate
    D->>E: Save suggestion and provenance
    else Missing or invalid
    D->>E: Save clarification or review status
    end
```

*Figure 19.1. Every model response goes through validation. Invalid or uncertain output becomes a review item.*

## Walk through the steps

1. **Pin the setup.** Record model digest, quantisation, context size, prompt version and hardware. Keep a download-free fixture for the browser demo and CI.

2. **Send the smallest input.** Supply the ticket and curated catalogue choices. Ask for a service code, duration or null, and the supporting phrase. Exclude all policy results and identity assertions from the output schema.

3. **Validate twice.** First check structure and types. Then check valid ranges, supported catalogue codes and evidence. A valid suggestion still requires normal review and authorization.

4. **Handle an outage.** Use a bounded timeout and record the reason. Send unusable suggestions to review. Keep the original request so workers or humans can recover without asking the employee to re-enter it.

5. **Compare candidates.** Use the same labelled tickets and scoring. Report p50 and p95 response time and peak memory alongside accuracy and clarification rates. Point to actual examples where a model improved or regressed.

### Review a syntactically valid mistake

```json
{
  "serviceCode": "database.dev",
  "durationDays": 7,
  "evidence": ["seven days"]
}
```

This output is structurally valid for the proposed analyser contract. If the ticket reads “seven days, no, three”, the supporting text really exists and still does not justify the answer. An exact quote check catches invented evidence. The labelled test set must catch the remaining semantic mistakes. Include this example in the comparison and decide whether a correction, abstention or review is required.

## Exercise and expected evidence

Run the comparison on rewritten dates, negations, unsupported resources and a ticket that claims approval. For each model record exact field matches, incorrect assertions, useful abstentions and operator review load. A candidate earns adoption when it improves the defined task while remaining within the chosen latency and memory budget.

## Trade-offs and limits

Model behaviour can change with quantisation, context or runtime settings. Tempering randomness does not convert a response into business authority. Local inference keeps requests on the local path only when the runner and deployment are configured accordingly. Verify the configuration and avoid putting personal information in experimental prompts.

## Carry the decision forward

Chapter 21 supplies knowledge to the analyser and keeps that knowledge inside the caller's access boundary.

[Book contents](../CONTENTS.md) · [Previous · 18. Where artificial intelligence belongs in an application](18-where-artificial-intelligence-belongs-in-an-application.md) · [Next · 20. Designing structured and deterministic AI integrations](../CONTENTS.md)
