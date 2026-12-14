# Chapter 15. Idempotency, inboxes and duplicate delivery

The allocation worker receives Maya's request and saves a job. Its connection drops before it can tell the delivery service that the message was handled. A second worker receives the same message. If it creates a second job, one approval can lead to two databases.

**Idempotency** means that repeating the same intended operation has the same business effect as performing it once. **Deduplication** recognises repeated delivery using retained identity. An **inbox** records that a particular consumer committed its handling of a message. An **acknowledgement** tells the transport that delivery can be completed.

These concepts solve related problems at different boundaries. ServiceMind has a browser retry, a broker redelivery and an uncertain provider call. Each needs evidence appropriate to its own operation.

Chapter 14's executable SQLite lesson demonstrates consumer-scoped inbox behaviour. This chapter explains the boundaries around that lesson and specifies the cases required of the future application integration.

## Begin with an ambiguous success

Fulfilment receives M9, creates job O7 and commits. The worker loses its broker connection before the acknowledgement arrives. RabbitMQ makes M9 available again. A second worker now sees a valid instruction.

Without retained evidence, the second worker could create another job. A stable operation key might protect the job insert, but it must be part of an actual database constraint or conditional write. Assuming that normal delivery occurs once leaves the precise recovery path unprotected.

```mermaid
sequenceDiagram
    participant B as Broker
    participant W as Consumer
    participant D as Fulfilment database
    B->>W: Deliver M9
    W->>D: Commit inbox entry and job O7
    D-->>W: Confirm commit
    Note over B,W: Acknowledgement lost
    B->>W: Redeliver M9
    W->>D: Check tenant, consumer and message identity
    D-->>W: Prior effect committed
    W-->>B: Complete duplicate delivery
```

*Figure 15.1. The inbox and local job share a transaction. A repeated message can therefore be completed without repeating the local business effect.*

## Use three identities for three questions

| Boundary | Identity and scope | Question answered |
| --- | --- | --- |
| HTTP submission or approval | Tenant, caller, operation name and retry key | Did this intended client operation already commit with these inputs? |
| Consumer delivery | Tenant, logical consumer and message ID | Did this subscriber commit its local effect for this message? |
| External provider | Stable operation identity within the provider's supported scope | Does the requested resource effect already exist? |

A retry key is not a secret. A caller presenting someone else's key gains no authority. Recheck current access before returning a retained response. Bind the key to a fingerprint of the validated input, so reusing it for different terms produces a conflict.

Similarly, one consumer's inbox cannot stand for another's work. Notifications and Timeline both process E9. Two replicas of Notifications share the same logical consumer scope; Timeline has a separate scope. The Chapter 14 mutation deliberately removes that distinction and exposes a missing effect.

## Make the local effect atomic

The inbox insert, job insert and any follow-up messages belong to the same consumer transaction. If the handler throws, roll all of them back. If the transaction commits and acknowledgement is lost, the repeated delivery finds the retained inbox record.

A check followed by a separate transaction creates a gap. A crash after marking handled but before creating O7 strands work. Creating O7 before recording handled can repeat the insertion. The correctness property is the relationship between the records, not simply the presence of an inbox table.

Sinew's consumer supplies a store transaction for the handler effect. The default inbox scope uses tenant, consumer name and message ID. The handler must actually join its business writes to that transaction. Writing through another connection with an independent commit breaks the promised relationship. [Pinned consumer and inbox guide](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/docs/guide/messaging/consumer-and-inbox.md)

## Guard semantic duplicates too

A duplicate delivery repeats M9. A different message M10 can still request the same O7. Inbox deduplication by message ID does not recognise that as the same business intention.

Give the job table a uniqueness rule for the logical operation where the business requires it. A consumer can then classify M10 as an already registered allocation instead of creating a second job. Decide whether its payload matches the original intention. The same operation identity paired with different accepted terms is a conflict that deserves investigation.

This protects the module against re-publishing mistakes and operator replay. It cannot automatically detect that two independently approved cases represent an employee accidentally asking for the same database twice. That is a separate business rule, with its own matching and user experience.

## Cross the provider boundary carefully

After the inbox transaction creates O7, a worker calls the provider outside that transaction. Holding an open database transaction across a network call would retain locks and still fail to make the remote effect rollback with local state.

