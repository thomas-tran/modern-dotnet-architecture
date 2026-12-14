# Chapter 13. Moving from synchronous calls to asynchronous messaging

**Synchronous interaction** keeps the caller waiting for the operation's result. **Asynchronous interaction** lets execution continue after work has been handed off, with completion reported later. Neither term determines durability by itself. An awaited HTTP call can have an uncertain external result, and a background task held only in memory can disappear on restart.

A **handoff** transfers responsibility for unfinished work. In ServiceMind, approval must have a recoverable handoff to Fulfilment. This chapter follows an initially direct call, identifies where its promise breaks and derives the message boundary used in Chapter 14. The walkthrough traces the design using PostgreSQL for storage and RabbitMQ for delivery.

## Start with the simplest direct call

A direct local call is useful when an operation needs an immediate result. Requests can ask its catalogue policy whether three days is permitted and obtain the answer within the same invocation. No remote delivery or retry queue is needed for that calculation.

A resource provider is different. Allocating a database may take longer than an HTTP request budget, and the provider can accept an operation before its reply disappears. If approval waits for that reply, the browser and web process remain coupled to the provider's availability.

Consider the initial sequence.

```mermaid
sequenceDiagram
    participant P as Priya
    participant A as Requests endpoint
    participant D as Database
    participant V as Provider
    P->>A: Approve revision 2
    A->>D: Commit decision D4
    A->>V: Allocate database
    Note over A,V: Process stops or reply is lost
    P->>A: Retry after timeout
    A->>D: Find approval already recorded
```

*Figure 13.1. A committed decision survives while the direct provider call may be missing or uncertain. A retry needs evidence about the original intended operation.*

If the process stops before the provider call, nothing outside the application knows allocation is owed. If the provider accepts and the process stops before recording the result, allocation may already exist. Those are different recovery cases. A single generic retry cannot safely resolve both.

## Change the response promise

Priya needs confirmation that her decision was recorded. Maya needs to know whether the resource is usable. Give those outcomes separate state.

The approval endpoint can return accepted approval after it commits D4 and the allocation obligation. The employee view says awaiting fulfilment until the provider result is reconciled. This gives the application room to recover while preserving a truthful user experience.

**Temporal coupling** means two components must be available at the same time for work to progress. Deferred allocation reduces that coupling between approval and the provider. It introduces a new duty: the application must retain, deliver and monitor the pending work.

An in-memory fire-and-forget task does not satisfy that duty. It can release the browser quickly while losing the task on restart. A hosted background service solves execution placement, but it still needs durable work to discover.

## Choose the durable boundary

Write a small instruction containing the approved case, revision, operation identity and accepted terms. Persist it in the approval transaction. A later component reads committed instructions and delivers them to the recipient. The next chapter names that persisted outgoing record the transactional outbox.

```mermaid
flowchart LR
    HTTP[Approve operation] --> TX[Local database transaction]
    TX --> Decision[Decision D4]
    TX --> Pending[Pending instruction for O7]
    Pending --> Relay[Relay]
    Relay --> Queue[Fulfilment delivery]
    Queue --> Worker[Allocation worker]
```

*Figure 13.2. The browser waits for the local commitment. Provider work follows the durable instruction. The figure separates storage, delivery and execution responsibilities.*

A single durable jobs table can serve a local worker if that is all the application requires. RabbitMQ becomes useful when separate recipients, independent subscriptions and delivery management justify it. Explain the requirement before choosing the broker.

## Walk through the transition

1. **Name the immediate result.** Approval records Priya's decision about revision 2. The response describes that fact and pending allocation.
2. **Allocate a stable operation identity.** O7 identifies one desired allocation, even if several delivery attempts occur.
3. **Record the handoff.** D4 and the O7 instruction share one commit. Failure before commit preserves neither.
4. **Run the receiver separately.** Fulfilment consumes the instruction into a durable local job before acknowledging delivery.
5. **Execute with reconciliation.** The worker calls the provider using O7 where supported. After an uncertain response it investigates the original attempt.
6. **Publish the outcome.** Requests receives the result and checks current case state before exposing readiness.

