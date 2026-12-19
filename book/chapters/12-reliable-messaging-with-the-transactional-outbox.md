# Chapter 12. Reliable messaging with the transactional outbox

Priya has approved Maya’s request for three days. Requests needs to save her decision (D4), a receipt for the browser and the work the approval triggered. Alex tries to send the instruction to allocate the database. The broker is unavailable.

It is tempting to catch the error and tell Oliver to retry later. What will Oliver retry after the process stops? A log line is evidence that something happened. It is a poor substitute for the exact instruction the application promised to deliver.

Chapter 3 introduced the transactional outbox, which stores an outgoing message in the same database transaction as the business change that created it. A separate **relay** reads committed outgoing rows and publishes them. This chapter implements the producer's local commitment. The receiving transaction belongs to Chapter 13.

## Locate the boundary that can commit together

Chapter 9 made the approval transition conditional on the current review. Chapter 11 added the receipt for a lost browser reply. Extend that same transaction with two outgoing records.

M9 is the directed `FulfilRequest` instruction for the intended database allocation, O7. E9 is the `RequestApproved` fact for independent observers. Their names and destinations were chosen in Chapter 10. Here the important relationship is that both originate from Priya's decision, D4.

Sending first does not solve the problem. If RabbitMQ accepts M9 and the database transaction then fails, work can escape without its approval. Committing first and sending second has the opposite gap. The broker and application database do not share the local transaction used in this design.

Store the intended messages locally instead, as Figure 12.1 shows.

```mermaid
flowchart TB
    accTitle: Figure 12.1
    accDescr: The guarded update of R42, decision D4, command M9 for O7, event E9 and the browser receipt share one commit. After it succeeds, a relay can read the stored rows and send the messages to the broker.
    subgraph TX[One Requests database transaction]
        direction TB
        Case[Guard and update R42 revision 2]
        Decision[Insert decision D4]
        Receipt[Insert approval receipt]
        Command[Insert outbox M9 for O7]
        Event[Insert outbox E9 for D4]
        Case --> Decision --> Command --> Event --> Receipt
    end
    TX --> Commit[Commit all records]
    Commit --> Read[Relay reads committed rows later]
    Read --> Broker[Broker send]
    class Read,Broker messaging
```

*Figure 12.1. The transaction encloses the business change, its client receipt and its outgoing instructions. The broker call sits outside that boundary.*

Chapter 11 showed that a durable jobs table can be enough when one worker derives one fixed operation from a case. ServiceMind retains explicit messages because it has one required allocation and separately evolving observers. A stored payload also preserves the terms chosen at acceptance instead of reconstructing them using tomorrow's catalogue.

The outbox is not an authoritative history from which every case is rebuilt. Event sourcing, which Chapter 5 described, makes an event history the source of business state. ServiceMind stores cases and decisions directly and uses outgoing messages to communicate their consequences.

## Build the producer model

Use the .NET 10 console project introduced in Chapter 9. This mechanism lesson uses Microsoft.Data.Sqlite to demonstrate rollback, a receipt and durable outgoing records. It fixes one case, reviewer and tenant. It performs no authentication, PostgreSQL concurrency test or broker call.

The complete producer is in [ProducerLesson.cs](../../src/ServiceMind.Lessons/ProducerLesson.cs). The following excerpts follow one interrupted approval. Use `artifacts/reader-labs/lab.db`, which must not exist yet, and keep it: Chapter 13 reads that exact file. The producer refuses an existing file.

### Which revision can Priya approve?

Follow the successful path through the SQLite producer. It opens a write transaction and checks for an existing receipt. If the same caller intention already succeeded, the receipt supplies Priya's decision, D4. For a new approval, count the rows changed by the guarded update below. Exactly one must change before the lesson can insert a decision. In this fixture Priya is reviewing revision 2.

```csharp
        var changed = LabSql.Execute(connection, transaction, """
            UPDATE cases SET state='approved'
            WHERE id='R42' AND revision=$revision AND state='pending-review'
            """, ("$revision", expected));
        if (changed != 1) throw new InvalidDataException("Review conflict.");
        LabSql.Execute(connection, transaction,
            "INSERT INTO decisions VALUES ('D4','R42',2,'Priya')");
```

### Where can an interruption lose work?

The producer builds two payloads. The command carries the three-day allocation terms and the intended allocation, O7. The fact identifies decision D4. Every command below uses the same connection and transaction. Put your finger on the interruption just after the allocation instruction, M9. In the ordinary run, M9 is visible to this transaction but has yet to become durable. The earlyCommit switch deliberately changes the answer for the failure experiment.

