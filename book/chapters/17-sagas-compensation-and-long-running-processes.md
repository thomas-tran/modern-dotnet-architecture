# Chapter 17. Sagas, compensation and long-running processes

**Manuscript draft · Proposed design and exercise**

Maya cancels R42 before O7 finishes. The fulfilment simulator later reports that the requested database exists. The reply is authentic and has a new message ID. Deduplication cannot answer whether the service should expose the database.

## The design

ServiceMind needs a durable state machine for the operation. A guard can permit a success transition only when the expected operation is still pending and the approved request is active. When cancellation wins, preserve the provider result and request cleanup of the exact resource that operation created. Compensation is another business action, with its own failure and retries.

Start with a guarded transition when one owner can coordinate the decision. Use a persisted saga when coordinating several independent steps, timeouts and responses earns a durable process coordinator. Keep long human review in the request model. A timeout tells the coordinator how long it waited, and provider confirmation tells it what happened.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Employee
    participant B as Requests
    participant C as Coordinator
    participant D as Provider
    C->>D: Begin operation O7
    A->>B: Cancel R42
    B->>C: Cancel pending operation O7
    C->>C: Persist cancellation
    D-->>C: Late success with resource Ref7
    C->>C: Keep cancellation and stage targeted cleanup
    C->>D: Release Ref7 for O7
    D-->>C: Confirm cleanup
```

*Figure 17.1. A valid success for a cancelled operation creates targeted cleanup and leaves the request cancelled.*

## Walk through the steps

1. **Give each attempt an identity.** Choose a request ID for the case and operation ID for the intended provider action. If the business creates a replacement, allocate a different operation ID.

2. **Record cancellation first.** Make the cancellation conditional on governing state. Preserve the old approved terms and trace of the outstanding operation.

3. **Classify the reply.** Match the reply to the tenant and O7. A success for the cancelled operation creates cleanup instead of activation. Replies with missing references need investigation.

4. **Persist compensation.** Stage cleanup for Ref7 and record its pending state together. Use a stable compensation key. Confirm the provider can operate on that exact reference rather than a reusable name.

5. **Track the unresolved case.** If cleanup fails, keep the case visible to an operator and retry within policy. A closed request can still have outstanding provider work.

### Record the state before announcing the outcome

| Current state | Message | Guarded outcome |
| --- | --- | --- |
| Pending O7 | Success for O7 | Record the resource and activate if the approved terms are still current |
| Cancelled O7 | Success for O7 | Preserve cancellation and request cleanup of the exact reference |
| New O8 pending | Old success for O7 | Handle O7 independently and leave O8 intact |
| Cleanup pending | Cleanup completion | Close the cleanup only when the reference and operation match |

Write this table before selecting a coordinator. A persisted saga can coordinate the events and timeout, but the state guards explain the actual business outcome. A repeated compensation attempt must retain the same cleanup identity.

## Exercise and expected evidence

Deliver success before cancellation, cancellation before success, and a duplicate late success. Add replacement O8 and show Ref8 remains untouched. Simulate cleanup failure and require a visible pending or stalled status, never a premature completion. The [upstream saga tests](https://github.com/thomas-tran/sinew/tree/v1.0.0-rc.2/tests/Sinew.Messaging.Tests/Checkout) illustrate related late-reply cases in another domain.

## Trade-offs and limits

A timeout should not be the sole basis for deleting a resource. When provider state is uncertain, reconcile first. A saga can track a deadline and decide which command to send. It cannot make provider operations reversible or eliminate the need for a human recovery path.

## Carry the decision forward

Part IV adds language assistance while preserving the same rules about authority and work owed.

[Book contents](../CONTENTS.md) · [Previous · 16. Eventual consistency and distributed workflows](../CONTENTS.md) · [Next · 18. Where artificial intelligence belongs in an application](18-where-artificial-intelligence-belongs-in-an-application.md)