Each step has its own timeout and owner. Propagating a browser cancellation token into a completed durable workflow does not undo a committed approval. A user cancellation is an explicit business command.

## Propagate identity and context deliberately

A deferred message needs tenant and business identity, correlation and contract metadata. It should not carry a serialised ambient HTTP request. Access tokens and session objects can expire before consumption and expose unnecessary privileges.

The receiver runs under its own workload identity and uses the trusted message scope to locate the business operation. If it needs a current eligibility verdict, it asks the owner through a permitted boundary. The original approval is historical evidence. It does not bypass current execution policy.

**Tracing** connects observations of related execution. A **span** records one bounded part of that execution, with a start and finish. The HTTP span can end after approval. Later delivery attempts have their own spans connected by message and operation identities. Keeping the web trace artificially open until a provider finishes hides the fact that separate attempts can occur.

## Design failure responses

| Situation | Public response or visible state | Recovery |
| --- | --- | --- |
| Database rejects approval before commit | Approval unconfirmed | Correct the cause and retry the authorised operation. |
| Commit confirmed, broker unavailable | Approved, awaiting fulfilment | Relay retries recorded work. |
| Consumer unavailable | Approved, work queued | Resume the named recipient. |
| Provider outcome unknown | Allocation being reconciled | Lookup by O7 or explicit operator recovery. |
| Provider definitively refuses | Actionable blocked or failed allocation | Apply policy, without erasing D4. |

A timeout means a participant stopped waiting. It cannot by itself establish whether the remote system performed an effect. Preserve that uncertainty in the state model.

## Compare costs honestly

The direct implementation has fewer components and a familiar call stack. It is appropriate for short calculations and dependencies whose immediate availability the caller genuinely requires. Deferred processing needs queues, durable state, retries and operator tooling.

The benefit for ServiceMind is that an accepted decision remains recoverable across provider outages. The cost is a period during which the user's case has progressed only partway. The interface, telemetry and support procedures must accommodate that period.

Sinew's local SendAsync stays an in-process operation. Integration-event publication and explicit message staging provide different messaging behaviours. Selecting an asynchronous method name is insufficient to choose durable delivery. [Pinned API semantics](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/docs/guide/messaging/sending-and-publishing.md)

## Budget waiting time by stage

A synchronous request can contain several different budgets: authentication, database access, provider connection, provider processing and the browser's own wait. The shortest timeout may determine what the user sees even while another component continues work.

Deferred processing gives each stage a separate budget. The approval endpoint waits for the local commit. The relay has a send budget and retry policy. The provider worker has a provider budget and reconciliation policy. Keep those reasons visible so a timeout at one boundary is not misclassified as a failure of the whole business journey.

For example, if the provider normally takes several minutes, reducing the HTTP client timeout does not speed allocation. It merely changes when the user stops waiting. A pending status with a durable operation can improve the experience because the work continues under an explicit owner.

## Choose a polling contract for the client

Once completion is deferred, the client needs a way to observe progress. A permitted status query is a straightforward starting point. Its result should identify the current business state and allowed next action. The response can also distinguish unresolved uncertainty from a definitive provider refusal.

Avoid teaching the client to retry the original allocation command whenever status is pending. Pending often means the system is already working. A retry of the original HTTP operation uses its original key to recover a result; requesting a new business attempt needs a separately authorised decision.

A push notification or streamed update can improve responsiveness, but it still needs the same authoritative read and access rules. A dropped notification should not make the case impossible to find.

## Rehearse the unsupported alternative

Suppose a developer replaces the direct provider call with Task.Run and returns immediately. Stop the host after the response, then restart. Where is the task? If its only representation lived in process memory, the application's response claimed progress it cannot recover.

Now add a durable job row but save it after approval in a second commit. Stop between commits. The approval survives without the job. Move the job insert into the approval transaction and repeat. The local dual-write gap is closed, although the external provider outcome still needs reconciliation.

This sequence is a useful teaching progression because each change answers a demonstrated failure. The broker is introduced only after the durable local obligation is understood.