```csharp
        LabSql.Execute(connection, transaction,
            "INSERT INTO outbox VALUES ('M9','FulfilRequest',$payload,'pending')",
            ("$payload", commandPayload.ToJsonString()));
        if (earlyCommit) transaction.Commit();
        if (interrupt) throw new InterruptedLesson("Interrupted before event staging.");
        LabSql.Execute(connection, transaction,
            "INSERT INTO outbox VALUES ('E9','RequestApproved',$payload,'pending')",
            ("$payload", factPayload.ToJsonString()));
        LabSql.Execute(connection, transaction,
            "INSERT INTO receipts VALUES ($key,$fingerprint,'D4')",
            ("$key", retryKey), ("$fingerprint", fingerprint));
        transaction.Commit();
        return "D4";
```

### How would you prove rollback?

An exception tells the caller that approval failed. It says little about the rows another connection can see. The Run method stops the first attempt at the interruption, opens a fresh connection and inspects the case, decision, receipt and outbox. If even M9 survived on its own, one of these checks would fail.

```csharp
        Check.Throws<InterruptedLesson>(() =>
            Approve(path, "approve-r42", interrupt: true, earlyCommit: earlyCommit));
        using (var connection = LabSql.Open(path))
        {
            Check.That((string)LabSql.Scalar(connection, null,
                "SELECT state FROM cases")! == "pending-review",
                    "An interrupted decision survived.");
            foreach (var table in new[] { "decisions", "receipts", "outbox" })
                Check.That(LabSql.Count(connection, table) == 0, $"Rollback left {table}.");
        }
```

Run from the companion repository root. The producer creates the directory and the new database.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- producer artifacts/reader-labs/lab.db
```

Expect two lines.

```text
Interrupted attempt: pending case, no decision, receipt or messages.
Committed D4 once. Receipt recovers D4. M9 and E9 remain pending.
```

The synthetic D4 and message identifiers are fixed to make the output readable. The real application creates identities once per accepted intention and constrains their scope. Its receipt includes tenant, caller and operation as well as the idempotency key. Its decision stores the actual reviewed facts and time.

After the interrupted attempt, the Run method makes three more calls on the same file before it prints the second line.

1. **A committed approval whose reply is lost.** The second call commits D4, both messages and the receipt. Suppose its reply never reaches Priya. Her browser keeps the idempotency key.
2. **The same intention again.** The third call sends the same key and revision. The receipt lookup returns D4 even though Maya's case, R42, is already approved. Moving the state guard ahead of that lookup would make recovery of the original result fail.
3. **The same key with revision 1.** The fourth call reuses the key for revision 1. Its fingerprint differs, so the producer refuses to associate those terms with D4. The one decision and both pending messages are still available for inspection.

## Map the local transaction to Sinew

The model makes the required relationship visible. The .NET adapter must preserve it when adding its message-staging library.

Sinew's pinned OutboxShop sample inserts an order using an existing Npgsql connection and transaction. It then joins that transaction to the configured messaging store before publishing the integration event.

```csharp
using var joined = transactions.Use(store.Join(connection, transaction));
await dispatcher.PublishAsync(new OrderPlaced(orderId, command.Sku, command.Quantity), ct);

await transaction.CommitAsync(ct);
```

The order is an upstream example of the same transaction mechanism. The first line is the essential connection. The store uses the connection and transaction that already hold the business write. The accessor makes that joined transaction available in the current scope. With the configured outbox publication path, the event row is staged before the existing transaction commits. [Pinned producer source](https://github.com/thomas-tran/sinew/blob/v1.0.0/samples/OutboxShop/Orders.cs)

Leave out the first line and nothing fails. `PublishAsync` stages the event in the transaction that is current for the scope or, when there is none, in a short transaction of its own. That second commit is independent of the business write. If the business transaction later rolls back, the event survives without its decision. Test for it directly: roll back the business transaction and check that no staged row remains. [Pinned sending and publishing semantics](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/messaging/sending-and-publishing.md)

For ServiceMind, put the guarded case update, Priya's decision D4 and the receipt in that transaction. Register the wire contracts. Stage the allocation instruction, M9, to the fulfilment destination and the approval event, E9, to the approvals destination, both before committing. Inspect the resulting rows in an integration test.

The Requests module does exactly this. Its PostgreSQL adapter opens the business transaction and joins Sinew's PostgreSQL store to it.

```csharp
var transaction = await connection.BeginTransactionAsync(ct);
return new UnitOfWork(connection, transaction, messages.Join(connection, transaction));
```

The approval handler then makes every write through that unit of work. `uow.Messages` is the joined store transaction. `outbox.StageAsync` is a thin module wrapper over Sinew's `MessageStager.StageAsync`, which takes the store transaction, the message, its `StageOptions` and a cancellation token.

```csharp
if (!await uow.TryApproveAsync(tenant, command.Id, command.ExpectedRevision, ct))
    return await AfterConflictAsync(uow, command, tenant, reviewerId, fingerprint, now, ct);

