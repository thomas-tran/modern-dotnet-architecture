# Sinew feature coverage through ServiceMind

The target use case is [team onboarding and temporary access](SERVICEMIND-USE-CASE.md). This map uses the companion's pinned Sinew 1.0.0 documentation. The stable release includes fixes to store claims, polling, recurring schedules, RabbitMQ recovery and route manifest checks since the earlier release candidate. ServiceMind exercises the dispatch and messaging paths through its own workflows. Treat each upstream feature as a candidate until the matching application and transport tests pass. [Sinew 1.0.0 release record](https://github.com/thomas-tran/sinew/releases/tag/v1.0.0)

## Core journey

| Mechanism and source | ServiceMind reason | Chapters | Required demonstration |
| --- | --- | --- | --- |
| [Generated dispatch and registration](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/handlers/index.md) | Keep operations discoverable and wiring explicit. | 9, 34 | Trace a generated query route and diagnose a missing handler. |
| [Validation](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/handlers/validation.md) | Reject incomplete catalogue terms before acceptance. | 9, 20, 22 | Invalid duration and unsupported task have classified failures and no accepted writes. |
| [Behaviours and hooks](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/handlers/middleware.md) | Observe calls and apply bounded cross-cutting work. | 9, 31, 33 | Trace which stages run for success, denial and failure. Do not use an after-handler hook as an after-commit guarantee. |
| [Access and caller kinds](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/security/access.md) | Distinguish employee, human reviewer, agent and worker. | 9, 23, 24 | Agent may read authorised progress but cannot approve. Alternate entry paths preserve the same rule. |
| [Manifest review](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/security/manifest.md) | Make access widening visible during a plan-tool change. | 23, 30 | Adding Agent to an approval route changes the reviewed manifest. Policy implementation and endpoint registration still need review. |
| [Retry receipts](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/durability/idempotency-receipts.md) | Recover Priya's lost reply without another decision. | 13, 15 | Same validated intention returns the retained result. A changed revision conflicts. Receipts require explicit opt-in. |
| [Outbox and relay](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/messaging/outbox-and-relay.md) | Retain accepted work while transport is down. | 14, 29 | A failed staging operation rolls back approval. A successor relay recovers a stale claim without changing message identity. |
| [Consumer and inbox](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/messaging/consumer-and-inbox.md) | One required effect per owner despite delivery repeats. | 15, 16 | Two replicas share one logical consumer scope. Timeline and Notifications retain independent effects. Changed payloads are classified. |
| [Scheduling](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/messaging/scheduling.md) | Remind a reviewer and retire temporary resources. | 17, 22, 31 | Restart before due time, then process the retained instruction. A handler checks current state when cancellation loses a race with sending. |
| [Lightweight sagas](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/messaging/lightweight-sagas.md) | Coordinate a bounded allocation and its compensating release. | 17, 22 | Explicit registration, state conflict, timeout, retained completion and a late Ref7. Saga handlers perform no I/O. Consumer-host saga subscriptions remain an upstream gap in this pinned version. |
| [Streaming queries](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/handlers/streaming.md) | Explain plan progress or stream a bounded answer to an authorised user. | 19, 23, 36 | Cancel enumeration and release resources. Check current access in a long-lived handler. The built stream gate checks at entry, not per item. HTTP streaming needs an application endpoint. |
| [Quarantine](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/durability/quarantine.md) | Investigate a rejected contract without losing the original intention. | 12, 31 | Opt-in consumer quarantine, classified reason and authorised replay or discard. Apply resource scoping in the application operator policy. |
| [Caller deadlines](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/hyperscale/admission.md) | Bound nested assistant calls and interactive waiting. | 23, 36 | An expired caller is denied entry and excessive nesting stops. Consumer backpressure and provider quotas require separate controls. |
| [Testing and conformance](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/testing.md) | Exercise dispatch and qualify messaging adapters appropriately. | 9, 14–17, 30 | Use the dispatch test host for its supported pipeline. Build messaging fixtures separately with the selected store and transport. |
| Generated JSON and Native AOT | Deploy a small eligibility or progress service with a qualified dependency set. | 34, 35 | Match public behaviour before comparing startup. Qualify every additional dependency and process separately. |

## Advanced extensions for the same product

| Extension and source | Useful workload | Scope before promotion into the main path |
| --- | --- | --- |
| [Ordered processing](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/messaging/ordered-processing.md) | Serialise updates for one plan while unrelated plans progress. | Upstream proof is in memory. Test the selected real transport and multiple processes. Retain state guards even with ordered consumption. |
| [Outbox partitioning](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/messaging/partitioning.md) | Spread cohort work without claiming a global event order. | Measure key distribution and shard behaviour. Do not assume arbitrary cross-process per-key ordering. |
| [Batch subscriptions](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/messaging/batch-processing.md) | Aggregate synthetic activity for a cohort dashboard. | Upstream real-broker evidence is absent. Batch contracts do not get the ordinary per-message Access gate in the pinned design. Keep this lab on synthetic non-sensitive data and review its explicit consumer authority. Batching and ordered subscriptions cannot be combined. |
| [Message-body encryption](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/security/encryption.md) | Protect a deliberately selected sensitive payload beyond storage and transport encryption. | Keep credentials and unnecessary personal data out of events. Teach key custody and rotation, and preserve the upstream independent-review limit. |
| [Recurring scheduling](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/messaging/scheduling.md) | Scan for uncompleted starts or review overdue temporary access. | Start and operate the recurring scheduler explicitly. The relay host does not automatically start its loop. |
| [Azure Service Bus transport](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/transports/azure-service-bus.md) | Map the same commands and independent observers to Azure. | Repeat application recovery on the selected configuration. Transport availability does not prove ServiceMind semantics. |

The remaining handler, store, transport, retention and diagnostic options belong in an implementation index as they are selected. A feature enters the main teaching path when it solves a demonstrated condition. An optional lab can cover another capability without making every deployment carry it.

## Explicit exclusions and qualification boundaries

The pinned [workflow page](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/workflows.md) describes an unimplemented workflow-engine integration. Persist human waits in application-owned records. Any external engine bridge needs its own adapter and acceptance evidence.

Broker [request/reply](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/messaging/request-reply.md), automatic [claim-check storage](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/durability/claim-check.md) and adaptive admission controls are not implemented in the cited design. Do not invent API names or describe these as application dependencies.

Core native compilation does not qualify the whole onboarding stack. HTTP retry receipts, saga transport integration, ordered consumers and batching each retain their own evidence boundary. A later package version can change these facts, so review this map before adopting it.
