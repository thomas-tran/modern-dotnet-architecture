# Chapter 13. Moving from synchronous calls to asynchronous messaging

Priya has reopened Maya's request and approved the three-day terms in revision 2. Requests saves that approval as decision D4. Alex's first implementation then calls the database provider and waits for the result before replying to her browser.

On a quiet development machine that sequence seems convenient. The page can show the resource immediately. Now disconnect the provider. Priya waits, the page times out and she does not know whether to approve again. The application has one recorded decision, but the browser has no answer and Maya has no database.

Before choosing a queue, decide what each person is waiting for. Priya needs to know whether her decision was recorded. Maya needs to know when the database is available. Those are different results. This chapter develops the HTTP and recovery contract that separates them. The onboarding demo implements this contract over PostgreSQL and RabbitMQ. Its production verification script stops the broker after an approval and checks that the decision is retained and delivered later. Chapter 14 provides a smaller executable model of the local commitment.

## Identify the work that must finish before the reply

A **synchronous interaction** keeps a caller waiting for the result of an operation. A **direct call** can be synchronous even if its implementation uses C# `await` to avoid occupying a thread while waiting. A **deferred interaction** hands off work whose result will be reported later. An asynchronous method alone says nothing about whether unfinished work survives a process restart.

Keep the catalogue calculation direct. Given a known resource and duration, Requests can evaluate the rule immediately. There is no independent participant to wake tomorrow. The provider is a different dependency. It can accept an allocation, continue working after the connection closes and finish while ServiceMind is unavailable.

Follow the first implementation from top to bottom.

```mermaid
sequenceDiagram
    accTitle: Figure 13.1
    accDescr: The database first commits D4. Interruption A happens before Requests calls the provider. Interruption B happens after the provider allocates, before Requests records the reply. In both histories the browser can lose its response.
    participant P as Priya's browser
    participant R as Requests endpoint
    participant D as Requests database
    participant V as Database provider
    P->>R: Approve R42 revision 2
    R->>D: Commit decision D4
    D-->>R: Decision committed
    Note over R,V: Interruption A before provider call
    R->>V: Create database
    V->>V: Allocate resource
    Note over R,V: Interruption B before reply is recorded
    R-->>P: Reply if the request is still connected
```

*Figure 13.1. The same browser timeout can hide two different histories. At A the provider has not been called. At B an external resource may already exist.*

Ask what another process can learn after interruption A. It can find D4. If the only instruction to allocate lived in the stopped handler, it cannot recover that particular work without reconstructing it. At B, blindly sending another creation request can repeat an effect that already happened.

**Temporal coupling** means progress requires participants to be available together. The direct design couples approval confirmation to the provider. A deferred design can remove that dependency, but it must retain a **handoff**, a record transferring responsibility for unfinished work. Otherwise it only changes how quickly the browser loses track of the operation.

A single application with a durable jobs table may provide that handoff. A broker becomes useful when work needs separately operated consumers and independent subscriptions. Chapters 11 and 12 established those recipients and contracts. The immediate design requirement here is durable intent.

## Change the browser contract

Choose a narrow promise for approval. After ServiceMind confirms D4, it has saved Priya's decision about revision 2 and the obligation to fulfil it. It has not promised that a database already exists.

For this endpoint, return the committed decision and the address of the case. The following exchange is an application contract to implement. Tenant and reviewer come from trusted caller context. They are absent from the body because the browser cannot assign its own authority.

```http
POST /requests/R42/approval HTTP/1.1
Content-Type: application/json
Idempotency-Key: approve-r42

{"expectedRevision":2}
```

```http
HTTP/1.1 200 OK
Content-Type: application/json

{"requestId":"R42","decisionId":"D4","reviewRevision":2,
 "state":"awaiting-fulfilment","statusUrl":"/requests/R42"}
```

The storage lessons call the saved case state `approved`. This API presents that phase as `awaiting-fulfilment` to explain what Maya is waiting for. Requests owns the mapping from accepted records to public status. Neither name establishes that the provider has completed allocation.

HTTP 200 describes the completed approval operation. Its body names the work still pending. Another API could accept an approval job and return HTTP 202 with a status address, but it would need to explain whether review itself had occurred. Pick one meaning and test it. This design confirms the decision before replying.

