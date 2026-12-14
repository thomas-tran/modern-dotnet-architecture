# Chapter 14. Reliable messaging with the transactional outbox

Priya's approval now has a precise meaning. Requests must retain decision D4, the browser receipt and the work owed for the three-day revision. Alex writes those records, then tries to send the allocation instruction. The broker is unavailable.

It is tempting to catch the error and tell Oliver to retry later. What will Oliver retry after the process stops? A log line is evidence that something happened. It is a poor substitute for the exact instruction the application promised to deliver.

A **transactional outbox** stores an outgoing message in the same database transaction as the business change that created it. A separate **relay** reads committed outgoing rows and publishes them. This chapter implements the producer's local commitment. The receiving transaction belongs to Chapter 15.

## Locate the boundary that can commit together

Chapter 10 made the approval transition conditional on the current review. Chapter 13 added the receipt for a lost browser reply. Extend that same transaction with two outgoing records.

M9 is the directed `FulfilRequest` instruction for operation O7. E9 is the `RequestApproved` fact for independent observers. Their names and destinations were chosen in Chapter 11. Here the important relationship is that both originate from D4.

Sending first does not solve the problem. If RabbitMQ accepts M9 and the database transaction then fails, work can escape without its approval. Committing first and sending second has the opposite gap. The broker and application database do not share the local transaction used in this design.

Store the intended messages locally instead.

```mermaid
flowchart TB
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
    Read --> Broker[Broker handoff]
```

*Figure 14.1. The transaction encloses the business change, its client receipt and its outgoing instructions. The broker call sits outside that boundary.*

A durable jobs table is still a credible alternative. If one worker always derives one fixed operation from a case, a job written with the decision may suffice. ServiceMind retains explicit messages because it has one required allocation and separately evolving observers. A stored payload also preserves the terms chosen at acceptance instead of reconstructing them using tomorrow's catalogue.

The outbox is not an authoritative history from which every case is rebuilt. **Event sourcing** makes an event history the source of business state. ServiceMind stores cases and decisions directly and uses outgoing messages to communicate their consequences.

## Build the producer model

Use the .NET 10 console project introduced in Chapter 10. This mechanism lesson uses Microsoft.Data.Sqlite to demonstrate rollback, a receipt and durable outgoing records. It fixes one case, reviewer and tenant. It performs no authentication, PostgreSQL concurrency test or broker call.

The listing is `src/ServiceMind.Lessons/ProducerLesson.cs`. The shared `LabSql` helpers attach each command to the explicitly supplied transaction; `Check` verifies the saved results. Choose a new filename under `artifacts/reader-labs` and preserve the resulting file for Chapter 15. Initialisation refuses an existing file. The optional earlyCommit flag is false in normal runs. It deliberately commits at the wrong point only in the failure exercise, so the checks can expose a partial decision.

```csharp
using System.Text.Json.Nodes;

namespace ServiceMind.Lessons;

internal static class ProducerLesson
{
    public static void Initialise(string path)
    {
        if (File.Exists(path)) throw new IOException("Choose a new disposable lesson file.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var connection = LabSql.Open(path);
        LabSql.Execute(connection, null, """
            CREATE TABLE cases (
                id TEXT PRIMARY KEY NOT NULL, revision INTEGER NOT NULL,
                days INTEGER NOT NULL, state TEXT NOT NULL);
            CREATE TABLE decisions (
                id TEXT PRIMARY KEY NOT NULL, case_id TEXT NOT NULL,
                revision INTEGER NOT NULL, reviewer TEXT NOT NULL,
                UNIQUE (case_id,revision));
            CREATE TABLE receipts (
                retry_key TEXT PRIMARY KEY NOT NULL, fingerprint TEXT NOT NULL,
                decision_id TEXT NOT NULL);
            CREATE TABLE outbox (
                id TEXT PRIMARY KEY NOT NULL, kind TEXT NOT NULL,
                payload TEXT NOT NULL, state TEXT NOT NULL);
            INSERT INTO cases VALUES ('R42',2,3,'pending-review');
            """);
    }

    public static string Approve(string path, string retryKey, int expected = 2,
        bool interrupt = false, bool earlyCommit = false)
    {
        var fingerprint = $"R42|{expected}|approve";
        using var connection = LabSql.Open(path);
        using var transaction = connection.BeginTransaction(deferred: false);
        using (var command = LabSql.Command(connection, transaction,
            "SELECT fingerprint,decision_id FROM receipts WHERE retry_key=$key", ("$key",
                retryKey)))
        using (var reader = command.ExecuteReader())
        {
            if (reader.Read())
            {
                if (reader.GetString(0) != fingerprint)
                    throw new InvalidDataException("Retry key used with different terms.");
                return reader.GetString(1);
            }
        }
        var changed = LabSql.Execute(connection, transaction, """
            UPDATE cases SET state='approved'
            WHERE id='R42' AND revision=$revision AND state='pending-review'
            """, ("$revision", expected));
        if (changed != 1) throw new InvalidDataException("Review conflict.");
        LabSql.Execute(connection, transaction,
            "INSERT INTO decisions VALUES ('D4','R42',2,'Priya')");
        var commandPayload = new JsonObject
        {
            ["requestId"] = "R42", ["revision"] = 2, ["operationId"] = "O7", ["days"] = 3
        };
        var factPayload = new JsonObject
        {
            ["requestId"] = "R42", ["revision"] = 2, ["decisionId"] = "D4"
        };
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
    }

    public static void Run(string path, bool earlyCommit = false)
    {
        Initialise(path);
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
        Console.WriteLine("Interrupted attempt: pending case, no decision, receipt or messages.");
        Check.That(Approve(path, "approve-r42") == "D4", "Approval did not return D4.");
        Check.That(Approve(path, "approve-r42") == "D4", "Receipt did not recover D4.");
        Check.Throws<InvalidDataException>(() => Approve(path, "approve-r42", expected: 1));
        using (var connection = LabSql.Open(path))
        {
            Check.That(LabSql.Count(connection, "decisions") == 1, "Expected one decision.");
            Check.That(LabSql.Count(connection, "outbox") == 2,
                "Expected two outgoing messages.");
            Check.That(LabSql.Scalar(connection, null,
                "SELECT id FROM outbox WHERE id='M9'") is not null,
                "Allocation instruction missing.");
            Check.That(LabSql.Scalar(connection, null,
                "SELECT id FROM outbox WHERE id='E9'") is not null,
                "Approval fact missing.");
        }
        Console.WriteLine("Committed D4 once. Receipt recovers D4. M9 and E9 remain pending.");
    }
}
```

