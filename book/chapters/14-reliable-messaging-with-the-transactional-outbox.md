# Chapter 14. Reliable messaging with the transactional outbox

A **transactional outbox** records outgoing messages in the same database transaction as a business change. Its purpose is to preserve the relationship between an accepted decision and work the application owes. A **relay** later reads committed outgoing records and sends them to a transport.

A **claim** gives a relay temporary ownership of a row. A **lease** bounds that ownership in time. A **fencing value** lets storage reject a stale owner's later update after a successor takes over. These mechanisms coordinate publishers, while stable message identity and receiver idempotency handle sends that may have succeeded before a crash.

An **acknowledgement** reports completion of a particular handoff. **Deduplication** recognises repeated delivery through retained identity. **Idempotency** preserves one intended effect when that same operation is repeated.

**Broker acceptance** acknowledges a transport handoff under the configured transport contract. **Consumer commitment** records the receiving local effect. **Provider success** establishes the external outcome. The chapter follows those separate observations so each guarantee is explained before it is used.

## Follow the approved case

At 09:12 Priya approves revision 2 of Maya’s request. The three-day database is within policy. Maya refreshes the page. It says **Approved · awaiting fulfilment**. Her activity timeline still ends with yesterday’s edit. The platform operator sees an empty provisioning queue.

Which observation should the operator trust? All three can be accurate. Requests owns the decision. A relay has to deliver an instruction before Fulfilment can schedule a database. The timeline has its own consumer and can lag behind both. To decide whether the system is healthy, the operator needs to know what work was promised, where that promise was recorded and who owns the next step.

We will design the commit that makes the approval durable, follow two outgoing messages across three queues and move a failure from one side of each acknowledgement to the other. A small executable exercise demonstrates rollback and consumer-scoped deduplication. The PostgreSQL and RabbitMQ diagrams specify the target ServiceMind integration. The pinned Sinew example supplies a concrete implementation of joining a business transaction.

## Discover the missing write

Begin with a plausible handler. Validate Priya’s authority and expected revision, commit the decision, send a provisioning message and return success. In a debugger on a healthy laptop those steps appear to form one operation. Now stop the process immediately after commit. Start it again. The database still says approved. There is no message to send unless the application recorded what it intended to send.

Could the worker simply scan approved cases? Yes, if every approval always requires exactly one obvious action and the worker can derive its identity and terms unambiguously. A polling worker with a durable job column can be a good first design. As soon as the team adds optional tasks, multiple recipients or versioned payloads, reconstructing yesterday’s intent from today’s business rules becomes hazardous. A later policy change might turn an old three-day request into an instruction with different terms.

Try reversing the two writes. If RabbitMQ accepts the instruction first and the approval transaction later rolls back, Fulfilment can receive work without a decision. A check at the worker helps detect this condition, but the worker must now distinguish an approval in flight from one that will never commit. Waiting longer changes the frequency of the problem. It cannot supply the missing agreement between two independent systems.

An **outbox** is a durable record of a message the application owes. Put that record in the database transaction that changes the business state. A separate publisher, called a relay, reads committed rows and sends their messages. This changes the promise at the HTTP boundary. Priya’s confirmation means the decision and its follow-up obligations survived the commit. The application can name the pending work even while RabbitMQ is unavailable.

## Name each message by what it asks of its recipient

| Contract | Example contents in the book | Destination and responsibility |
| --- | --- | --- |
| FulfilRequest v1 | Tenant Inventory, request R42, revision 2, operation O7, service database.dev, 3 days | Directed queue. Fulfilment owns the attempt to allocate one database. |
| RequestApproved v1 | Inventory, R42, revision 2, decision D4, decision time | Fan-out exchange. Notifications schedules an update and Timeline records an activity. |
| ResourceProvisioned v1 | Inventory, R42, revision 2, O7, provider reference | Outcome from Fulfilment. Requests reconciles it with the current case before exposing availability. |

A **command** names work owed to an owner. The owner may reject or block the work when current prerequisites require it. An **event** names a fact a producer has established. One subscriber’s difficulty consuming it cannot invalidate the fact. Both messages can travel through the same broker. Their difference lies in responsibility and meaning.

