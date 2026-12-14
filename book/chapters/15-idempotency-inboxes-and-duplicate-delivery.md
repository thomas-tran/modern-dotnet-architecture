# Chapter 15. Idempotency, inboxes and duplicate delivery

The relay sends M9 from the outbox created in Chapter 14. Fulfilment saves job O7, then loses its connection before the broker receives its reply. Another worker receives M9.

Oliver sees two deliveries. Maya asked for one database. Should he stop the second worker, delete the message or let the worker continue? The answer depends on what the first worker committed.

An **acknowledgement** tells a delivery service that a consumer finished handling a delivery. If the consumer commits its work but that acknowledgement disappears, the broker can offer the message again. Repeated delivery is therefore part of recovery. The receiving owner needs a durable way to distinguish an unfinished attempt from a completed local effect.

## Define the effect that must remain unchanged

**Idempotency** means repeating an intended operation preserves the same intended business effect. **Deduplication** recognises repeats using retained identity. An **inbox** records that a logical consumer committed its handling of a message.

These ideas are related but answer different questions. The inbox can establish that Fulfilment handled M9. A unique operation key can establish that an instruction concerns the existing O7 even when it arrives in a new envelope. Neither establishes what a remote provider did after a network interruption.

```mermaid
sequenceDiagram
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

*Figure 15.1. The acknowledgement follows the local commit. Losing it repeats delivery while the retained inbox and effect explain why another job is unnecessary.*

Try a simpler receipt table written before the job. Commit “handled M9”, then stop before inserting O7. A repeat finds the receipt and skips the missing work. Reversing those independent commits risks repeating the effect. Put the receipt of handling and its business effect in one transaction.

A unique constraint on O7 is also useful, but it does not cover every subscriber. Timeline appends an activity and Notifications schedules a notification. Their keys and effects differ. Each receiving operation needs a clear rule for repeated inputs.

## Extend the saved producer exercise

Use Python 3 and the two artefacts from Chapter 14, `producer_lesson.py` and its successful `lab.db`. Save the next listing as `consumer_lesson.py` in the same directory. It imports the transaction helper and reads M9 and E9 from the existing file.

This model deliberately keeps producer and consumer tables in one SQLite file so records can be inspected together. Each receive uses its own transaction. In the target architecture each module owns its tables and transaction. The model makes no claim about a broker, tenant isolation or provider behaviour.

The generic `effects` table represents three different local writes. For Fulfilment it represents a job keyed by O7. For Notifications it represents a delivery job keyed by D4. For Timeline it represents an activity keyed by D4. The production modules have separate tables with their own columns and lifecycle.

```python
import json
from pathlib import Path
import sys
from producer_lesson import transaction

def receive(path, consumer, message, business_key, payload, interrupt=False):
    canonical = json.dumps(payload, sort_keys=True, separators=(",", ":"))
    with transaction(path) as db:
        db.execute("BEGIN IMMEDIATE")
        prior = db.execute(
            "SELECT payload FROM inbox WHERE consumer=? AND message=?",
            (consumer, message),
        ).fetchone()
        if prior:
            if prior[0] != canonical:
                raise ValueError("message identity has changed payload")
            return "duplicate"
        db.execute("INSERT INTO inbox VALUES (?,?,?)",
                   (consumer, message, canonical))
        if interrupt:
            raise RuntimeError("interrupted before effect")
        effect = db.execute(
            "SELECT payload FROM effects WHERE consumer=? AND business_key=?",
            (consumer, business_key),
        ).fetchone()
        if effect:
            if effect[0] != canonical:
                raise ValueError("business identity has changed terms")
        else:
            db.execute("INSERT INTO effects VALUES (?,?,?)",
                       (consumer, business_key, canonical))
        return "recorded"