A **status resource** is an address the caller can read to inspect subsequent progress. Maya and Priya may receive different permitted projections from the same case. Neither needs an outgoing message identifier to understand what to do next.

| Observed state | What the application knows | Useful action |
| --- | --- | --- |
| Awaiting review | Current terms need an authorised decision. | Open the terms for review. |
| Awaiting fulfilment | The decision and allocation obligation are recorded. | Read status again later. |
| Reconciling allocation | A provider attempt may have succeeded. | Let the owner investigate the original operation. |
| Blocked | A known prerequisite or definitive refusal prevents progress. | Follow the stated correction or review path. |
| Ready | Requests accepted an identifiable resource outcome under current case policy. | Use the resource through the permitted access path. |

Polling this address is a reasonable first interface. A notification can later reduce how often the browser polls, but losing a notification must not make the case undiscoverable. Recheck permission whenever the address is read.

## Recover a reply that never reached Priya

Priya clicks Approve and loses Wi-Fi. She has the same blank screen whether Requests committed one millisecond before the disconnect or never received her click. Reopening the page helps her see current state, but the browser also needs a precise answer to “What happened to my attempt?” Give that attempt an identity before sending it. A retry can then ask Requests for the outcome of the same intention. A second click with changed terms is a different question.

An **idempotency key** identifies one intended client operation within a defined scope. A **receipt** stores its committed result. Bind the receipt to the tenant, authenticated caller, operation and key. Also retain a **fingerprint**, a stable representation of the validated input. For approval that input includes the case and expected revision.

The fingerprint should describe the accepted fields. Raw JSON whitespace and property order do not change Priya's intention. A different expected revision does. A key has no authority of its own, so receipt recovery still checks what the current caller may see.

```mermaid
sequenceDiagram
    accTitle: Figure 13.2
    accDescr: Requests commits D4, a receipt and the allocation obligation. The browser misses the response and repeats the original key and revision. Requests checks current access and compares the saved receipt's fingerprint before returning D4.
    participant P as Priya's browser
    participant R as Requests
    participant D as Requests database
    P->>R: Approve revision 2 using approve-r42
    R->>D: Begin and guard current review
    R->>D: Save D4, receipt and allocation obligation
    R->>D: Commit
    Note over P,R: Response disappears
    P->>R: Repeat same key and revision
    R->>R: Check current access
    R->>D: Read receipt and compare validated input
    D-->>R: Original D4 and matching fingerprint
    R-->>P: Return permitted committed result
```

*Figure 13.2. The second HTTP request recovers a result. It does not ask the provider for a second database or create another approval.*

Walk the implementation in order.

1. **Establish the actor and resource scope.** Resolve the authenticated reviewer and tenant. Check permitted access before revealing whether a receipt or case exists.
2. **Inspect the scoped retry key.** If a receipt exists, compare its validated-input fingerprint. Return the permitted original result when it matches. Reject reuse with different terms.
3. **Begin the acceptance transaction.** Check reviewer assignment and guard pending revision 2 as developed in Chapter 10.
4. **Save the decision and its consequences.** Record D4, the receipt and the allocation obligation together. Use database constraints so simultaneous first attempts cannot both claim the same scoped key.
5. **Return after the commit succeeds.** A failure before commit leaves no accepted receipt. A lost commit response requires investigation on a new connection using the same key.
6. **Resolve the repeat.** A competing insert may have to wait for the first transaction. After rollback or conflict, look up its outcome rather than inventing a second decision.

The durable model in Chapter 14 fixes the actor and case so the receipt relationship is easy to inspect. The application adapter must supply the complete identity scope and access checks.

## Trace an approval without holding the web request open

Give the allocation its own identity O7. Delivery attempts can repeat while O7 continues to name the same intended resource. The worker records that operation and later reports a provider outcome. Requests checks the current case before showing availability.

At each boundary, someone has a different question to answer.

| Participant | Question after an interruption | Evidence to inspect |
| --- | --- | --- |
| Browser adapter | Did this approval attempt commit? | Scoped receipt and D4. |
| Outgoing publisher | Is an allocation instruction still owed? | Committed outgoing record for O7. |
| Consumer | Did this recipient accept the instruction? | Its local effect and retained delivery record. |
| Fulfilment worker | Did the provider act? | Original O7 attempt and provider lookup or reference. |
| Requests | May Maya use the resulting resource now? | Current case state and accepted outcome for the approved revision. |

