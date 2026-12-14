# Chapter 16. Eventual consistency and distributed workflows

Maya's case says **Ready**, but the activity list still ends with **Approved**. The database is available. The component that updates the list has fallen behind. Before changing either screen, identify where the current status comes from and where the activity list gets its information.

**Consistency** concerns whether related information obeys the rules the application promises. **Eventual consistency** allows different owners or views to reflect a change at different times, provided the system has a defined way to converge. A **distributed workflow** spans separate execution and failure boundaries, even when its participants are initially hosted together.

ServiceMind's approval, provisioning and timeline do not finish simultaneously. This chapter explains what users can observe during that interval and how to prevent delayed information from authorising an invalid action. The examples are design walkthroughs for the durable application; Chapter 14 provides a runnable local model of two independent consumers.

## Separate authority from a useful copy

Requests owns D4 and the state of Maya's case. Timeline owns a projection of activity derived from delivered facts. Fulfilment owns operation O7 and the provider reference. A page can combine those views, but it must preserve their meanings.

At 09:12 approval commits. At 09:13 Fulfilment creates a job. Timeline is paused and still shows yesterday's edit. The case can be approved while that projection lags. Reading the absence of a timeline entry as proof that no approval exists would give the projection authority it does not have.

A user-facing design can show the authoritative status separately and identify when the activity view was last updated. A pending marker is more helpful when it names what is pending. Awaiting manager review, queued for allocation and reconciling provider outcome require different actions.

```mermaid
flowchart LR
    D[Requests decision D4] --> F[Fulfilment job O7]
    D --> N[Notification record]
    D --> T[Timeline projection]
    F --> R[Accepted resource outcome]
    R --> V[Requests visible readiness]
```

*Figure 16.1. One decision creates several independently progressing records. A projection is a copy for a purpose, while Requests retains the authority to accept readiness.*

## Explain read-your-own-write

**Read-your-own-write** means that after a caller's successful change, their subsequent read reflects that change within the promised scope. If Priya receives confirmed approval and immediately reads an asynchronously updated projection, she may see the old pending state.

For the confirmation page, read the authoritative decision or return its committed representation directly. A later general reporting page may tolerate delay. State that tolerance in the interface and contract instead of letting users infer it from inconsistent screens.

The API should not claim that every observer already reflects D4. The successful write can return the decision ID, revision and current local state. A client can use those values to display confirmation while a broader view catches up.

## Handle events that arrive out of order

Message order across independent destinations is not a universal business clock. Cancellation can reach a consumer before an older approval fact. A provider success can arrive after the user cancelled. A new message ID does not make its business meaning current.

A projection can retain immutable activities by decision identity and display their business timestamps. A current-state projection needs a rule for comparing source versions or reconciling missing transitions. A rule that blindly applies whichever event arrives last can revive cancelled state.

For example, suppose Requests emits changes with a monotonic case sequence. A projection that already applied sequence 5 receives sequence 4. It can classify the older event as historical and avoid overwriting current state. If it receives sequence 7 before 6, decide whether 7 is a self-contained snapshot, whether to buffer, or whether to refresh through a permitted query. The contract must state which approach is valid.

Adding sequence numbers alone does not make a partial payload sufficient to reconstruct skipped state. The producer and consumer need an agreed transition model.

## Walk through a paused consumer

```mermaid
sequenceDiagram
    participant P as Priya
    participant R as Requests
    participant F as Fulfilment
    participant T as Timeline
    P->>R: Approve revision 2
    R-->>P: D4 committed
    R-->>F: Deliver O7
    Note over R,T: Timeline subscriber paused
    F-->>R: Provider outcome accepted
    P->>R: Read authoritative case
    R-->>P: Ready
    R-->>T: Deliver retained approval and outcome facts
    T->>T: Deduplicate and update projection
```

*Figure 16.2. Pausing the activity subscriber leaves a backlog without removing authoritative progress. Catch-up reconstructs its own view from the messages it is entitled to receive.*

1. **Bind the subscription before publication.** Ensure the paused queue exists so there is a durable place for the event.
2. **Approve the case.** Confirm D4 and its outgoing obligations in the owning store.
3. **Let allocation progress.** Keep Fulfilment active and inspect O7 independently of Timeline.
4. **Read both views.** Record what the authoritative case and projection each show. A disagreement can be expected and still require clear presentation.
5. **Resume the subscriber.** Apply each event once per consumer and observe convergence.
6. **Reorder one delivery.** Send an older activity after the current state. Confirm history is preserved without regressing current state.

The absence of queued events during a relay outage is a different observation. The event may still be in an outbox. Diagnose pending publication before assuming a subscriber has nothing to do.

## Define convergence and stuck work

“Eventually” needs an operating interpretation. A temporary backlog should drain when dependencies recover. A malformed contract that is retried forever will not converge without intervention.

Define a terminal business outcome, a retry policy and an escalation path. A quarantined event may be an actionable failed stage rather than an invisible hole in history. Support needs to know which identity is blocked and why.

Measure the age of the oldest outstanding work, not just average processing duration. A system can report fast successful operations while one case remains stranded. Distinguish waiting for a human, waiting for delivery and waiting for an uncertain provider result.

## Make cancellation part of the workflow

A case can be cancelled while O7 is queued, running or already allocated. Each state needs a guarded transition. If no allocation started, suppress the job. If the provider may have acted, reconcile. If Ref7 is confirmed, stage release of that exact reference.

A stale reporting screen must not issue an unguarded provision or release. An operator action enters through the owner, checks current operation state and creates a durable recovery instruction. This preserves authority even when the screen is eventually consistent.

