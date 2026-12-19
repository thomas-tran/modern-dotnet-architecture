# Chapter 13. Idempotency, inboxes and duplicate delivery

The relay sends the database allocation command (M9) from Chapter 12’s outbox. Fulfilment saves the allocation job under its original operation identifier (O7). Before the broker receives the worker’s acknowledgement, the connection drops. The broker delivers the same command to another worker.

Oliver sees two deliveries. Maya asked for one database. Should he stop the second worker, delete the message or let the worker continue? The answer depends on what the first worker committed.

An **acknowledgement** tells a delivery service that a consumer finished handling a delivery. If the consumer commits its work but that acknowledgement disappears, the broker can offer the message again. Repeated delivery is therefore part of recovery. The receiving owner needs a durable way to distinguish an unfinished attempt from a completed local effect.

## Define the effect that must remain unchanged

**Idempotency** means repeating an intended operation preserves the same intended business effect. **Deduplication** recognises repeats using retained identity. An **inbox** records that a logical consumer committed its handling of a message.

These ideas are related but answer different questions. The inbox can establish that Fulfilment handled the allocation instruction, M9. A unique operation key can establish that an instruction concerns the existing allocation, O7, even when it arrives in a new envelope. Neither establishes what a remote provider did after a network interruption. Figure 13.1 follows the first question through one repeated delivery.

```mermaid
sequenceDiagram
    accTitle: Figure 13.1
    accDescr: Fulfilment commits inbox M9 and job O7 before acknowledging delivery. When the acknowledgement disappears, the broker redelivers M9. The consumer finds the committed inbox and matching payload and completes delivery without inserting another job.
    participant B as Broker
    participant W as Fulfilment consumer
    participant D as Fulfilment database
    B->>W: Deliver M9 for O7
    W->>D: Begin local transaction
    W->>D: Insert inbox M9 and job O7
    W->>D: Commit
    D-->>W: Commit confirmed
    Note over B,W: Acknowledgement disappears
    B->>W: Redeliver M9
    W->>D: Find committed M9 in this consumer's inbox
    D-->>W: Same retained payload
    W-->>B: Complete repeated delivery
```

*Figure 13.1. The acknowledgement follows the local commit. Losing it repeats delivery while the retained inbox and effect explain why another job is unnecessary.*

Try a simpler receipt table written before the job. Commit “handled M9”, then stop before inserting O7. A repeat finds the receipt and skips the missing work. Reversing those independent commits risks repeating the effect. Put the receipt of handling and its business effect in one transaction.

A unique constraint on O7 is also useful, but it does not cover every subscriber. Timeline appends an activity and Notifications schedules a notification. Their keys and effects differ. Each receiving operation needs a clear rule for repeated inputs.

**Alternatives.** RabbitMQ redelivers a message whose acknowledgement it never received, and Azure Service Bus can redeliver a peek-locked message, so neither promises that a consumer handles a message only once. Both give the at-least-once delivery that Chapter 11 chose. ServiceMind gets effectively-once effects from the inbox: the handling record and the job commit together, so a second delivery of M9 finds the first and changes nothing. Service Bus also offers duplicate detection on its Standard and Premium tiers. It drops a repeated `MessageId` sent within a configured window, from 20 seconds to seven days. That suppresses a publisher's resend after a timeout but not a redelivery to the consumer, so enable it to reduce duplicate traffic and keep the inbox. [Idempotent Consumer pattern](https://learn.microsoft.com/azure/architecture/patterns/idempotent-consumer) · [Service Bus duplicate detection](https://learn.microsoft.com/azure/service-bus-messaging/duplicate-detection)

## Extend the saved producer exercise

Use the `lab.db` created by Chapter 12 and the same .NET 10 console project. `src/ServiceMind.Lessons/ConsumerLesson.cs` reads the allocation instruction, M9, and the approval event, E9, from that file. It shares the connection and command helpers explained in Chapter 9.

The file is part of the experiment: the receiver processes the actual payloads committed by the sender. Do not substitute an empty database. The optional `sharedInbox` flag selects a deliberately incorrect key for the later failure exercise; normal runs keep consumer identity in the key.

