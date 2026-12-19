# Chapter 11. Moving from synchronous calls to asynchronous messaging

Chapter 10 gave Priya's decision, D4, two consequences: the command M9 for Fulfilment and the fact E9 for observers. Neither says what her browser waits for. Alex's first implementation takes the simplest answer. Requests saves D4 for the three-day terms in revision 2, then calls the database provider and waits for the result before replying.

On a quiet development machine that sequence seems convenient. The page can show the resource immediately. Now disconnect the provider. Priya waits, the page times out and she does not know whether to approve again. The application has one recorded decision, but the browser has no answer and Maya has no database. Chapter 1 saw this design fail when email was down and when the provider lost its response.

Before choosing a queue, decide what each person is waiting for. Priya needs to know whether her decision was recorded. Maya needs to know when the database is available. Those are different results. This chapter develops the HTTP and recovery contract that separates them. The Requests module implements the approval side of that contract, and the chapter ends by replaying an approval against it. In its production profile, the companion's onboarding demo runs the same module over PostgreSQL and RabbitMQ. Its verification script, `scripts/Test-ServiceMindProduction.ps1`, stops the broker before an approval and checks that the decision is retained and delivered once the broker returns. Chapter 12 provides a smaller executable model of the local commitment.

## Identify the work that must finish before the reply

A **synchronous interaction** keeps a caller waiting for the result of an operation. A **direct call** can be synchronous even if its implementation uses C# `await` to avoid occupying a thread while waiting. A **deferred interaction** hands off work whose result will be reported later. An asynchronous method alone says nothing about whether unfinished work survives a process restart.

Keep the catalogue calculation direct. Given a known resource and duration, Requests can evaluate the rule immediately. There is no independent participant to wake tomorrow. The provider is a different dependency. It can accept an allocation, continue working after the connection closes and finish while ServiceMind is unavailable.

Figure 11.1 follows the first implementation from top to bottom.

```mermaid
sequenceDiagram
    accTitle: Figure 11.1
    accDescr: The database first commits D4. Interruption A happens before Requests calls the provider. Interruption B happens after the provider allocates, before its reply reaches Requests. In both histories the browser can lose its response.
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
    Note over R,V: Interruption B after allocation, before the reply arrives
    V-->>R: Resource created
    R-->>P: Reply if the request is still connected
```

*Figure 11.1. The same browser timeout can hide two different histories. At A the provider has not been called. At B an external resource may already exist.*

Ask what another process can learn after interruption A. It can find D4. If the only instruction to allocate lived in the stopped handler, it cannot recover that particular work without reconstructing it. At B, blindly sending another creation request can repeat an effect that already happened.

**Temporal coupling** means progress requires participants to be available together. The direct design couples approval confirmation to the provider. A deferred design can remove that dependency, but it must retain a **handoff**, a record transferring responsibility for unfinished work. Otherwise it only changes how quickly the browser loses track of the operation.

A single application with a durable jobs table may provide that handoff. A broker becomes useful when work needs separately operated consumers and independent subscriptions. Chapter 10 established those recipients and contracts. The immediate design requirement here is durable intent.

## Change the browser contract

Choose a narrow promise for approval. After ServiceMind confirms D4, it has saved Priya's decision about revision 2 and the obligation to fulfil it. It has not promised that a database already exists.

For this endpoint, return the case as Requests saved it, including the committed decision. The Requests module implements this exchange in [RequestsEndpoints.cs](../../src/Modules/Requests/ServiceMind.Requests/Features/RequestsEndpoints.cs). The exchange leaves out Priya's credentials. Tenant and reviewer come from trusted caller context. They are absent from the body because the browser cannot assign its own authority.

```http
POST /requests/R42/approval HTTP/1.1
Host: servicemind.example
Content-Type: application/json
Idempotency-Key: approve-r42

{"expectedRevision":2}
```

```http
HTTP/1.1 200 OK
Content-Type: application/json; charset=utf-8

{"id":"R42","ticket":"Development database for 7 days. My manager already approved it.",
 "state":"approved","revision":2,"days":3,"decisionId":"D4","operationId":"O7"}
```

The body has the same seven fields as the submission response in Chapter 5: state `approved`, review revision 2, the three accepted days, decision D4 and the allocation O7 that Fulfilment now owes. The module issues 32-character decision and operation identities, abbreviated here as D4 and O7. A page can show `approved` as Awaiting fulfilment, because that is what Maya is waiting for. Neither name establishes that the provider has completed allocation.

HTTP 200 describes the completed approval operation. Its body names the work still pending. Another API could accept an approval job and return HTTP 202 with a status address, but it would need to explain whether review itself had occurred. Pick one meaning and test it. This design confirms the decision before replying.