Suppose both Notifications and Fulfilment subscribe to RequestApproved, and the approval handler also sends FulfilRequest. If Fulfilment starts provisioning from both paths, one business decision now has two routes to a provider. Pick one initiating contract. ServiceMind uses the directed instruction because the team wants Requests to know it owes a particular operation. A different application could let a single owner react to the fact and create its own work, provided the producer’s obligations and the recovery procedure matched that design.

```mermaid
flowchart TB
    D[(Decision D4 and outbox rows M9 and E9)] --> R[Relay]
    R -->|M9 · FulfilRequest| F[Fulfilment queue]
    R -->|E9 · RequestApproved| X[Approval fan-out exchange]
    X --> N[Notifications queue]
    X --> T[Timeline queue]
    F --> W[Fulfilment inbox and job O7]
    N --> A[Notifications inbox and delivery job]
    T --> V[Timeline inbox and activity]
```

*Figure 14.1. The command has one logical recipient. A copy of the approval fact reaches each bound event queue. Two worker instances on the same queue share its work. Two subscribers with separate queues can each process the whole sequence of approvals.*

The timeline is a **projection**, a view built for a particular read. A new event subscriber needs a bootstrap strategy. Creating a queue tomorrow allows it to receive future events after binding; it does not reconstruct yesterday’s approvals. For an authoritative timeline backfill, take a consistent snapshot of decision history and arrange a handoff that captures concurrent changes. An overlap is manageable with stable decision identities and idempotent writes. A gap produces a history that looks plausible while silently missing cases. The Azure Architecture Center distinguishes publish-subscribe delivery from a retained event stream and explains how each affects later consumers. [Event-driven architecture style](https://learn.microsoft.com/en-us/azure/architecture/guide/architecture-styles/event-driven)

## Stage both obligations before the commit

```mermaid
sequenceDiagram
    participant P as Priya
    participant H as ApproveRequest
    participant D as PostgreSQL
    participant R as Relay
    participant B as RabbitMQ
    participant F as Fulfilment
    P->>H: Approve R42 revision 2
    H->>D: Begin and guard pending revision 2
    H->>D: Write D4 and stage M9 and E9
    H->>D: Commit
    D-->>H: Commit confirmed
    H-->>P: Approved, awaiting fulfilment
    R->>D: Claim committed work
    R->>B: Attempt delivery
    Note over R,B: Broker unavailable, rows remain owed
    R->>B: Retry after recovery
    B-->>R: Accepted under transport contract
    R->>D: Mark sent under current claim
    B->>F: Deliver M9
    F->>F: Commit inbox and local job O7
    F-->>B: Acknowledge delivery
```

*Figure 14.2. The approval can succeed while the broker is offline. If an exception occurs before the PostgreSQL commit, the decision and both outgoing records roll back. Broker acceptance, consumer commit and provider success are three later observations.*

1. **Establish authority.** Resolve the tenant, reviewer and current assignment. Apply the resource policy and guard the pending revision at the write, as in Chapter 7. A stale browser gets a conflict before it can create outgoing work.
2. **Allocate identities.** D4 identifies the human decision. O7 identifies the desired allocation. M9 identifies one command envelope, and E9 identifies the approval event envelope. A retry of the same delivery keeps its message ID. Both messages cite the request and approved revision. Correlation lets the operator find related records; it supplies no uniqueness guarantee.
3. **Use one transaction.** Update the case, insert the decision, stage the directed message and stage the event. If the second staging call fails, roll back the first and the decision. A successful first send to a broker would already be externally visible, so disable direct publishing for this route.
4. **Acknowledge the local decision.** Only after commit may the web endpoint return an approved state. If the database commits but the HTTP response is lost, the caller can retry using a scoped receipt saved in the same transaction. Recheck access before returning the saved result.
5. **Relay committed rows.** Claim pending work for a bounded lease and send it. Mark the row sent only after the configured transport acknowledges the send and only if the claim is still current. A replacement relay can resume an abandoned claim. The old relay may still have transmitted a message; the next section accounts for this uncertainty.
6. **Commit the receiving effect before acknowledging.** Fulfilment consumes M9, records its inbox entry and inserts a local job for O7 in one transaction. A later worker calls the external provider. Each event subscriber repeats the same local pattern with its own consumer identity and effect.

### Inside Sinew

The upstream OutboxShop handler inserts an order on an open Npgsql connection and transaction. It then executes these lines in that same scope. The order example demonstrates the API that the proposed approval feature can use. [Pinned producer source](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/samples/OutboxShop/Orders.cs)

```csharp
using var joined = transactions.Use(store.Join(connection, transaction));
await dispatcher.PublishAsync(new OrderPlaced(orderId, command.Sku, command.Quantity), ct);

await transaction.CommitAsync(ct);
```

Read the first line as the critical design decision. The store adapts the connection and transaction already holding the business write. The accessor makes that joined transaction current for this scope. Configured outbox publication of the integration event can now stage its row before the same commit. If the application opened a second transaction to publish, sharing a database server would give no atomic guarantee between the two commits.

For the ServiceMind design, use a registered wire contract and the message stager with the same joined store transaction for the directed fulfilment message. Configure the integration event destination as the approval exchange; stage the event before commit too. Local Sinew command dispatch invokes a handler in process. A call to `SendAsync` by itself cannot put O7 on a RabbitMQ queue. The consumer example shows the corresponding shared connection and transaction for a local business effect. [Sending and publishing](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/docs/guide/messaging/sending-and-publishing.md) · [Pinned consumer source](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/samples/OutboxShop/Inventory.cs)

## An executable experiment with the two local transactions

Save the following as `message_lesson.py` and run `python message_lesson.py` using Python 3 with its standard sqlite3 module. The in-memory database lasts for one invocation. This deliberately small model lets you stop a producer between writes and replay deliveries by hand. It isolates two relational properties before introducing a relay, sockets, leases or a real broker.

```python
import sqlite3

db = sqlite3.connect(":memory:")
db.executescript("""
CREATE TABLE decisions (id TEXT PRIMARY KEY, revision INTEGER NOT NULL);
CREATE TABLE outbox (id TEXT PRIMARY KEY, kind TEXT NOT NULL);
CREATE TABLE inbox (
    consumer TEXT, message TEXT, PRIMARY KEY (consumer, message)
);
CREATE TABLE effects (
    consumer TEXT, business_key TEXT, PRIMARY KEY (consumer, business_key)
);
""")

def approve(interrupt=False):
    with db:
        db.execute("INSERT INTO decisions VALUES ('D4', 2)")
        db.execute("INSERT INTO outbox VALUES ('M9', 'FulfilRequest')")
        if interrupt:
            raise RuntimeError("approval interrupted")
        db.execute("INSERT INTO outbox VALUES ('E9', 'RequestApproved')")

def receive(consumer, message, business_key):
    with db:
        inserted = db.execute(
            "INSERT INTO inbox VALUES (?, ?) ON CONFLICT DO NOTHING",
            (consumer, message),
        ).rowcount
        if inserted:
            db.execute("INSERT INTO effects VALUES (?, ?)", (consumer, business_key))

try:
    approve(interrupt=True)
except RuntimeError:
    pass

assert db.execute("SELECT * FROM decisions").fetchall() == []
assert db.execute("SELECT * FROM outbox").fetchall() == []
print("rollback: no decision or outgoing messages")

approve()
assert db.execute("SELECT id FROM outbox ORDER BY id").fetchall() == [("E9",), ("M9",)]
receive("Fulfilment", "M9", "O7")
receive("Notifications", "E9", "D4")
assert db.execute("SELECT count(*) FROM effects WHERE consumer='Timeline'").fetchone() == (0,)
print("timeline paused: fulfilment and notification recorded")

receive("Timeline", "E9", "D4")
receive("Timeline", "E9", "D4")
receive("Notifications", "E9", "D4")
receive("Fulfilment", "M9", "O7")
rows = db.execute("SELECT consumer, business_key FROM effects ORDER BY consumer").fetchall()
assert rows == [("Fulfilment", "O7"), ("Notifications", "D4"), ("Timeline", "D4")]
print(rows)
db.close()
```

The exception leaves the first transaction before its context manager commits. Both empty-table assertions would catch an accidental early commit. The second invocation commits both messages. Calling the receiving functions stands in for a chosen delivery schedule. Between the Notifications and Timeline calls the authoritative decision exists while one read model is empty. Calling the same consumer twice produces one local effect because only the first inbox insertion succeeds. Two different consumers accept E9 because consumer identity participates in the key.

Try a controlled change. Give the inbox a primary key on message alone and rerun. Notifications sees E9 first. When Timeline later sees E9 it discovers the row written by Notifications and skips its own work. The last assertion fails. The exercise pinpoints a common error in event-driven systems. “Have we seen this message?” has an incomplete subject. The relevant question is whether this particular subscriber has committed its effect for this tenant and message. The model has one tenant. Sinew’s default inbox scope includes tenant as well. Revert the change to restore the example. [Consumer and inbox](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/docs/guide/messaging/consumer-and-inbox.md)

## Move the failure one instruction later

| Interruption | Durable evidence after restart | Correct recovery |
| --- | --- | --- |
| Before approval commit | No D4, M9 or E9 for this attempt | Retry the authorised business operation |
| After commit and before relay send | D4 and both pending messages | Resume relay without another approval |
| After broker accepts M9 and before relay marks it sent | Outbox still appears pending; broker may already hold M9 | Retry using the stable message identity |
| After consumer commit and before acknowledgement | Inbox and local job O7 exist | Redelivery finds its inbox entry and completes |
| After provider creates resource but before reply arrives | Provider may hold a resource while O7 still appears pending | Query or reconcile by O7 before another attempt |

The last row is where “exactly once” becomes a dangerous shortcut. A transaction in the consumer’s database cannot roll back a database created by a remote provider. Pass the stable operation key when the provider supports idempotent creation. If its acknowledgement times out, query by that key or a durable external reference. If the provider supports neither, put the job into an explicit uncertain state for an operator. Retrying until a call succeeds can leave several billable resources behind.

Cancellation introduces a different failure. A provider reply can be genuine, timely from the provider’s point of view and unwanted by the time it arrives. Record the outcome against O7 and check the current case before marking it ready. If cancellation has already won, stage a release for the specific returned resource. Giving that cleanup its own stable identity allows a repeated late reply to converge on the same release. Chapter 17 develops the state machine for this case.

## Rehearse the local broker exercise

The preceding script tests SQL properties. The full integration milestone needs PostgreSQL, RabbitMQ, the real relay, independent consumer queues and a provider simulator. Use the following acceptance walkthrough when that milestone is available. The observations below are predictions for that deployment.

1. **Prepare the topology.** Declare the fulfilment queue and bind separate durable queues for Notifications and Timeline before publishing. Start the workers. Record baseline counts for a new request and stop the broker while keeping Requests and PostgreSQL running. [Sinew RabbitMQ topology](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/docs/guide/transports/rabbitmq.md)
2. **Approve the revision.** Verify the transaction from a second database connection. Expect one decision and two outgoing records. Maya sees an approved case awaiting fulfilment. Provider calls for O7 remain zero.
3. **Recover partially.** Stop only the Timeline consumer, then restore RabbitMQ. The relay must wake independently of broker queue depth. Expect one Fulfilment job and one notification job. An empty timeline and a growing Timeline queue locate the lag downstream of publication.
4. **Recover completely.** Resume Timeline and verify one entry for D4. Redeliver the same E9 independently to both event consumers within their inbox retention windows. The expected outcome is one committed effect per subscriber. Inspect provider calls as well. No event observer should initiate a second allocation.
5. **Change the crash point.** Interrupt the relay after a confirmed send and before its sent update. Let its claim expire and restart it. Count attempts and logical operations separately. A successful test can show multiple attempts and one logical allocation.
6. **Inspect the employee’s screen.** Observe the decision, operation and activity timestamps. After the provider reports completion, Requests should make the ready state visible only if the current request permits it. Tear down the disposable stack after exporting the synthetic trace and row counts.

An empty broker queue measures only what has reached that queue. During a broker outage monitor oldest pending outbox age alongside the HTTP result. After relay recovery inspect each subscription’s backlog and last processed decision. After delivery inspect provider-operation state. Those three observations let an operator answer Maya’s question without asking Priya to repeat a decision or guessing from a green HTTP health check.

## Inspect the relay's own concurrency boundary

A **claim** gives one relay attempt temporary responsibility for an outgoing row. A **lease** bounds how long that responsibility lasts. Two relay instances need a store protocol that prevents ordinary concurrent sends from both treating a row as their current claim. A crashed claimant must also leave work discoverable after recovery.

Imagine relay A claims M9 and stalls. Its lease expires, so relay B claims M9 and sends it. A later resumes. The store must prevent A from marking B's current claim complete as if it still owned it. A claim token or equivalent guarded completion establishes that distinction. The precise protocol belongs to the selected store implementation.

Even a correct claim protocol cannot remove every duplicate. A can send successfully and lose its connection before recording sent. After recovery, the retained outgoing row is still owed according to local evidence. Resending with M9 is the safe delivery action. The consumer's atomic inbox and effect protect the next boundary.

This explains the division of responsibilities. Claims coordinate relays. Stable message identities recognise repeated delivery. Consumer transactions preserve local effects. Provider operation keys address external side effects. None substitutes for the others.

## Distinguish publication from publication history

The transactional outbox retains outgoing obligations. It does not automatically provide a permanent history from which any new subscriber can reconstruct every past fact. A relay may remove completed rows according to retention policy. A broker can discard messages after its configured recipients complete them.

Suppose Timeline is introduced next month. Creating its queue then will not necessarily reproduce last month's approvals. Decide how the view is initially populated. A permitted export of authoritative history, an explicitly retained event stream or another controlled backfill can provide that starting point. The ordinary future-event subscription handles changes after the agreed boundary.

A **backfill** populates records for information that predates a new processing path. It needs a cutoff and duplicate policy so approvals occurring during the backfill are neither lost nor applied twice. Stable decision identities help reconcile the overlap.

Event sourcing is a different persistence choice in which an ordered history of domain events is the authoritative source from which state is derived. ServiceMind's reference design stores cases and decisions directly. Publishing integration events through an outbox does not turn that design into event sourcing.

## Walk the evidence at four boundaries

1. **After the approval commit, inspect the owner.** D4, the receipt, M9 and E9 must agree on case, revision and tenant. An exception before commit preserves none of the newly accepted set.
2. **After a relay send, inspect delivery evidence.** A broker acceptance and a guarded sent marker are distinct observations. A missing marker can cause a legitimate resend.
3. **After the consumer commit, inspect its records.** M9's inbox record and O7's job must coexist. A transport acknowledgement alone is insufficient evidence of that relationship.
4. **After the provider reply, inspect operation evidence.** The local job can exist while allocation remains pending or uncertain. Readiness requires the current business acceptance checks.

These observations make a failure drill precise. Saying that the outbox worked leaves unclear which boundary was exercised. Recording the interrupted step, surviving records and eventual unique effect demonstrates the actual property.

The SQLite lesson isolates local transaction relationships. The PostgreSQL and RabbitMQ milestone must repeat them under real relay claims, transport reconnects and independent consumer connections. A passing illustrative model supplies a testable expectation for that work.

## Transfer exercise

A purchase order has been approved. Finance must reserve funds and two independent applications maintain a spend dashboard and an email digest. Sketch the owner, command, fact and subscriptions. Then take the dashboard offline during approval. If approval depends on an immediate reservation, waiting for Finance changes the business state machine. A purchasing decision may need to remain provisional until funding is confirmed. If approval commits before reservation, display the outstanding obligation and define what happens when Finance declines. The difference comes from the promise made to the buyer.
Return to Maya at 09:12. The approval row answers who acted. The outbox answers what the application owes. The consumer inbox and job answer who has accepted responsibility. The provider reference answers what exists outside ServiceMind. Reading those records in order turns an apparent contradiction on two screens into a recoverable workflow.

[Review the reference design](../REFERENCE-ARCHITECTURE.md) · [Reproduce the exemplar exercises](../EXEMPLAR-REVIEW.md)

[Book contents](../CONTENTS.md) · [Previous · 13. Moving from synchronous calls to asynchronous messaging](../CONTENTS.md) · [Next · 15. Idempotency, inboxes and duplicate delivery](15-idempotency-inboxes-and-duplicate-delivery.md)