```csharp
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ServiceMind.Lessons;

internal static class ConsumerLesson
{
    private static string Canonical(JsonObject payload)
    {
        var sorted = new SortedDictionary<string, JsonNode?>(StringComparer.Ordinal);
        foreach (var field in payload) sorted.Add(field.Key, field.Value);
        return JsonSerializer.Serialize(sorted);
    }

    public static string Receive(string path, string consumer, string message,
        string businessKey, JsonObject payload, bool interrupt = false)
    {
        var canonical = Canonical(payload);
        using var connection = LabSql.Open(path);
        using var transaction = connection.BeginTransaction(deferred: false);
        var prior = LabSql.Scalar(connection, transaction,
            "SELECT payload FROM inbox WHERE consumer=$consumer AND message=$message",
            ("$consumer", consumer), ("$message", message));
        if (prior is string previous)
        {
            if (previous != canonical)
                throw new InvalidDataException("Message identity changed payload.");
            return "duplicate";
        }
        LabSql.Execute(connection, transaction,
            "INSERT INTO inbox VALUES ($consumer,$message,$payload)",
            ("$consumer", consumer), ("$message", message), ("$payload", canonical));
        if (interrupt) throw new InterruptedLesson("Interrupted before effect.");
        var effect = LabSql.Scalar(connection, transaction,
            "SELECT payload FROM effects WHERE consumer=$consumer AND business_key=$key",
            ("$consumer", consumer), ("$key", businessKey));
        if (effect is string accepted)
        {
            if (accepted != canonical)
                throw new InvalidDataException("Business identity changed terms.");
        }
        else
            LabSql.Execute(connection, transaction,
                "INSERT INTO effects VALUES ($consumer,$key,$payload)",
                ("$consumer", consumer), ("$key", businessKey), ("$payload", canonical));
        transaction.Commit();
        return "recorded";
    }

    public static void Run(string path, bool sharedInbox = false)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("Run the producer first.", path);
        JsonObject commandPayload;
        JsonObject factPayload;
        using (var connection = LabSql.Open(path))
        {
            var primaryKey = sharedInbox ? "PRIMARY KEY (message)" : "PRIMARY KEY (consumer,message)";
            LabSql.Execute(connection, null, $"""
                CREATE TABLE inbox (
                    consumer TEXT NOT NULL, message TEXT NOT NULL,
                    payload TEXT NOT NULL, {primaryKey});
                CREATE TABLE effects (
                    consumer TEXT NOT NULL, business_key TEXT NOT NULL,
                    payload TEXT NOT NULL, PRIMARY KEY (consumer,business_key));
                """);
            commandPayload = JsonNode.Parse((string)LabSql.Scalar(connection, null,
                "SELECT payload FROM outbox WHERE id='M9'")!)!.AsObject();
            factPayload = JsonNode.Parse((string)LabSql.Scalar(connection, null,
                "SELECT payload FROM outbox WHERE id='E9'")!)!.AsObject();
        }
        Check.Throws<InterruptedLesson>(() =>
            Receive(path, "Fulfilment", "M9", "O7", commandPayload, interrupt: true));
        using (var connection = LabSql.Open(path))
            Check.That(LabSql.Count(connection, "inbox") == 0 && LabSql.Count(connection,
                "effects") == 0,
                "Receiver rollback left partial handling.");
        Console.WriteLine("Interrupted receive: neither inbox nor job survived.");

        Check.That(Receive(path, "Fulfilment", "M9", "O7", commandPayload) == "recorded",
            "First delivery was not recorded.");
        Check.That(Receive(path, "Fulfilment", "M9", "O7", commandPayload) == "duplicate",
            "Repeated delivery was not recognised.");
        Receive(path, "Notifications", "E9", "D4", factPayload);
        using (var connection = LabSql.Open(path))
            Check.That(Convert.ToInt64(LabSql.Scalar(connection, null,
                "SELECT count(*) FROM effects WHERE consumer='Timeline'")) == 0,
                "Timeline ran before its delivery.");
        Console.WriteLine("Timeline paused: fulfilment and notification recorded.");

        Receive(path, "Timeline", "E9", "D4", factPayload);
        Receive(path, "Timeline", "E9", "D4", factPayload);
        Receive(path, "Fulfilment", "M10", "O7", commandPayload);
        foreach (var message in new[] { "M9", "M11" })
        {
            var changed = commandPayload.DeepClone().AsObject();
            changed["days"] = 7;
            Check.Throws<InvalidDataException>(() => Receive(path, "Fulfilment", message, "O7",
                changed));
        }
        using (var connection = LabSql.Open(path))
        {
            Check.That(LabSql.Count(connection, "effects") == 3,
                "Expected one effect per owner.");
            using var query = LabSql.Command(connection, null,
                "SELECT consumer,business_key FROM effects ORDER BY consumer");
            using var reader = query.ExecuteReader();
            var actual = new List<string>();
            while (reader.Read()) actual.Add($"{reader.GetString(0)}:{reader.GetString(1)}");
            Check.That(actual.SequenceEqual(["Fulfilment:O7", "Notifications:D4", "Timeline:D4"]),
                "Owner effects differ from the accepted intentions.");
            Console.WriteLine(string.Join(", ", actual));
        }
        Console.WriteLine("One effect per owner. Equivalent M10 reused O7. Conflicts rolled back.");
    }
}
```