var decision = new Decision(tenant, command.Id, command.ExpectedRevision, NewId(), reviewerId, NewId(), now);
await uow.InsertDecisionAsync(decision, ct);

var staging = new StageOptions { Tenant = tenant, CorrelationId = command.Id, CausationId = decision.DecisionId };
await outbox.StageAsync(uow.Messages,
    new FulfilRequestV1(command.Id, decision.Revision, decision.OperationId, CatalogueTerms.Service,
        current.Days!.Value),
    staging, ct);
await outbox.StageAsync(uow.Messages,
    new RequestApprovedV1(command.Id, decision.Revision, decision.DecisionId, decision.DecidedAt),
    staging, ct);

if (command.RetryKey is { } newKey
    && !await uow.TryRecordReceiptAsync(new ApprovalReceipt(tenant, reviewerId, newKey, fingerprint,
        command.Id, decision.DecisionId, now, now + options.ReceiptRetention), ct))
    return await AfterConflictAsync(uow, command, tenant, reviewerId, fingerprint, now, ct);

await uow.CommitAsync(ct);
```

The joined store transaction does not commit on its own. Only `uow.CommitAsync` commits, once, after the decision, both envelopes and the receipt are written. An early return disposes the unit of work, which rolls everything back. The wire names are `requests.fulfil-request` and `requests.request-approved`, both at version 1.

The module stages E9 explicitly too, rather than publishing it. Its SQLite adapter, which the Requests API host from Chapter 5 uses by default, has no Sinew store to publish through. That adapter implements the same store-transaction interface with one INSERT into its own outbox table, on the same connection and transaction as the decision. The handler code is therefore identical on both engines. [Approval handler](../../src/Modules/Requests/ServiceMind.Requests/Features/ApproveRequest.cs) · [SQLite staging](../../src/Modules/Requests/ServiceMind.Requests/Persistence/Sqlite/SqliteOutboxTransaction.cs)

The intended correspondence is explicit.

| Model operation | .NET Requests adapter responsibility |
| --- | --- |
| Conditional case update | Preserve expected review revision, pending state and current local grant policy. |
| D4 insert | Persist the authenticated reviewer and accepted terms. |
| Receipt insert | Bind result to the validated intention and caller scope. |
| M9 and E9 inserts | Use the joined messaging store transaction and registered wire contracts. |
| Transaction.Commit | Commit once after every required write succeeds. |
| New-connection assertions | Inspect committed records after injected failure through the actual application path. |

A separately opened transaction for messaging would break the relationship even if both stores used the same server. Keep Chapter 10's distinction between local dispatch, publication and explicit staging when wiring the adapter. [Sending and publishing](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/messaging/sending-and-publishing.md)

The OutboxShop excerpt explains the API seam. The printed SQLite result establishes the local model's behaviour. The module's integration tests run the .NET writes and Sinew's PostgreSQL store together. They fail a write after staging and check from a new connection that no decision, receipt or envelope survives. Those PostgreSQL tests need Docker. A production configuration still needs its own relay and broker checks.

**Alternatives.** Sinew is not the only .NET library that stages outgoing messages in the business transaction. Wolverine, MassTransit, NServiceBus and CAP each ship a transactional outbox with their own storage integrations. The comparison in Chapter 8 sets out where they differ from Sinew. Whichever library you adopt, the test in this chapter still applies: roll back the business write and check from another connection that no outgoing row survives. [NServiceBus outbox](https://docs.particular.net/nservicebus/outbox/) · [Wolverine durable messaging](https://wolverinefx.net/guide/durability/)

## Publish after commitment

A relay can now discover work without the browser or original handler. It reads committed outbox rows, sends them to the intended transport and records the result of that send. Figure 12.2 follows M9 through an unavailable broker and a stopped relay.

```mermaid
sequenceDiagram
    accTitle: Figure 12.2
    accDescr: Requests commits D4, the receipt, M9 and E9, then replies to Priya. The relay tries M9 while RabbitMQ is unavailable and retains it for retry. RabbitMQ later accepts M9, but the relay stops before saving that acceptance. A successor relay finds the abandoned claim and sends M9 again.
    participant R as Requests
    participant D as Requests database
    participant L as Relay
    participant L2 as Successor relay
    participant B as RabbitMQ
    R->>D: Commit D4, receipt, M9 and E9
    D-->>R: Commit confirmed
    Note over R: Reply to Priya with the recorded approval
    L->>D: Claim pending M9
    L->>B: Publish M9
    Note over L,B: Broker unavailable
    L->>D: Retain retryable work
    L->>B: Send same M9 after recovery
    B-->>L: Accept under configured contract
    Note over L,D: Relay stops before recording acceptance
    L2->>D: Discover abandoned claim
    L2->>B: Send M9 again
