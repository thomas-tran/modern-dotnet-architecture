# ServiceMind reference architecture

## The promise at approval

When ServiceMind tells Priya that she approved Maya’s database, Requests has committed a decision about specific terms and recorded the work owed. Maya can read that decision while the broker is offline. She can use the resource only after the provider has returned an identifiable allocation and Requests has accepted that outcome against the current case.

The reference design traces the full workflow from intake to a reconciled provider outcome. The local Requests API implements intake, review, approval and cancellation with SQLite. It saves the outgoing work for later delivery. Chapter 6 runs the API and Chapter 14 opens the transaction to show which records must commit together. [Submission walkthrough](chapters/06-understanding-vertical-slice-architecture.md) · [Outbox exercise](chapters/14-reliable-messaging-with-the-transactional-outbox.md)

The wider product request prepares Maya for an Inventory assignment, including repository access, a workspace, collaboration tools, a temporary database and training. R42 is the first resource case developed in the implementation. The separately reviewed plan P12 coordinates the remaining outcomes and checks whether R42's current allocation can satisfy its database task. A plan reference never authorises a duplicate O7.

## Module and trust boundaries

```mermaid
flowchart TB
    accTitle: Figure R.1
    accDescr: Requests receives verified callers, credential outcomes and versioned AI candidates. It retains decisions and outgoing work. The relay sends that work to the broker for Fulfilment and independent observers. Fulfilment retains provider outcomes and sends them back to Requests.
    Actor[Human or delegated agent] -->|Validated entry| R[Requests]
    Holder[Credential holder] --> V[Evidence verifier]
    V -->|Verified assertion| R
    Model[Optional local model] --> A[Analysis]
    A -->|Versioned candidate| R
    R --> DB[(Owned decision and outbox)]
    DB --> Relay[Relay]
    Relay --> B[Broker]
    B --> F[Fulfilment]
    B --> O[Notifications and Timeline]
    F --> P[Provider simulator]
    P -->|Original resource outcome| F
    F -->|Retained outcome| B
    B -->|Outcome for original case| R
    class Actor,Holder person
    class DB store
    class Relay,B messaging
    class P,Model external
```

*Figure R.1. This logical ownership view groups primary paths. Requests owns decisions; verifier and model results establish different facts. Notifications and Timeline are grouped for space but receive independently. Boxes do not imply separate processes.*

| Owner | Facts it may write | Boundary another module uses |
| --- | --- | --- |
| Requests | Case, raw input version, accepted terms, review revision, reviewer assignment, challenge, minimal evidence receipt, decision, cancellation and visible availability | Submit, accept terms, review, approve, cancel and permitted read slices |
| Analysis | Suggestion, source input version, extractor version, supporting phrase and reason for clarification | Returns candidate terms. Requests checks the expected input version before accepting them. |
| Fulfilment | Job, provider attempt, external reference, uncertainty and release progress | Consumes a directed instruction. Publishes an outcome carrying the operation identity. |
| Notifications | Delivery job, recipient lookup and delivery outcome | Consumes an approval fact using its own queue and inbox. |
| Timeline | Activity entries, processed decision identities and projection progress | Consumes the same fact independently. A delayed timeline can be rebuilt from authorised source history. |

The catalogue is a versioned input to Requests policy in this edition. Analysis may read permitted catalogue entries. A suggested duration never changes a catalogue limit. Each writer owns the outbox entries created by its changes. The relay can claim, retry and settle those entries without granting the web process provider privileges.

## Domain model and identifiers

```mermaid
erDiagram
    accTitle: Figure R.2
    accDescr: One case can hold multiple terms revisions and suggestions. Each revision can have evidence receipts and at most one approval. An approval can initiate multiple operations. Each operation retains its provider attempts and at most one release.
    CASE ||--o{ REVISION : contains
    CASE ||--o{ SUGGESTION : receives
    REVISION ||--o| APPROVAL : authorises
    REVISION ||--o{ EVIDENCE_RECEIPT : supports
    APPROVAL ||--o{ OPERATION : initiates
    OPERATION ||--o{ PROVIDER_ATTEMPT : tracks
    OPERATION ||--o| RELEASE : compensates
```

*Figure R.2. This is the resource-case model. A case can await clarification before a reviewable revision exists. A cohort extension can initiate several resource operations; P12 remains a separate plan with its own task ledger. Relationships impose no cross-module writes.*

The relationship marks are explained with Figure 10.1 in [Chapter 10](chapters/10-modelling-business-rules-approvals-and-concurrency.md). Zero or more operation rows allows the interval before a consumer records its job; the outgoing instruction remains owed throughout.

Use tenant plus case identity for all case lookups. R42 identifies Maya’s case. Its input version changes whenever she edits the text. The review revision changes when Requests accepts complete, materially different terms. The two counters can diverge. A spelling correction may require fresh analysis without creating a new reviewable revision. If an edit makes the current terms uncertain, withdraw them from review until Requests accepts terms for the current input. An older browser must then fail its approval guard even if it presents the last known revision.