These questions should not share a generic retry button. Pending work can already be in progress. An operator investigating the original O7 and a user requesting a new allocation perform different actions under different rules.

A browser cancellation token means the client stopped waiting. Once the approval transaction commits, ending the HTTP request does not cancel the business decision. A user cancellation is a separate command that changes the case and creates any necessary recovery work.

A deferred message should carry the tenant, business identifiers, contract version and trace metadata needed by its recipient. Avoid serialising a web session or forwarding a browser token as permanent worker authority. The worker runs with its configured identity and applies the current execution policy.

## Compare the choices against the original failure

Consider replacing the provider call with `Task.Run`. The browser receives an immediate answer. Stop the process before the task runs. Unless an instruction was retained, the restart has no work to discover. The improved response time concealed lost responsibility.

Now save a job after committing approval. An interruption between those commits still leaves D4 without work. Save both in one transaction and the restart can find the job. For one local recipient, that may be the complete first solution.

ServiceMind also owes independent approval observations. A durable outgoing-message mechanism lets Requests preserve those distinct intentions without waiting for every recipient. It costs storage, publisher operation, retry handling and support visibility. The justification is recoverable work and independently progressing recipients.

Sinew's local dispatch invokes an application handler. Durable messaging requires the configured staging and publication path. An `Async` suffix does not choose that contract. [Pinned sending and publishing semantics](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/messaging/sending-and-publishing.md)

**Alternatives.** Delivery guarantees name this choice. **At-most-once delivery** sends without a retained record or acknowledgement, so a crash can lose the message but never repeats it. The `Task.Run` version behaves that way. **At-least-once delivery** keeps the message until the receiver acknowledges it, so committed work is not lost, but a lost acknowledgement or a restarted publisher sends it again. ServiceMind chooses at least once. For consumers, that means any instruction or fact can arrive twice with the same identity, and each recipient must recognise the repeat instead of acting twice. Chapter 15 builds that check. At most once suits only work whose loss costs less than a duplicate, such as a progress hint the page can recover by polling the status resource. [RabbitMQ reliability guide](https://www.rabbitmq.com/docs/reliability) · [Pinned Sinew failure behaviour](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/operations/failure-behaviour.md)

### Work through the three uncertain replies

Draw interruption A and interruption B from Figure 13.1, then add a lost HTTP reply immediately after local commit. Before reading the answer, list which records and external effects may exist.

For A, the outgoing instruction must survive with D4 so another process can deliver it. For a lost HTTP reply, the receipt resolves Priya's uncertainty without reapproval. For B, neither D4 nor the receipt establishes the provider result. Fulfilment must investigate O7 using the provider's supported contract. If that contract cannot establish the outcome, retain an explicit unresolved operation for controlled recovery.

## Run, expect, break

**Run.** From the repository root, build the onboarding demo in Release and run its acceptance script. Give the script a data directory that does not exist yet.

```powershell
dotnet build -c Release src/ServiceMind.Demo
./scripts/Test-ServiceMindDemo.ps1 -Binary src/ServiceMind.Demo/bin/Release/net10.0/ServiceMind.Demo.exe -DataPath artifacts/demo-chapter13
```

**Expect.** The first stage pauses the relay, so no provider work can start. Priya approves Maya's onboarding plan, P12, and the script repeats that approval with the same `Idempotency-Key`, requiring the same decision back. The first line printed is:

```text
Maya: seven days changed to three. Stale and agent approvals refused. Receipt replay recovered one decision.
```

**Break.** In the script, change the key on the repeated approval, the line that assigns `$repeat`, from `'maya-approve'` to `'maya-retry'`. That change makes the script stop with `priya POST /api/plans/P12/approval returned 409, expected 200.` followed by the response body. A new key turns the retry into a second approval attempt against an approved plan, which proves that Priya can recover her original result only through the key she sent first.

The application can now tell Priya what approval means and Maya where to inspect progress. The remaining question is how one commit preserves every outgoing obligation. Chapter 14 builds that transaction and stops it between its writes.

[Book contents](../CONTENTS.md) · [Previous chapter](12-designing-event-contracts-and-integration-boundaries.md) · [Next chapter](14-reliable-messaging-with-the-transactional-outbox.md)