For external evidence, a training receipt may expire during the queue delay. The worker checks the current prerequisite before acting. Preserving the historical approval and blocking execution are compatible states. Chapter 27 extends that timeline.

## Design a current-status projection deliberately

Suppose Timeline adds a summary field called CurrentState. It receives approval, cancellation and provider outcomes. Applying the most recently received event to that field is attractive, but receipt order can differ from business order.

Choose whether the projection stores an event history, a producer snapshot or a reconstructed state machine. A history can append a late fact without changing the authoritative current state. A snapshot can use a source sequence to replace older snapshots. A state machine needs enough events and guards to interpret every transition.

The choice affects backfill. Replaying only approval facts can rebuild approval history but cannot establish whether each case is now ready or cancelled. A view claiming current state needs the relevant subsequent facts or a permitted snapshot from the owner.

## Account for an unavailable owner

A consumer that performs a current permitted lookup creates a dependency on Requests. During an outage it may need to wait rather than invent missing data. This is a legitimate cost of keeping the event payload small and current details authoritative.

Alternatively, the producer can include the facts needed for the reaction at the time of the event. That reduces the consumer's lookup dependency while creating another retained copy. Decide field by field. A notification about the decision may need the accepted resource label, while a release operation needs current operational authority.

These choices should be visible in the contract review. “Eventually consistent” does not exempt an application from identifying exactly which facts may be stale and which must be current at action time.

## Make convergence a testable claim

Pause Timeline, publish a known set of approvals and cancellations, then restore it. Compare the expected decision identities with its entries. Check duplicates, missing events and state regressions separately.

If the subscriber had no bound queue during publication, resuming it cannot recover messages that were never retained for it. That is a topology/backfill failure rather than ordinary consumer lag. If it has a retained queue but rejects a contract, it needs repair and replay. The same empty screen can arise from different causes, so the test must inspect the actual boundary.

## Read a mixed-age page without making a mixed-age decision

A **projection** is a view derived from information owned elsewhere. A page can combine an authoritative case status with a delayed activity projection. That is useful when each field's meaning remains clear. It becomes unsafe when the page silently uses an old display value to authorise a new effect.

Suppose the header says Cancelled because it reads Requests, while Timeline still ends with Approved. The facts are compatible. Approval happened, and cancellation happened later. Label the activity view as history and expose its refresh position. Do not overwrite the header with the last activity simply to make the page look uniform.

A status query should also return allowed next actions derived from current policy where appropriate. The client still cannot use a cached allowed action as a permanent grant. When the action is invoked, the owning write checks current state again. A stale button can produce a safe conflict and a refreshed explanation.

## Choose between snapshots and changes

A **snapshot message** describes a selected state at one source version. A **change message** describes a transition or delta. A consumer's out-of-order strategy depends on which contract it receives.

If version 7 contains a complete permitted status snapshot, the projection can replace version 5 and later ignore version 6 for current status. If version 7 says only duration decreased by one day, skipping version 6 may compute the wrong result. The consumer must buffer, recover the gap or query the owner under the agreed contract.

A sequence number therefore needs an owner, scope and interpretation. Is it per case or per tenant? Does every change receive a number? Are all those changes visible to this subscriber? Waiting for a number that belongs to a private change can leave a public projection stuck forever.

ServiceMind can keep immutable activities keyed by fact identity while choosing a separate current-state projection strategy. Historical activities and current status answer different questions. One does not need to be forced into the other's ordering model.

## Establish the conditions for convergence

Eventual consistency requires progress conditions. The producer must retain or recover accepted work. The intended destination must exist. The consumer must become available, understand the contract and successfully commit its effect. Permanent validation failures require repair or an explicit terminal outcome.

The word eventual supplies no deadline. A business requirement can add one, such as an agreed maximum age for an actionable projection under a defined workload. That objective needs measurement and response ownership. Retries alone do not establish it.

Use a **checkpoint** to record the position a projection has safely processed when the source supports such a position. A checkpoint must advance with its committed effect. Advancing it first can skip work after a crash. If the source has only message identities, define catch-up through the available delivery and replay mechanism instead of inventing a global position.

## Walk the cancellation race from both observations

1. **Read current readiness.** Requests has accepted O7 and shows Ready.
2. **Commit cancellation.** Requests withdraws availability and stages the targeted cancellation instruction.
3. **Pause the activity consumer.** Its last visible entry can still say resource ready.
4. **Read the authoritative case again.** It must show cancellation and cleanup progress according to policy.
5. **Resume projection delivery.** The activity history acquires the cancellation without erasing the earlier allocation.
6. **Repeat an older outcome.** It must not revive Ready because the owning state guard still rejects it.

The design preserves historical truth and current intention together. That combination is more useful than forcing all records to have one immediately identical label.

## Exercise and worked reasoning

Support asks for a button that marks every old pending request as failed. Consider a case whose provider succeeded but whose outcome event is delayed. Setting failed could prompt a replacement allocation and duplicate cost.

A safer operation classifies the unresolved boundary, reconciles O7 and records the resulting transition through the owning module. The reporting view can offer the action, but its old snapshot cannot determine the effect.

Write two service objectives: one for approval confirmation and one for approval-to-ready latency. Exclude human review from the second interval by starting at approval commit. State which pending classes count as errors or actionable outcomes. These definitions connect user experience to the recovery model developed next.

[Book contents](../CONTENTS.md) · [Previous chapter](15-idempotency-inboxes-and-duplicate-delivery.md) · [Next chapter](17-sagas-compensation-and-long-running-processes.md)