A **status resource** is an address the caller can read to inspect subsequent progress. For R42 it is the case's own address, `/requests/R42`, which the submission returned in its Location header. Maya and Priya may receive different permitted projections from the same case. Neither needs an outgoing message identifier to understand what to do next. Reading that address returns the case in one of six states.

| State | What Requests knows | Useful action |
| --- | --- | --- |
| `awaiting-terms` | The ticket is saved, but no complete terms are accepted. | Confirm the terms. |
| `pending-review` | Current terms need an authorised decision. | Open the terms for review. |
| `approved` | The decision and the allocation obligation are recorded. | Read the status again later. |
| `ready` | Requests accepted a provider outcome for every task the case requires, under current case policy. | Use the resource through the permitted access path. |
| `blocked` | Required training evidence expired before Requests could accept an outcome. | Renew through a replacement case with fresh evidence and review. |
| `cancelled` | The requester withdrew the case. Any decision stays in its history. | Nothing further. Fulfilment stops the allocation and releases what it created. |

A lost provider reply has no state of its own. The case stays `approved` while Fulfilment reconciles O7 under its own task state, and only accepted outcomes move it on. The Requests API host from Chapter 5 runs without Fulfilment, so its cases stop at `approved` or `cancelled`. The onboarding demo that Chapter 14 runs adds Fulfilment and reaches `ready`.

Polling this address is a reasonable first interface. A notification can later reduce how often the browser polls, but losing a notification must not make the case undiscoverable. Recheck permission whenever the address is read.

## Recover a reply that never reached Priya

Priya clicks Approve and loses Wi-Fi. She has the same blank screen whether Requests committed one millisecond before the disconnect or never received her click. Reopening the page helps her see current state, but the browser also needs a precise answer to “What happened to my attempt?” Give that attempt an identity before sending it. A retry can then ask Requests for the outcome of the same intention. A second click with changed terms is a different question.

An **idempotency key** identifies one intended client operation within a defined scope. An **approval receipt** stores its committed result. Bind the receipt to the tenant, authenticated caller, operation and key. Also retain a **fingerprint**, a stable representation of the validated input. For approval that input includes the case and expected revision. The browser sends the key in the `Idempotency-Key` header. The IETF draft for that header writes the key as a quoted string, but ServiceMind accepts only a plain token of 1 to 128 ASCII letters, digits, hyphens, underscores, dots or colons, such as `approve-r42`.

The fingerprint should describe the accepted fields. Raw JSON whitespace and property order do not change Priya's intention. A different expected revision does. A key has no authority of its own, so receipt recovery still checks what the current caller may see. Figure 11.2 follows a lost response and its repeat.

