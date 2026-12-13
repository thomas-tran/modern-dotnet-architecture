# Chapter 11. Thinking in commands, queries and events

**Manuscript draft · Proposed design and exercise**

Priya has approved R42. Notifications should inform Maya, and Fulfilment should obtain a sandbox database. A message named `ProcessRequest` gives both consumers the same vague instruction. If the provider starts work from two paths, Maya may get two resources.

## The design

A command expresses an intention and has an accountable recipient. `FulfilRequest` asks Fulfilment to execute one approved operation. A fact such as `RequestApproved` describes a durable decision. Several consumers may observe it and make independent choices, such as displaying an audit entry or sending a notification.

An in-process domain event can help code inside Requests express something that happened. An integration event crosses a module boundary and deserves an explicit contract. Expose the fields consumers need. Keep private notes and raw ticket text in the owning module.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Requests
    participant B as Outbox relay
    participant C as Fulfilment
    participant D as Notifications
    A->>A: Commit approval and outgoing records
    B->>A: Claim committed records
    B->>C: FulfilRequest for O7
    B->>D: RequestApproved for revision 1
    C-->>A: Report result for O7
```

*Figure 11.1. Only the directed command begins provisioning. The approval fact can support separate reactions.*

## Walk through the steps

1. **Name the intention.** Use the imperative for the work, and name the completed decision in the past tense. Ask who would investigate a failed command.

2. **Choose a transport shape.** Route the command to one logical recipient. Publish the fact on a channel with an independent subscription for each reacting module.

3. **Write a small contract.** Include business IDs, revision and operation ID where required. Define versioning and optional fields. Add an envelope message ID and correlation information through the messaging boundary.

4. **Stage from committed intent.** Persist outgoing records when the decision commits. Prevent other components from reading a tentative domain event and acting before the transaction finishes.

5. **Test the reactions.** Supply the same approval fact to two independent consumer fixtures. Verify only the command consumer initiates provider work.

### Read a contract from the consumer's point of view

```text
FulfilRequest
  request R42, approved revision 1, operation O7
  target owner: Fulfilment

RequestApproved
  request R42, approved revision 1, decision timestamp
  observers: Notifications, audit projection
```

These are proposed payload sketches. A transport message ID belongs to the envelope. Keep the operation ID stable when the same instruction is retried. If an observer later needs a privacy-sensitive detail, prefer a scoped lookup or a separate contract with documented recipients. Adding the complete ticket to the approval fact changes disclosure for every consumer.

## Exercise and expected evidence

Draw a consumer map for `RequestApproved`, `FulfilRequest` and `ResourceProvisioned`. For each, ask what happens if there are zero consumers, one consumer or a redelivery. Include a contract test in which an older consumer ignores a newly added optional field.

## Trade-offs and limits

Direct calls are appropriate when the caller needs a result immediately and can tolerate shared availability. Durable messages help when the recipient can act later. They introduce delivery lag, version management and an operator recovery responsibility.

## Carry the decision forward

Chapter 14 shows how the command survives an outage that starts before publication.

[Book contents](../CONTENTS.md) · [Previous · 10. Modelling business rules, approvals and concurrency](10-modelling-business-rules-approvals-and-concurrency.md) · [Next · 12. Designing event contracts and integration boundaries](../CONTENTS.md)