Check `artifacts/reader-labs/lab.db` exists, then run from the companion repository root.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- consumer artifacts/reader-labs/lab.db
```

Expect the following output.

```text
Interrupted receive: neither inbox nor job survived.
Timeline paused: fulfilment and notification recorded.
Fulfilment:O7, Notifications:D4, Timeline:D4
One effect per owner. Equivalent M10 reused O7. Conflicts rolled back.
```

The consumer creates its tables once. To repeat the complete experiment, run producer and consumer against a fresh filename. Keeping the previous file makes it available for inspection and avoids silently erasing a successful result.

## Trace the transaction and its tests

Read `Receive` in the order the database sees it.

1. **Canonicalise the validated payload.** The fixed JSON structure is encoded with sorted keys and consistent separators. This compares meaningfully identical fixture objects without depending on input whitespace. A real consumer needs a contract-specific equivalence policy.
2. **Look for the message in this consumer's scope.** A retained row with the same payload is an ordinary duplicate. The same message identifier with changed fields raises a conflict.
3. **Insert handling evidence in the open transaction.** At this point it has executed but has not committed. The injected exception verifies that the row does not survive alone.
4. **Inspect the business identity.** A new message, M10, can still ask for the existing allocation, O7. Matching retained terms can refer to the existing effect. Changed terms are a conflict even though the envelope has a new identity.
5. **Insert an absent local effect.** Save the job or activity in the same transaction. The database constraints express the corresponding identities.
6. **Commit before reporting completion.** Only after Commit returns successfully should a real transport adapter acknowledge the delivery.

The first test interrupts between inbox and effect. Reconnecting shows neither row. The next call creates both. Repeating it returns `duplicate`. These observations answer the ambiguous schedule in Figure 13.1.

Next the test processes the approval event, E9, for Notifications while Timeline remains paused. There is one notification effect and no activity. When Timeline later processes E9, it creates its own effect. A second Timeline call leaves that effect unchanged. Consumer identity is part of the question “has this been handled?”

### Remove a part of the key

The controlled `consumer-shared-inbox` variant changes the inbox primary key from (consumer, message) to (message). Run it on a fresh producer file.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- producer artifacts/reader-labs/shared-inbox.db
dotnet run -c Release --project src/ServiceMind.Lessons -- consumer-shared-inbox artifacts/reader-labs/shared-inbox.db
```

The second command is expected to fail. Notifications accepts E9 first. Timeline cannot insert its own E9 row and the consumer fails with a SQLite constraint error. Two independent recipients have been forced to compete for one record.

Production scope also includes tenant where required by the message and storage contract. Replicas of one logical consumer share its handling history. Timeline and Notifications have separate histories even if they run in the same host. Use that logical identity when configuring the handler and store.

Sinew's pinned consumer uses tenant, consumer and message identifier for the default inbox scope. The handler effect must join the supplied store transaction. A separate database commit would reopen the gap the lesson just tested. [Pinned consumer and inbox guide](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/messaging/consumer-and-inbox.md) · [Joined consumer example](https://github.com/thomas-tran/sinew/blob/v1.0.0/samples/OutboxShop/Inventory.cs)

## Separate a repeated delivery from a changed intention

Cover the expected outcome and predict how many Fulfilment jobs survive each delivery. Start with one job for the allocation, O7, and its original three-day terms.

| Incoming envelope | Question the receiver must answer |
| --- | --- |
| The allocation instruction M9 again, now asking for seven days | Can the same message identifier describe a changed payload? |
| M11, a new message asking for seven days under O7 | Can a new envelope change an existing allocation? |
| M10, a new message repeating O7’s three-day terms | Is another provider job owed? |