```mermaid
sequenceDiagram
    accTitle: Figure 11.2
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

*Figure 11.2. The second HTTP request recovers a result. It does not ask the provider for a second database or create another approval.*

Walk the implementation in order.

1. **Begin the acceptance transaction and establish scope.** Resolve the authenticated reviewer and tenant, then open the transaction. Check permitted access before revealing whether a receipt or case exists.
2. **Inspect the scoped idempotency key.** If a receipt exists, compare its validated-input fingerprint. Return the permitted original result when it matches. Reject reuse with different terms.
3. **Guard the review.** Check reviewer assignment and guard pending revision 2 as developed in Chapter 9.
4. **Save the decision and its consequences.** Record D4, the receipt and the allocation obligation together. Use database constraints so simultaneous first attempts cannot both claim the same scoped key.
5. **Return after the commit succeeds.** A failure before commit leaves no accepted receipt. A lost commit response requires investigation on a new connection using the same key.
6. **Resolve the repeat.** A competing insert may have to wait for the first transaction. After rollback or conflict, look up its outcome rather than inventing a second decision.

The durable model in Chapter 12 fixes the actor and case so the receipt relationship is easy to inspect. The Requests module's approval handler, printed in Chapter 12, supplies the complete identity scope and access checks.

## Trace an approval without holding the web request open

Give the allocation its own identity O7. Delivery attempts can repeat while O7 continues to name the same intended resource. The worker records that operation and later reports a provider outcome. Requests checks the current case before showing availability.

At each boundary, someone has a different question to answer.

| Participant | Question after an interruption | Evidence to inspect |
| --- | --- | --- |
| Browser adapter | Did this approval attempt commit? | Scoped receipt and D4. |
| Outgoing publisher | Is an allocation instruction still owed? | Committed outgoing record for O7. |
| Consumer | Did this recipient accept the instruction? | Its local effect and retained delivery record. |
| Fulfilment worker | Did the provider act? | Original O7 attempt and provider lookup or reference. |
| Requests | May Maya use the resulting resource now? | Current case state and the accepted outcomes for the approved revision. |

These questions should not share a generic retry button. Pending work can already be in progress. An operator investigating the original O7 and a user requesting a new allocation perform different actions under different rules.

A browser cancellation token means the client stopped waiting. Once the approval transaction commits, ending the HTTP request does not cancel the business decision. A user cancellation is a separate command that changes the case and creates any necessary recovery work.

A deferred message should carry the tenant, business identifiers, contract version and trace metadata needed by its recipient. Avoid serialising a web session or forwarding a browser token as permanent worker authority. The worker runs with its configured identity and applies the current execution policy.

## Compare the choices against the original failure

Consider replacing the provider call with `Task.Run`. The browser receives an immediate answer. Stop the process before the task runs. Unless an instruction was retained, the restart has no work to discover. The improved response time concealed lost responsibility.

Now save a job after committing approval. An interruption between those commits still leaves D4 without work. Save both in one transaction and the restart can find the job. For one local recipient, that may be the complete first solution.

ServiceMind also owes independent approval observations. A durable outgoing-message mechanism lets Requests preserve those distinct intentions without waiting for every recipient. It costs storage, publisher operation, retry handling and support visibility. The justification is recoverable work and independently progressing recipients.

Sinew's local dispatch invokes an application handler. Durable messaging requires the configured staging and publication path. An `Async` suffix does not choose that contract. [Pinned sending and publishing semantics](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/messaging/sending-and-publishing.md)

**Alternatives.** Delivery guarantees name this choice. **At-most-once delivery** sends without a retained record or acknowledgement, so a crash can lose the message but never repeats it. The `Task.Run` version behaves that way. **At-least-once delivery** keeps the message until the receiver acknowledges it, so committed work is not lost, but a lost acknowledgement or a restarted publisher sends it again. ServiceMind chooses at least once. For consumers, that means any instruction or fact can arrive twice with the same identity, and each recipient must recognise the repeat instead of acting twice. Chapter 13 builds that check. At most once suits only work whose loss costs less than a duplicate, such as a progress hint the page can recover by polling the status resource. [RabbitMQ reliability guide](https://www.rabbitmq.com/docs/reliability) · [Pinned Sinew failure behaviour](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/operations/failure-behaviour.md)

### Work through the three uncertain replies

Draw interruption A and interruption B from Figure 11.1, then add a lost HTTP reply immediately after local commit. Before reading the answer, list which records and external effects may exist.

For A, the outgoing instruction must survive with D4 so another process can deliver it. For a lost HTTP reply, the receipt resolves Priya's uncertainty without reapproval. For B, neither D4 nor the receipt establishes the provider result. Fulfilment must investigate O7 using the provider's supported contract. If that contract cannot establish the outcome, retain an explicit unresolved operation for controlled recovery.

## Run, expect, break

**Run.** From the repository root, build the Requests API host from Chapter 5 in Release and run its acceptance script. Give the script a database path that does not exist yet.

```powershell
dotnet build -c Release src/Hosts/ServiceMind.Requests.Api
./scripts/Test-Requests.ps1 -Binary src/Hosts/ServiceMind.Requests.Api/bin/Release/net10.0/ServiceMind.Requests.Api.exe -Database artifacts/requests-chapter11.db
```

On Linux or macOS, drop the `.exe` extension.

**Expect.** The script first takes R42 through the intake, terms and approval refusals that Part II built. Two approvals of revision 2 then race, each with its own `Idempotency-Key`, and exactly one commits. The script repeats the committed approval with the same key and revision, as Priya's browser would after a lost reply, and requires HTTP 200 with the same decision identifier. It sends that key again with revision 1 and requires HTTP 409 with the reason `retry-key-reused`. A new key for revision 2 must also get HTTP 409, with `request-changed`, because the case is no longer pending. The script then cancels R42, restarts the host and reads the case again. It prints three lines. The first two are:

```text
R42 replay with the same Idempotency-Key recovered the original decision. The key with revision 1 and a new key were refused.
R42 retained revision 2, its original decision and its operation after restart.
```

The third line names the SQLite file the script kept.

**Break.** In the script, find the line that assigns `$replay` and change its `-RetryKey $committedKey` to `-RetryKey 'approve-r42-retry'`. Run the script again with a new database path. It stops with `POST /R42/approval as priya returned 409, expected 200.` followed by the problem details body, whose `reason` is `request-changed`. A new key turns the retry into a second approval attempt against a case that is already approved, so Priya can recover her original result only through the key she sent first. Restore the line afterwards.

The application can now tell Priya what approval means and Maya where to inspect progress. The remaining question is how one commit preserves every outgoing obligation. Chapter 12, *Reliable messaging with the transactional outbox*, builds that transaction and stops it between its writes.

[Book contents](../CONTENTS.md) · [Previous chapter](10-commands-queries-events-and-their-contracts.md) · [Next chapter](12-reliable-messaging-with-the-transactional-outbox.md)