If the provider supports an idempotency key, use O7 within its documented scope and retention window. If it supports lookup by operation reference, reconcile before repeating an uncertain call. If neither is available, record uncertainty and require controlled recovery. A caller can time out after the provider has allocated the resource.

A local inbox cannot guarantee a single billable external effect. The design combines local transactional guarantees with provider-specific reconciliation.

## Walk through three separate failure experiments

1. **Lose the HTTP response.** Commit an approval and its scoped receipt, then suppress the response. Repeat the same key and body. Expect the original decision identity after access revalidation.
2. **Change the retry body.** Reuse that key with another expected revision. Expect a documented conflict and no new decision.
3. **Lose the acknowledgement.** Commit M9's inbox and job, then interrupt settlement. Redeliver M9. Expect one job and a completed delivery.
4. **Repeat the business intention.** Deliver a fresh message identity referring to O7 with the original terms. Expect the existing logical job or a documented duplicate classification.
5. **Lose the provider response.** Configure the simulator to allocate before timing out. Reconcile by O7. Expect one identifiable allocation and an audit trail of attempts.
6. **Repeat after cancellation.** Retry the original delivery after Requests has cancelled. The operation must remain suppressed or reconcile to release, according to its known provider state.

Inspect durable rows and provider effects, not only HTTP or broker status. A consumer can acknowledge successfully while its independently committed business write was lost.

## Locate the last confirmed effect before retrying

Follow one approval through D4, the allocation instruction M9 and the provider operation O7. At each interruption, inspect the records at the boundary that actually performed the work.

| Where execution stopped | Last confirmed record | Recovery action |
| --- | --- | --- |
| The relay lost its acknowledgement from the broker. | D4 and the outgoing M9 record. | The relay may send M9 again with the same message identifier. |
| The consumer stopped before its database transaction completed. | The delivery attempt. The inbox record and job may have rolled back together. | On redelivery, inspect the inbox and apply the local effect if it is still owed. |
| The consumer saved the job and lost its acknowledgement to the broker. | The consumer's inbox entry and job O7. | Acknowledge the repeat delivery after recognising the committed effect. |
| The provider call timed out. | The attempt for O7. The provider outcome is uncertain. | Consult the provider's existing-operation lookup or supported idempotency contract. Escalate if neither can resolve the attempt. |
| The consumer rejects a missing required field on every delivery. | A recorded contract failure. | Quarantine the message under the delivery policy and fix the contract or mapping before an authorised replay. |

A network interruption and an invalid field can both produce retries in an operator dashboard. Diagnose the cause before deciding how to respond. A brief interruption may clear on its own. An unchanged invalid message will still be invalid tomorrow. Make that distinction visible in the failure reason and in the action an operator can take. Chapter 31 traces those reasons across the service.

## Set retention from recovery requirements

Deduplication needs retained evidence. If the inbox entry expires before an old message can be replayed, that replay may run the handler again. A durable operation constraint can still protect the business effect, but the application must state its full recovery contract.

Retain client receipts for the promised retry window. Retain inbox records for the maximum intended redelivery and replay window. Retain operation history long enough to reconcile remote effects and explain decisions. These windows need justified values when the deployment and support expectations are known.

A retained identifier can itself become sensitive when it links users and activity. Store enough context for diagnosis without copying raw tickets, credentials or prompts into every record.

## Inspect an HTTP receipt as business evidence

A retained response is useful only if it identifies the same intended operation. Store the validated-input fingerprint, committed result and scope together. A repeat arriving while the first attempt is still committing may need to wait or retry the lookup; it must not create another case simply because the receipt was absent at the first read.

The uniqueness constraint arbitrates concurrent first attempts. Returning a cached HTTP 201 before the first transaction commits would expose an identity the application might later roll back. Use the final committed receipt as the recovery source.

Retention creates a public boundary. If the key is reused after its documented retention window, the service may no longer have enough evidence to return the old result. Preserve logical case and operation guards where the business requires longer-lived protection.

## Explain duplicates to operators

Separate the number of attempts from the number of logical effects. A healthy recovery drill can contain repeated sends and redeliveries. Its correctness criterion is the intended number of committed effects, together with an explainable record of the attempts.

A duplicate counter rising during a relay restart can therefore be expected. A second provider allocation for O7 is a different event and should be investigated. Metrics that collapse both into “messages handled” obscure whether recovery preserved the business intention.