Run from the companion repository root. PowerShell creates the parent directory; the producer creates the new database.

```powershell
New-Item -ItemType Directory -Force artifacts/reader-labs | Out-Null
dotnet run -c Release --project src/ServiceMind.Lessons -- producer artifacts/reader-labs/lab.db
```

Expect two lines.

```text
Interrupted attempt: pending case, no decision, receipt or messages.
Committed D4 once. Receipt recovers D4. M9 and E9 remain pending.
```

Follow the implementation in dependency order.

1. **Create the local records.** The case contains current terms and state. Decisions record accepted reviews. Receipts recover client results. Outbox rows retain the message kind, payload and pending state.
2. **Open one transaction.** BeginTransaction(deferred: false) makes SQLite acquire its write transaction before the lesson reads the receipt. This simplifies serialised writes in the model. The production PostgreSQL adapter needs its own tested locking and uniqueness protocol.
3. **Resolve an existing receipt first.** The fixed operation and expected revision form the fingerprint. Returning D4 from a matching receipt recovers an earlier result even though the case is already approved.
4. **Guard the new decision.** The conditional update must affect one pending row at the expected revision. A different result raises a conflict before outgoing work is inserted.
5. **Record both obligations.** M9 contains the allocation terms and O7. E9 contains the established decision. Neither is sent while the transaction remains open.
6. **Insert the receipt and commit.** Commit makes every change durable together. An exception before Commit disposes the uncommitted transaction and rolls it back. The using declarations then dispose the connection, so later inspections use independent connections to the file.

The synthetic D4 and message identifiers are fixed to make the output readable. The real application creates identities once per accepted intention and constrains their scope. Its receipt includes tenant, caller and operation as well as the retry key. Its decision stores the actual reviewed facts and time.

### Explain the interruption

The first call stops after inserting M9 and before E9. At that instant several writes have executed, but none has committed. The exception leaves the transaction context and SQLite rolls back the case update, D4 and M9.

The lesson then reconnects. It checks the case is still pending and all three dependent tables are empty. Looking only at an exception response would be weaker evidence. An application could return an error after having committed part of its work.

The next call commits. A second call with the same key returns D4. A third call reuses the key for revision 1 and must conflict. One decision and both messages remain. The receipt protects recovery of the accepted attempt while the fingerprint detects a changed intention.

## Map the local transaction to Sinew

The model makes the required relationship visible. The .NET adapter must preserve it when adding its message-staging library.

Sinew's pinned OutboxShop sample inserts an order using an existing Npgsql connection and transaction. It then joins that transaction to the configured messaging store before publishing the integration event.

```csharp
using var joined = transactions.Use(store.Join(connection, transaction));
await dispatcher.PublishAsync(new OrderPlaced(orderId, command.Sku, command.Quantity), ct);

await transaction.CommitAsync(ct);
```

The order is an upstream example of the same transaction mechanism. The first line is the essential connection. The store uses the connection and transaction that already hold the business write. The accessor makes that joined transaction available in the current scope. With the configured outbox publication path, the event row is staged before the existing transaction commits. [Pinned producer source](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/samples/OutboxShop/Orders.cs)

For ServiceMind, put the guarded case update, D4 and receipt in that transaction. Register the wire contracts and stage M9 to the fulfilment destination using the pinned message-staging API. Stage E9 through the configured integration-event path before committing. Inspect the resulting rows in an integration test.