if __name__ == "__main__":
    path = Path(sys.argv[1])
    if not path.is_file():
        raise FileNotFoundError("Run the producer lesson first.")
    with transaction(path) as db:
        db.executescript("""
        CREATE TABLE inbox (
            consumer TEXT, message TEXT, payload TEXT NOT NULL,
            PRIMARY KEY (consumer, message)
        );
        CREATE TABLE effects (
            consumer TEXT, business_key TEXT, payload TEXT NOT NULL,
            PRIMARY KEY (consumer, business_key)
        );
        """)
        command = json.loads(db.execute(
            "SELECT payload FROM outbox WHERE id='M9'").fetchone()[0])
        fact = json.loads(db.execute(
            "SELECT payload FROM outbox WHERE id='E9'").fetchone()[0])
    try:
        receive(path, "Fulfilment", "M9", "O7", command, interrupt=True)
    except RuntimeError:
        pass
    with transaction(path) as db:
        assert db.execute("SELECT count(*) FROM inbox").fetchone() == (0,)
        assert db.execute("SELECT count(*) FROM effects").fetchone() == (0,)
    print("Interrupted receive: neither inbox nor job survived.")
    assert receive(path, "Fulfilment", "M9", "O7", command) == "recorded"
    assert receive(path, "Fulfilment", "M9", "O7", command) == "duplicate"
    receive(path, "Notifications", "E9", "D4", fact)
    with transaction(path) as db:
        assert db.execute(
            "SELECT count(*) FROM effects WHERE consumer='Timeline'").fetchone() == (0,)
    print("Timeline paused: fulfilment and notification recorded.")
    receive(path, "Timeline", "E9", "D4", fact)
    receive(path, "Timeline", "E9", "D4", fact)
    receive(path, "Fulfilment", "M10", "O7", command)
    for message in ("M9", "M11"):
        try:
            receive(path, "Fulfilment", message, "O7", {**command, "days": 7})
        except ValueError:
            pass
        else:
            raise AssertionError("Changed payload must be rejected.")
    with transaction(path) as db:
        rows = db.execute(
            "SELECT consumer, business_key FROM effects ORDER BY consumer").fetchall()
        assert rows == [("Fulfilment", "O7"), ("Notifications", "D4"), ("Timeline", "D4")]
    print(rows)
    print("One effect per owner. Equivalent M10 reused O7. Conflicts rolled back.")
```

Run after the producer lesson, from the same directory.

```shell
python consumer_lesson.py lab.db
```

Expect the following output.

```text
Interrupted receive: neither inbox nor job survived.
Timeline paused: fulfilment and notification recorded.
[('Fulfilment', 'O7'), ('Notifications', 'D4'), ('Timeline', 'D4')]
One effect per owner. Equivalent M10 reused O7. Conflicts rolled back.
```

The script creates its consumer tables once. To repeat the complete experiment, run both scripts against a fresh filename. Keeping the previous file makes it available for inspection and avoids silently erasing a successful result.

## Trace the transaction and its tests

Read `receive` in the order the database sees it.

1. **Canonicalise the validated payload.** The fixed JSON structure is encoded with sorted keys and consistent separators. This compares meaningfully identical fixture objects without depending on input whitespace. A real consumer needs a contract-specific equivalence policy.
2. **Look for the message in this consumer's scope.** A retained row with the same payload is an ordinary duplicate. The same message identity with changed fields raises a conflict.
3. **Insert handling evidence in the open transaction.** At this point it has executed but has not committed. The injected exception verifies that the row does not survive alone.
4. **Inspect the business identity.** A new M10 can still ask for O7. Matching retained terms can refer to the existing effect. Changed terms are a conflict even though the envelope has a new identity.
5. **Insert an absent local effect.** Save the job or activity in the same transaction. The database constraints express the corresponding identities.
6. **Commit before reporting completion.** Only after this transaction exits successfully should a real transport adapter acknowledge the delivery.

The first test interrupts between inbox and effect. Reconnecting shows neither row. The next call creates both. Repeating it returns `duplicate`. These observations answer the ambiguous schedule in Figure 15.1.

Next the test processes E9 for Notifications while Timeline remains paused. There is one notification effect and no activity. When Timeline later processes E9, it creates its own effect. A second Timeline call leaves that effect unchanged. Consumer identity is part of the question “has this been handled?”

### Remove a part of the key

Change the inbox primary key from `(consumer, message)` to `(message)`. Run producer and modified consumer against a fresh filename. Notifications accepts E9 first. Timeline cannot insert its own E9 row and the script fails with an integrity error. Two independent recipients have been forced to compete for one record.

Production scope also includes tenant where required by the message and storage contract. Replicas of one logical consumer share its handling history. Timeline and Notifications have separate histories even if they run in the same host. Use that logical identity when configuring the handler and store.

Sinew's pinned consumer uses tenant, consumer and message identity for the default inbox scope. The handler effect must join the supplied store transaction. A separate database commit would reopen the gap the lesson just tested. [Pinned consumer and inbox guide](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/docs/guide/messaging/consumer-and-inbox.md) · [Joined consumer example](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/samples/OutboxShop/Inventory.cs)

## Separate a repeated delivery from a changed intention

The final tests introduce two collisions.

First reuse M9 with seven days. The inbox finds the earlier payload for three days and refuses the change. A message ID names the original envelope. Silently treating the changed payload as a harmless duplicate would hide a publishing or replay error.

Then send M11 with O7 and seven days. The envelope is new, so the inbox alone would allow it. The business key finds O7 with the original terms and rejects the mismatch. The exception also rolls back the newly inserted M11 inbox row.

M10 is different. It carries O7 with equivalent terms, and the model accepts the envelope without creating another effect. An application may instead quarantine unnecessary new envelopes under its contract, but it must preserve the single intended job and classify any term conflict.

```mermaid
flowchart TB
    Lost[Where was the reply lost?] --> HTTP[Browser interaction]
    Lost --> Message[Consumer acknowledgement]
    Lost --> Remote[Provider call]
    HTTP --> Key[Scoped retry key]
    Key --> Receipt[Recover original decision]
    Message --> Inbox[Logical consumer and message ID]
    Inbox --> Job[Recover committed local effect]
    Remote --> Operation[Original operation key]
    Operation --> Resource[Find original resource or retain uncertainty]