D4 identifies Priya’s decision on revision 2. O7 identifies the requested database allocation. M9 and E9 identify the fulfilment command and approval event respectively. A second delivery of M9 still refers to O7. A replacement allocation gets a new operation identity. A correlation identifier groups records when investigating a case. It cannot determine whether an individual operation has already succeeded.

P12 has its own review revision, task identities and accepted outcomes. Its database task can reference R42 under a current reuse rule without creating another O7. Releasing that resource after plan cancellation requires accepted cancellation scope, current authority over R42 and no other active use. A case-state version orders status changes independently of input and review versions.

## Lifecycle and invariants

```mermaid
stateDiagram-v2
    accTitle: Figure R.3
    accDescr: AwaitingTerms becomes PendingReview when terms are accepted. Invalidated terms can move it back while material changes can replace a pending revision. Approval can lead to Ready on a permitted matching outcome or Blocked on evidence expiry. Cancellation remains visible even with a release outstanding.
    [*] --> AwaitingTerms
    AwaitingTerms --> PendingReview: Complete terms accepted
    PendingReview --> AwaitingTerms: Input invalidates terms
    PendingReview --> PendingReview: Material terms revised
    PendingReview --> Approved: Authorised decision commits
    Approved --> Ready: Current operation confirmed and eligible
    Approved --> Blocked: Evidence expires
    AwaitingTerms --> Cancelled: Cancel
    PendingReview --> Cancelled: Cancel
    Approved --> Cancelled: Cancel
    Ready --> Cancelled: Withdraw availability and release
    Blocked --> Cancelled: Close before replacement review
```

*Figure R.3. These are user-visible case states, independent of provider job state. A cancelled case can still have an outstanding release. A blocked attempt keeps its decision history when a linked replacement goes through review.*

The manager must be human, in the correct tenant, assigned to the resource and distinct from the requester. Requests scopes the lookup, checks the relevant local grant through commit and requires the expected pending revision at the write. For an authorised manager, a stale revision gives a conflict and an opportunity to reopen the case. For a caller without visibility, use the same public result as a missing case.