The intended correspondence is explicit.

| Model operation | .NET Requests adapter responsibility |
| --- | --- |
| Conditional case update | Preserve expected review revision, pending state and current local grant policy. |
| D4 insert | Persist the authenticated reviewer and accepted terms. |
| Receipt insert | Bind result to the validated intention and caller scope. |
| M9 and E9 inserts | Use the joined messaging store transaction and registered wire contracts. |
| Transaction.Commit | Commit once after every required write succeeds. |
| New-connection assertions | Inspect committed records after injected failure through the actual application path. |

A separately opened transaction for messaging would break the relationship even if both stores used the same server. In-process `SendAsync` invokes a handler and does not itself create a RabbitMQ delivery. Check the pinned distinction between dispatch, publication and explicit staging when wiring the adapter. [Sending and publishing](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/docs/guide/messaging/sending-and-publishing.md)

This excerpt explains the API seam. The printed SQLite result establishes the local model's behaviour. Qualifying the ServiceMind PostgreSQL integration requires the .NET writes and messaging store to run together under the actual configuration.

## Publish after commitment

A relay can now discover work without the browser or original handler. It reads committed outbox rows, sends them to the intended transport and records the result of that handoff.

```mermaid
sequenceDiagram
    participant R as Requests
    participant D as Requests database
    participant L as Relay
    participant B as RabbitMQ
    R->>D: Commit D4, receipt, M9 and E9
    D-->>R: Commit confirmed
    R-->>R: Return recorded approval
    L->>D: Claim pending M9
    L->>B: Publish M9
    Note over L,B: Broker unavailable
    L->>D: Retain retryable work
    L->>B: Send same M9 after recovery
    B-->>L: Accept under configured contract
    Note over L,D: Relay stops before recording acceptance
    L->>D: Successor discovers abandoned claim
    L->>B: Send M9 again
```

*Figure 14.2. The relay can recover both an unavailable broker and an interrupted publisher. The second recovery can repeat a send that the broker already accepted.*

**Broker acceptance** means the transport confirmed the send under its configured contract. It does not establish that a consumer committed its effect or that a database was provisioned. Keep that distinction in the relay's state and operational displays.

Several relay instances need a protocol to avoid routinely claiming the same row. A **claim** gives an instance temporary ownership. A **lease** bounds its duration so another instance can recover abandoned work. A **fencing value** is a claim version or token used in a conditional completion update to reject a stale owner.

Work through one schedule. Relay A claims M9. Its lease expires while it is paused. Relay B claims the row using a new token and sends it. A resumes. Its completion update must fail because its token is old. A may still have sent to the broker. Fencing the database update cannot retract a network send, so the receiver must tolerate repeated M9.

Do not mark the row sent before sending. A stop after that update would hide undelivered work. Marking after acceptance creates a repeat window, which the next chapter addresses.

## Inspect the records after each failure

The file exercise has no relay. Use the following table as the acceptance specification for the real transport integration.

| Interruption | Local evidence | Required continuation |
| --- | --- | --- |
| Before approval commit | R42 remains pending, no D4 or outgoing records. | Correct the cause and retry the authorised attempt. |
| After approval commit, before send | D4, receipt, M9 and E9 exist. | Recover the browser result and resume the relay. |
| Broker refuses the send | The message remains pending or retryable. | Retry under the same message identity after the configured delay. |
| Broker accepts, relay stops before completion update | Local row may still look pending. | A successor can resend M9. The receiving owner must recognise its earlier effect. |
| An expired relay tries to mark complete | Current claim token differs. | Reject the stale storage update and retain the current owner's result. |

Retention must preserve enough evidence for support and replay policy. A sent flag is not a business-completion flag. Archive and deletion rules should consider diagnostic and recovery needs, while the business decision remains in its owning table.

### Exercise the boundary

Before rerunning the lesson, choose another fresh filename. Move the forced exception so it occurs immediately before the receipt insert. Predict whether D4, M9 or E9 survives. Run the producer command and inspect the checks. All belong to the same uncommitted transaction and should roll back.

The `producer-early-commit` command selects the controlled variant that commits after M9 but before E9. Use a fresh database path; it must fail its rollback check. That deliberate mistake leaves an accepted decision without all its consequences. Explain which assertion fails and why retrying approval is the wrong repair once D4 has been accepted. A production test should inject a staging failure and inspect the real tables from another connection.

Leave the successful `lab.db` in place. It contains D4 once and the two pending payloads. Priya can close her browser. The broker can return and the relay can send M9. If the consumer saves its job but loses its reply to the broker, the same M9 can arrive again. Chapter 15 uses these exact saved messages to build the receiving transaction.

[Book contents](../CONTENTS.md) · [Previous chapter](13-moving-from-synchronous-calls-to-asynchronous-messaging.md) · [Next chapter](15-idempotency-inboxes-and-duplicate-delivery.md)