```

*Figure 15.2. The recovery identity follows the boundary that lost its reply. A client receipt, a consumer inbox and a provider operation establish different facts.*

Deduplicating only by employee and resource type would suppress a legitimate replacement O8. Deduplicating only by message ID would miss M10 asking for the old O7. Pick identities according to the question being answered.

## Cross the provider boundary without losing the original attempt

The local effect in the lesson is a job. It is not a database at the provider. A worker later performs that external effect outside the receiving transaction.

Holding a database transaction open during a provider call retains locks and does not make a remote creation roll back with local state. Instead, record the operation and attempts, commit, then call the provider using O7 within its supported contract.

A provider may support an idempotency key, operation lookup, both or neither. Inspect the scope, argument matching and retention of those capabilities. Do not assume a provider knows ServiceMind's identity merely because it appears in a local table.

Work through a provider that supports lookup.

1. **Find the original job.** Inspect O7 and its accepted three-day terms.
2. **Record the attempt.** Preserve enough context to investigate it after the worker stops.
3. **Call the provider with the supported original identity.** Avoid allocating a new operation key for a network retry.
4. **Lose the reply after creation.** Classify the result as uncertain. A timeout supplies no proof of refusal.
5. **Look up the original attempt.** A confirmed Ref7 resolves the uncertainty. Record the reference and report the result to Requests.
6. **Recheck the case.** If Maya cancelled while the call was in flight, retain Ref7 for targeted cleanup rather than offering it for use.

These steps are a design walkthrough for the provider simulator and real adapter. If the selected provider has no adequate lookup or repeat-protection contract, keep the operation unresolved and require controlled investigation. Local inbox success cannot establish a single billable external effect under every remote failure.

## Retain the evidence needed for recovery

Removing an inbox row changes what an old replay can prove. The operation constraint may still protect O7 after its inbox expires. If both are removed while Ref7 exists, the application can lose the link that prevents another creation.

Choose retention by effect and supported recovery window. Keep receipts for the promised browser retry period. Keep consumer evidence for the intended redelivery and replay period. Preserve operation history for outstanding obligations and external reconciliation. A Timeline activity can use the source decision identity to prevent duplicate history even when transport evidence ages out.

Count attempts separately from effects. The exercise deliberately accepts repeated sends while producing one row per owner. A rising duplicate counter during recovery can be expected. A second resource for O7 needs investigation.

### Exercise the three boundaries

Using the saved model, explain why each of these requires a different record.

- Priya retries after the HTTP response disappears.
- RabbitMQ offers M9 after losing the consumer acknowledgement.
- A provider creates Ref7 but its reply disappears.

The first uses the scoped receipt designed in Chapter 13 and exercised by Chapter 14's producer. The second uses the inbox and local effect built here. The third requires evidence from the external operation. If an operator says “retry the failed request”, ask which boundary is unresolved before selecting an action.

Now inspect the interval where Timeline was paused. D4 existed and Fulfilment had O7, but Maya's activity view contained no approval. Duplicate protection did not make every view current. Chapter 16 follows that discrepancy and decides which records the interface may trust.

[Book contents](../CONTENTS.md) · [Previous chapter](14-reliable-messaging-with-the-transactional-outbox.md) · [Next chapter](16-eventual-consistency-and-distributed-workflows.md)