## Follow a lost approval response

The database can commit while the HTTP response disappears. Priya sees a timeout even though the server has accepted her decision. A durable workflow needs to answer that ambiguity at the browser boundary as well as at the provider.

Associate the approval attempt with a client retry key in its documented scope. A **receipt** retains the result of an accepted attempt. Save the receipt with D4 and the outgoing obligations. If the browser repeats the same intention with the same key and validated input, return the authorised retained result. If the key is reused with different terms, return a conflict.

The receipt does not eliminate access checks. Priya may lose permission between the first attempt and the later lookup. The receipt lookup must follow the application's current disclosure policy. A key is an identifier for work, rather than proof that whoever possesses it may read the result.

The result should distinguish confirmed acceptance from unresolved commit uncertainty. If the database connection fails during commit, the process may need to investigate using the retry key on a new connection. It cannot reliably classify every lost connection as rollback.

## Design the status response around the next action

A **status resource** is an address the client can read to learn what happened after work was accepted. It can serve both someone who just approved a case and someone returning later from a different session. Its status describes which work is owed and what action may be appropriate.

| Visible state | Question the application can answer | Possible next action |
| --- | --- | --- |
| Awaiting review | Which current terms are ready for a reviewer? | Open the case for review. |
| Awaiting fulfilment | Did the system accept the decision and retain the allocation instruction? | Refresh status. |
| Reconciling an allocation | Could the provider already have acted? | Check the original operation. |
| Blocked | What known prerequisite prevents progress? | Supply evidence or follow the stated recovery path. |

HTTP 202 Accepted can accompany an address for checking deferred work. The committed records establish whether the business accepted it. An approval endpoint that already saved the decision may instead return that decision and its pending fulfilment state. Choose the response based on what the caller can rely on immediately.

A delayed display can suggest an action that current case state no longer permits. Recheck the case and the caller when that action is invoked. Chapter 16 shows what may lag behind the authoritative case.

## Compare three recovery histories

| History | What survives | Safe next investigation |
| --- | --- | --- |
| Process stops before approval commit | No confirmed decision or obligation | Query the retry receipt, then reattempt if absence is established. |
| Process stops after local commit | D4, receipt and outgoing work | Return the permitted receipt and resume delivery. |
| Process stops after provider acceptance | Local obligation plus possibly an external resource | Reconcile O7 using the provider's supported lookup or idempotency contract. |

The same public symptom, a timeout, appears in all three. That is why the recovery policy follows retained evidence.

1. **Select one interruption point.** Write it on the sequence before starting the experiment.
2. **List committed records.** Include the receipt, decision, outgoing message and any consumer operation.
3. **List possible external effects.** Mark uncertainty explicitly where no reply was recorded.
4. **Choose the next owner.** The web adapter resolves the receipt. The relay resolves delivery. Fulfilment resolves the provider operation.
5. **Predict the user response.** Preserve truthful pending or uncertain status until the relevant evidence exists.

This design walkthrough can be completed before a broker is installed. Its purpose is to derive the state and ownership requirements that implementation must satisfy. Later fault injection establishes whether the actual host meets those requirements.

> **Architecture insight**
>
> Keep a direct call for an immediate catalogue calculation. Use a durable handoff when the caller can accept a pending state and the application must retain work through interruption. A single worker and jobs table may satisfy that promise before there is a need for independently managed subscriptions.

## Exercise and worked reasoning

Move the failure in Figure 13.1 one instruction at a time. For every position, write which records exist and whether the provider may have acted. Identify where an automatic retry is safe and where reconciliation is required.

Then apply the design to sending a welcome email. A duplicate email can still matter, but it has a different cost from a duplicate database allocation. Choose a stable notification identity and provider behaviour appropriate to that effect. The same handoff principle applies, while the recovery policy belongs to the domain and provider.

Chapter 14 implements the local commitment and follows its relay through a broker outage.

[Book contents](../CONTENTS.md) · [Previous chapter](12-designing-event-contracts-and-integration-boundaries.md) · [Next chapter](14-reliable-messaging-with-the-transactional-outbox.md)