The count stays at one in all three cases. Only M10 is an equivalent request. Inspecting the count alone would hide the difference between a repeat the consumer may accept and a conflict it must report.

First reuse M9 with seven days. The inbox finds the earlier payload for three days and refuses the change. A message identifier names the original envelope. Silently treating the changed payload as a harmless duplicate would hide a publishing or replay error.

Then send M11 with O7 and seven days. The envelope is new, so the inbox alone would allow it. The business key finds O7 with the original terms and rejects the mismatch. The exception also rolls back the newly inserted M11 inbox row.

M10 is different. It carries O7 with equivalent terms, and the model accepts the envelope without creating another effect. An application may instead quarantine unnecessary new envelopes under its contract, but it must preserve the single intended job and classify any term conflict.

Each of these identities answers a question about one boundary. Figure 13.2 places the consumer's identity beside the two other places where a reply can be lost.

```mermaid
flowchart TB
    accTitle: Figure 13.2
    accDescr: Locate the lost reply. For a browser response, use a scoped idempotency key and approval receipt. For an acknowledgement, use consumer identity and message identifier to recover the local effect. For a provider reply, use the original operation to find the resource or record that its outcome is still uncertain.
    Lost[Where was the reply lost?] --> HTTP[Browser interaction]
    Lost --> Message[Consumer acknowledgement]
    Lost --> Remote[Provider call]
    HTTP --> Key[Scoped idempotency key]
    Key --> Receipt[Recover original decision]
    Message --> Inbox[Logical consumer and message identifier]
    Inbox --> Job[Recover committed local effect]
    Remote --> Operation[Original operation key]
    Operation --> Resource[Find original resource or retain uncertainty]
```

*Figure 13.2. The recovery identity follows the boundary that lost its reply. A client receipt, a consumer inbox and a provider operation establish different facts.*

Deduplicating only by employee and resource type would suppress a legitimate replacement allocation, O8. Deduplicating only by message identifier would treat M10 as new work, although it asks for the existing O7. Pick identities according to the question being answered.

## Cross the provider boundary without losing the original attempt

The local effect in the lesson is a job. It is not a database at the provider. A worker later performs that external effect outside the receiving transaction.

Holding a database transaction open during a provider call retains locks and does not make a remote creation roll back with local state. Instead, record the operation and attempts, commit, then call the provider using the original allocation, O7, within its supported contract.

A provider may support an idempotency key, operation lookup, both or neither. Inspect the scope, argument matching and retention of those capabilities. Do not assume a provider knows ServiceMind's identity merely because it appears in a local table.

Work through a provider that supports lookup.

1. **Find the original job.** Inspect O7 and its accepted three-day terms.
2. **Record the attempt.** Preserve enough context to investigate it after the worker stops.
3. **Call the provider with the supported original identity.** Avoid allocating a new operation key for a network retry.
4. **Lose the reply after creation.** Classify the result as uncertain. A timeout supplies no proof of refusal.
5. **Look up the original attempt.** A confirmed reference to the created database, Ref7, resolves the uncertainty. Record the reference and report the result to Requests.
6. **Recheck the case.** If Maya cancelled while the call was in flight, retain Ref7 for targeted cleanup rather than offering it for use. Chapter 15 follows that branch.

The onboarding demo's Fulfilment module follows these steps. Its worker leases one task, checks with Requests that the approved revision is still current and, where the task needs it, that training is current. `BeginAttemptAsync` then records the attempt and commits before any call. The worker asks the provider for the original operation before creating anything.

```csharp
private async Task<TaskOutcome> AllocateAsync(TaskLease attempt, CancellationToken ct)
{
    var cancelled = attempt.Job.CancelledAt is not null;
    var work = Work(attempt, mayStart: !cancelled);
    // Look the operation up first: an earlier attempt may have created the resource before its reply was lost.
    var existing = await provider.Find(work, ct);
    if (existing is not null || cancelled)
        return new TaskOutcome.Provider(Matching(existing, attempt));
    return new TaskOutcome.Provider(Matching(await provider.Apply(work, ct), attempt));
}
```