```

*Figure 12.2. The relay can recover both an unavailable broker and an interrupted publisher. The second recovery can repeat a send that the broker already accepted.*

**Broker acceptance** means the transport confirmed the send under its configured contract. It does not establish that a consumer committed its effect or that a database was provisioned. Keep that distinction in the relay's state and operational displays.

With Sinew's RabbitMQ adapter, that contract is a persistent message acknowledged through publisher confirms. Queues are durable quorum queues by default. A send to a missing queue fails rather than vanishing. A fan-out exchange is different: the broker drops a message published to an exchange with no bound queue, so each consumer's queue must exist before the first send. [Pinned RabbitMQ transport guide](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/transports/rabbitmq.md)

Several relay instances need a protocol to avoid routinely claiming the same row. A **claim** gives an instance temporary ownership. A **lease** bounds its duration so another instance can recover abandoned work. A **fencing value** is a claim version or token used in a conditional completion update to reject a stale owner.

Work through one schedule. Relay A claims the allocation instruction, M9. Its lease expires while it is paused. Relay B claims the row using a new token and sends it. A resumes. Its completion update must fail because its token is old. A may still have sent to the broker. Fencing the database update cannot retract a network send, so the receiver must tolerate repeated M9.

Do not mark the row sent before sending. A stop after that update would hide undelivered work. Marking after acceptance creates a repeat window, which the next chapter addresses.

## Inspect the records after each failure

The file exercise has no relay. Use the following table as the acceptance specification for the real transport integration.

| Interruption | Local evidence | Required continuation |
| --- | --- | --- |
| Before approval commit | Maya's case R42 remains pending, with no decision D4 or outgoing records. | Correct the cause and retry the authorised attempt. |
| After approval commit, before send | D4, the receipt, allocation instruction M9 and approval event E9 exist. | Recover the browser result and resume the relay. |
| Broker refuses the send | The message remains pending or retryable. | Retry under the same message identifier after the configured delay. |
| Broker accepts, relay stops before completion update | Local row may still look pending. | A successor can resend M9. The receiving owner must recognise its earlier effect. |
| An expired relay tries to mark complete | Current claim token differs. | Reject the stale storage update and retain the current owner's result. |

Retention must preserve enough evidence for support and replay policy. A sent flag is not a business-completion flag. Archive and deletion rules should consider diagnostic and recovery needs, while the business decision remains in its owning table.

### Exercise the boundary

Before rerunning the lesson, choose another fresh filename. In `src/ServiceMind.Lessons/ProducerLesson.cs`, move the line `if (interrupt) throw new InterruptedLesson("Interrupted before event staging.");` so it sits immediately before the receipt insert. Predict whether D4, M9 or E9 survives. Run the producer command and inspect the checks. All belong to the same uncommitted transaction and should roll back. Restore the line afterwards.

The `producer-early-commit` command selects the controlled variant that commits after M9 but before E9. Before you run it in the Break below, predict which assertion fails and whether retrying the approval could repair the result once D4 has been accepted. A production test should inject a staging failure and inspect the real tables from another connection.

## Run, expect, break

**Run.** From the repository root, run the producer against a file that does not exist yet. Your first run already created `lab.db`, so choose another name.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- producer artifacts/reader-labs/check.db
```

**Expect.** The same two lines as the earlier run.

```text
Interrupted attempt: pending case, no decision, receipt or messages.
Committed D4 once. Receipt recovers D4. M9 and E9 remain pending.
```

**Break.** Run the `producer-early-commit` variant against another new file, such as `artifacts/reader-labs/early.db`. It commits after the allocation instruction, M9, and before the approval event, E9, then throws. The run stops at the first rollback check with `LessonFailure: An interrupted decision survived.` Maya's case R42 is approved and Priya's decision, D4, exists without E9 or a receipt, so one misplaced commit is enough to accept a decision without all its consequences. Retrying cannot repair it. The case is already approved, so the state guard refuses a second approval with `Review conflict.`, and no receipt exists to replay. The missing E9 and receipt need a controlled repair of the accepted decision, not a new decision.

Leave the successful `lab.db` in place. It contains D4 once and the two pending payloads. Priya can close her browser. The broker can return and the relay can send M9. If the consumer saves its job but its acknowledgement to the broker is lost, the same M9 can arrive again. Chapter 13, *Idempotency, inboxes and duplicate delivery*, uses these exact saved messages to build the receiving transaction.

[Book contents](../CONTENTS.md) · [Previous chapter](11-moving-from-synchronous-calls-to-asynchronous-messaging.md) · [Next chapter](13-idempotency-inboxes-and-duplicate-delivery.md)