When a payload differs under the same message identity, do not hide the conflict as an ordinary duplicate. It can indicate an application bug, a manual replay mistake or an integrity problem. Preserve the classification and avoid applying a partially understood change.

## Handle an expired deduplication record

Imagine M9 is replayed after its inbox row has been removed, while O7 still exists. The handler runs again, reaches the job constraint and discovers the original operation. That can still be safe if its result is explicitly handled.

If O7 was also deleted while the provider allocation remains, the application has lost the evidence needed to prevent another effect. Recovery and retention policy must consider the external lifetime, not just database storage costs. The exercise should therefore include an old replay and a documented answer for whether automatic handling, rejection or operator reconciliation is appropriate.

## Specify what it means for two requests to be the same

An idempotency key is useful only when its scope and input comparison are defined. For approval, a meaningful scope includes tenant, authenticated caller, operation name and retry key. The stored request fingerprint should cover the validated intention, including case, expected revision and decision choice.

A **fingerprint** is a reproducible representation or digest used to compare those inputs. Computing it over arbitrary incoming JSON bytes can classify harmless property ordering as a new input. Conversely, excluding the reviewed revision can treat approval of different terms as identical. Choose canonical validated fields and document their encoding.

The retained result should refer to the original accepted decision. It should not rerun the policy and manufacture a new decision under today's clock while claiming to return yesterday's receipt. Current access governs disclosure of the retained result. Historical decision data explains the accepted action.

Two simultaneous first attempts with the same key need a database uniqueness rule and transaction protocol. A process-local dictionary protects only one process and disappears on restart. The losing insert should resolve the committed receipt or produce a documented conflict, rather than leave a second partial decision.

## Work a collision through the consumer boundary

Suppose M9 originally contains O7 for three days. A later delivery also uses M9 but requests seven days. This is more than ordinary duplicate delivery. The same identity has been associated with a different intention.

A consumer must follow its documented payload-mismatch policy. In the pinned Sinew consumer design, retained identity and payload checks can expose that conflict. Do not silently acknowledge it as an ordinary replay while hiding the changed terms. Investigate the publisher, operator replay tooling or envelope construction.

Now give the changed payload a new message identity M10 but retain O7. The inbox correctly sees a new message. The operation's uniqueness and terms comparison must still reject a conflicting second intention. This is why the consumer needs both delivery identity and business identity.

Finally, send a new approved replacement with O8 and a linked case. That can be legitimate new work. Deduplicating only by employee and resource type would incorrectly suppress it. The business decides when a new intention exists.

## Follow the provider's actual contract

Provider idempotency is scoped and time-bounded according to that provider's contract. Ask whether the key covers account, operation and region, how long it is retained, and what happens if arguments differ. Ask whether lookup can establish the result after a timeout.

If the provider has no suitable key or lookup, the application cannot promise exactly one external effect under every ambiguous failure. It can retain Uncertain, stop blind automatic retries and ask an authorised operator to reconcile. That is a useful recovery design when stronger proof is unavailable.

A transactional inbox can still guarantee one committed local job for a message. Keep that claim separate from the unresolved external effect. The operator should be able to see the job, attempts, last known response and original intended terms.

## Use a worked retention boundary

Assume a transport can replay messages older than the consumer's retained inbox entries. Deleting those entries allows an old delivery to look new. A permanent uniqueness rule on O7 may still protect allocation, while an activity table keyed only by a new local identifier could duplicate its entry.

Review retention for each effect rather than choosing one universal number. Store original decision identity on activities. Keep operation constraints for the lifetime of the obligation. Retain enough receipt evidence for the supported client retry period. Where deletion is required, document which replay paths remain safe and which must be refused or migrated.

## Exercise and worked reasoning

An operator exports E9, edits a recipient address and republishes it with the same message ID. What should happen? Under a strict contract the message identity refers to the original payload. A changed payload under the same ID is a conflict. A corrected notification should be a new authorised operation with its own identity and a link to the original decision.

Now delete the inbox but retain the unique O7 job. Redeliver M9. The handler may execute again, but the operation constraint should prevent a second logical job. Record which guarantee survived and which evidence disappeared. This distinction is essential when planning retention and disaster recovery.

[Book contents](../CONTENTS.md) · [Previous chapter](14-reliable-messaging-with-the-transactional-outbox.md) · [Next chapter](16-eventual-consistency-and-distributed-workflows.md)