`Find` resolves an earlier attempt whose reply was lost. A job that Maya has cancelled only looks; it never creates. The worker then records the outcome in a new transaction that rereads the job, and `TaskSettlement` decides the task's next state there. A cancellation that arrived during the call therefore marks a resource the operation created for release instead of offering it for use. The same transaction stages `ResourceProvisionedV1`, which reports Ref7 to Requests; Requests, not Fulfilment, decides whether the case may become ready. A lost reply leaves the task uncertain until the next lookup. In the local demo profile, the operator controls can hide one provider reply so you can watch the task become uncertain. [Fulfilment worker](../../src/Modules/Fulfilment/ServiceMind.Fulfilment/Worker/FulfilmentWorker.cs)

If the selected provider has no adequate lookup or repeat-protection contract, keep the operation unresolved and require controlled investigation. Local inbox success cannot establish a single billable external effect under every remote failure.

## Retain the evidence needed for recovery

Removing an inbox row changes what an old replay can prove. The operation constraint may still protect the allocation, O7, after its inbox expires. If both are removed while the provider's database, Ref7, exists, the application can lose the link that prevents another creation.

Choose retention by effect and supported recovery window. Keep receipts for the promised browser retry period. Keep consumer evidence for the intended redelivery and replay period. Preserve operation history for outstanding obligations and external reconciliation. A Timeline activity can use the source decision identity to prevent duplicate history even when transport evidence ages out.

Count attempts separately from effects. The exercise deliberately accepts repeated sends while producing one row per owner. A rising duplicate counter during recovery can be expected. A second resource for O7 needs investigation.

Sinew keeps every inbox record until the host calls `UseRetention` and sets an inbox window. The window must outlast the longest interval in which a broker can redeliver or a relay can resend the same message. After a record is deleted, a late repeat is handled again. [Pinned retention options](https://github.com/thomas-tran/sinew/blob/v1.0.0/src/Sinew.Messaging/Hosting/RetentionOptions.cs)

An inbox absorbs a repeated success. It does nothing for a delivery that fails every time, such as the allocation instruction, M9, naming a service the provider has withdrawn. Sinew's default policy retries with a growing delay and rejects the message after `MaxDeliveryAttempts`, five by default. The rejected message then goes to the broker's dead-letter queue, if the broker has one. With `QuarantineRejected`, which is off by default, the store parks it instead, in a record an operator can replay. Chapter 29 develops that recovery path. [Pinned failure policies](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/adr/M10-consumer-lifecycle-and-failure-policies.md)

### Exercise the three boundaries

Using the saved model, explain why each of these requires a different record.

- Priya retries after the HTTP response disappears.
- RabbitMQ offers M9 after losing the consumer acknowledgement.
- A provider creates Ref7 but its reply disappears.

The first uses the scoped receipt designed in Chapter 11 and exercised by Chapter 12's producer. The second uses the inbox and local effect built here. The third requires evidence from the external operation. If an operator says “retry the failed request”, ask which boundary is unresolved before selecting an action.

## Run, expect, break

**Run.** From the repository root, create a fresh sender file and run the receiver against it. The consumer creates its tables once, so a file it has already read cannot be reused.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- producer artifacts/reader-labs/check-inbox.db
dotnet run -c Release --project src/ServiceMind.Lessons -- consumer artifacts/reader-labs/check-inbox.db
```

**Expect.** After the producer's two lines, the consumer prints the four lines shown earlier in this chapter. It ends with these two.

```text
Fulfilment:O7, Notifications:D4, Timeline:D4
One effect per owner. Equivalent M10 reused O7. Conflicts rolled back.
```

**Break.** On another fresh producer file, run `consumer-shared-inbox` in place of `consumer`, as *Remove a part of the key* describes. The first two consumer lines still appear, then the run stops with `SqliteException: SQLite Error 19: 'UNIQUE constraint failed: inbox.message'.` Notifications has already recorded the approval event, E9, so Timeline cannot record its own copy. The failure proves that the logical consumer belongs in the inbox key: without it, two independent subscribers compete for one handling record.

Now inspect the interval where Timeline was paused. Priya's decision, D4, existed and Fulfilment had the allocation job, O7, but Maya's activity view contained no approval. Duplicate protection did not make every view current. Chapter 14, *Eventual consistency and distributed workflows*, follows that discrepancy and decides which records the interface may trust.

[Book contents](../CONTENTS.md) · [Previous chapter](12-reliable-messaging-with-the-transactional-outbox.md) · [Next chapter](14-eventual-consistency-and-distributed-workflows.md)