For the contractor journey, Daniel presents evidence for case R84 and its current revision. O84 identifies the original allocation, Ref84 identifies its provider result and O85 is the separate allocation for the replacement case. Require issuer trust, signature and disclosure verification, holder binding, verifier audience, fresh nonce, expiry and an approved association between the holder and signed-in account. Atomically consume the challenge and record the minimal outcome. The verifier shares the eligibility result and validity window with the review path. Exclude the credential, exam score and raw disclosures from events, prompts and routine telemetry. Holder binding is a design choice for this exercise under [RFC 9901](https://www.rfc-editor.org/rfc/rfc9901.html#section-3.3).

Require current evidence both before initiating a provider call and before exposing its result. When verification is unavailable, keep the allocation pending or blocked for reconciliation. If validity expires in flight, retain the provider result and release the exact allocation. For renewal, close the blocked case and create a linked replacement with fresh evidence, review and operation identity. This preserves one decision per approved revision and prevents an old O84 reply from changing O85. P12 and P84 are separate plans: each completes only when every required task has an accepted outcome. R42 readiness alone cannot complete P12. Partial plans expose pending, blocked and released work separately. Continuous entitlement monitoring after activation requires a separate operating policy.

## Follow one transaction across the message topology

| Trigger and writer | Changes that commit together | Delivery, repeat or failure |
| --- | --- | --- |
| Maya submits to Requests | Case and caller-scoped submission receipt. If automatic analysis is promised, stage its instruction in this transaction. | Lost HTTP response with the same key and input recovers the case after an access check. A changed payload under the key conflicts. |
| Analysis finishes a suggestion | Candidate and its outcome for the input version, with durable return message if the work crosses a broker | Requests accepts only a candidate for the current input. An old suggestion stays diagnostic. |
| Priya approves in Requests | Guard the local reviewer grant, revision and state. Write D4, the successful HTTP retry receipt, M9 and E9 on one database transaction. | If either message fails to stage, roll back the approval. A confirmed commit returns approved and awaiting fulfilment. |
| Maya cancels an approved or ready case | Requests marks the case cancelled, withdraws availability and stages cancellation for O7. If Ref7 is already known, stage its targeted release. | If a late success later reports Ref7, use the same release identity for O7 and Ref7. |
| Fulfilment receives M9 | Consumer-scoped inbox and job O7 in the same transaction | Acknowledge after commit. Before initiating the provider call, recheck current request and evidence. Reconcile an uncertain reply by O7. |
| Provider returns Ref7 | Fulfilment records Ref7 against O7 and stages its outcome event | If the process died before recording Ref7, use the provider lookup or operator reconciliation before another allocation. |
| Requests consumes the outcome | Its inbox and guarded readiness update, or its inbox and a release instruction targeting Ref7 | If cancellation already won, preserve it. If readiness won first, a subsequent cancellation withdraws access and stages the release. |
| Notifications or Timeline receives E9 | Each commits its own inbox and its own job or projection entry | One paused subscriber catches up through its previously bound queue. Replays preserve one local effect per subscriber within retention. |

The names below are logical wire names for the reference design. The application needs a registered contract and a configured destination for each route. Start with version 1, small explicit payloads and independent checks for tenant and resource authority. Keep each event’s message ID stable across transport retries. The approval command and fact can arrive in either order.

| Message | Producer → destination → consumer | Consumer needs |
| --- | --- | --- |
| FulfilRequest | Requests → fulfilment command queue → Fulfilment | Tenant, R42, approved revision, O7, accepted service and duration |
| RequestApproved | Requests → approval fan-out exchange → Notifications queue and Timeline queue | Tenant, R42, revision, D4 and decision time. Each subscriber looks up only additional information it may read. |
| CancelOperation | Requests → fulfilment command queue → Fulfilment | Tenant, R42, O7 and cancellation identity. Record cancellation even if M9 arrives later. A job arriving for an already cancelled O7 stays suppressed. |
| ResourceProvisioned | Fulfilment → outcome channel → Requests subscription | Tenant, R42, revision, O7 and Ref7 |
| ReleaseResource | Requests → fulfilment release queue → Fulfilment | Tenant, R42, O7, Ref7 and stable release key. Match both reference and operation before cleanup. |
| ResourceReleased | Fulfilment → outcome channel → Requests subscription | Original operation, release key and confirmed outcome for audit and operator visibility |

A consumer joining after publication needs a backfill from authorised history and a handoff that captures concurrent updates. Two replicas processing one subscription share its queue and inbox scope. Two independent subscribers have distinct queues and inbox scopes. On Azure map the logical command destination to a Service Bus queue and the approval exchange to a topic with separate subscriptions. Repeat the recovery exercise on that transport. [Event-driven architecture guidance](https://learn.microsoft.com/en-us/azure/architecture/guide/architecture-styles/event-driven)

## Decision index for the first edition

| Decision | Choice and consequence | Alternative and reason to reconsider |
| --- | --- | --- |
| ADR-01 · Deployment | Start with a .NET modular monolith. Keep schema and write ownership within modules. A local call can answer a time-sensitive query. | Extract a worker when provider privileges, measured scaling needs or failure isolation justify a separate deployment. |
| ADR-02 · Source structure | Group operations into vertical slices. Put stable approval rules in plain C# and make a conditional commit explicit in the store contract. | A small read can directly project permitted fields. Introduce an interface when a concrete second dependency or invariant needs it. |
| ADR-03 · Delivery | Join business writes and outgoing records in PostgreSQL. Use Sinew staging, relay and consumer inbox with RabbitMQ locally. Queue age and pending outbox age require independent observation. | A single durable job table can suffice for one local worker. Independent subscribers and cross-host recovery justify the broker. |
| ADR-04 · AI authority | Start with a deterministic fixture, then compare a small local model on held-out tickets. Treat its output as a versioned suggestion. Authorise each tool call against current caller and resource. | Keep rules alone when inference adds little accuracy or saves little review time. Change the model only after rerunning the evaluation. |
| ADR-05 · External evidence | Prefer directory evidence for internal staff. Use core SdJwt.Net for Daniel’s portable training assertion. Require a new review after expiry. | A live partner check can be simpler for one issuer and one relying organisation. Revisit renewal if repeat reviews become operationally costly. |
| ADR-06 · Runtime | Qualify the small eligibility host under Native AOT. Measure cold response, memory and warm throughput independently of provider and model latency. | Keep a JIT host for dependencies that need it. Reconsider the boundary with parity and workload measurements on the actual target. |

## Design review walkthrough

1. **Establish the first review.** Maya submits seven days and confirms the catalogue terms for R42. Expect review revision 1. A separate incomplete-ticket experiment uses “until the end of the sprint” and must remain awaiting terms. A model result for previous text cannot open review.
2. **Race an edit and approval.** Priya sees seven days. Maya commits three days first. Expect no decision or outgoing approval messages from the stale attempt. Refreshing and approving the current revision can create D4.
3. **Stop RabbitMQ before approval.** Expect D4, M9 and E9 in the commit, no provider effect and an honest pending state. Bring the relay back independently of queue depth. No second human decision is needed.
4. **Pause only Timeline.** Allow Fulfilment and Notifications to proceed. Restore Timeline and repeat E9. Expect one allocation job, one notification job and one activity. Compare authoritative state with the delayed projection.
5. **Expire Daniel’s evidence in flight.** Record the provider’s reply, withhold ready state and stage targeted release. Fresh evidence belongs to a linked replacement. A repeated old outcome must leave the replacement allocation untouched.

To exercise the storage rules locally, start with the [concurrent approval lesson](chapters/10-modelling-business-rules-approvals-and-concurrency.md) and the [outbox lesson](chapters/14-reliable-messaging-with-the-transactional-outbox.md). Use the five scenarios above to test those rules against your workflow on its actual storage, transport and provider.
