# Chapter 15. Sagas, compensation and long-running processes

At version 6 of Chapter 14's history, Maya's case is Cancelled. It had been Ready: Requests accepted Ref7, the provider's reference for the database that the original allocation (O7) created. Priya's decision, D4, stays in the history.

No rollback can remove the database, because the provider committed the allocation in its own system. ServiceMind has to ask for a new action. **Compensation** is a new operation that counters an earlier effect. Releasing Ref7 is the compensating action for an allocation Maya no longer wants. It has its own identity, K7, its own authority and its own outcome, and it can fail and need recovery like any other external call. The release is also **cleanup**: work the application still owes so that what exists outside it matches the current business decision. Cancelling the case changes the decision. The cleanup is finished only when the provider confirms the release.

In that order the release is easy to target, because Requests already holds Ref7 when Maya cancels. Now move the cancellation earlier. This branch leaves the main history after Fulfilment has asked the provider to allocate O7 and before the reply arrives. Maya cancels, and Requests records the cancellation. Moments later the provider reports that O7 succeeded and returns Ref7. The reply is genuine, but it arrived after the business intention changed. Dropping it would lose the information needed to remove the database. Accepting it as readiness would reverse Maya's cancellation. ServiceMind needs to remember both facts and arrange the same release, K7.

## Describe what remains owed

A **state machine** defines an operation's states and the transitions permitted between them. A transition combines the current state, an input, a guard from Chapter 9 that must still hold, and the consequences to commit.

The case and external operation have related but different states. Requests can say Cancelled while Fulfilment says Outcome uncertain or Release pending. Keep the business decision separate from cleanup progress so a terminal user decision does not hide an operational liability.

| Field or record | Meaning after cancellation |
| --- | --- |
| Maya's case R42, review revision 2 | The three-day terms Priya accepted. |
| Priya's decision D4 | The historical human approval. |
| Operation O7 | The original intended allocation. |
| Cancellation intent | The case owner no longer permits offering this allocation. |
| Provider reference Ref7 | The resource confirmed for O7. |
| Release identity K7 | The one intended cleanup of Ref7. |
| Replacement O8 | Separately authorised work, outside K7's target. |

Before choosing a saga library, write the transitions.

| Retained condition | Incoming observation | Accepted consequences |
| --- | --- | --- |
| O7 ready with Ref7 | Cancellation of the case | Keep D4 and Ref7, and stage K7 to release Ref7. |
| O7 pending and current case permits readiness | Success for O7 and Ref7 | Retain Ref7 and offer the outcome to Requests for current-state acceptance. |
| O7 cancellation remembered, no reference yet | Success for O7 and Ref7 | Preserve cancellation, retain Ref7 and stage K7. |
| O7 release pending for Ref7 | Repeat of the same success | Keep the existing K7. |
| K7 pending for Ref7 | Matching release confirmation | Mark that cleanup complete. |
| O8 active | Late success or release result for O7 | Reconcile O7 without changing O8. |
| Cancellation remembered before O7 starts | Delayed start instruction | Suppress creation and retain the explanation. |

The last row matters because messages can overtake one another. Remembering cancellation prevents a late start instruction from reviving work the case already withdrew.

## Choose who coordinates the process

A **saga** coordinates a business process across several local transactions under an explicit partial-completion and failure policy. **Orchestration** gives a coordinator responsibility for deciding the next commands from stored progress. **Choreography** lets participants react to one another's events without one central process controller.

For the single allocation, an owned operation record and guarded transitions may be sufficient. It already has the state needed to decide whether to suppress creation, reconcile an attempt or release a known reference. A separate general process framework adds value when several required operations, deadlines and dependencies make the process difficult to understand locally.

The reference design uses explicit coordination where completion and cancellation need an accountable owner. Each task owner still governs its own writes and provider reconciliation. Independent notifications remain observers. They do not determine whether allocation or cleanup is complete. In the companion, Requests is that accountable owner: it decides readiness and asks for each release, while Fulfilment owns its tasks and the provider calls.

Figure 15.1 draws the allocation's states for both orders of cancellation.

```mermaid
stateDiagram-v2
    accTitle: Figure 15.1
    accDescr: An allocation can move from Pending to OutcomeKnown when Ref7 arrives. Cancellation while pending retains the need to learn the outcome. Either late success or cancellation of a known allocation leads to ReleasePending. Matching confirmation of K7 and Ref7 moves it to Released.
    [*] --> Pending
    Pending --> OutcomeKnown: Provider confirms Ref7
    Pending --> CancelledAwaitingOutcome: Cancellation while result unknown
    CancelledAwaitingOutcome --> ReleasePending: Late success retains Ref7 and K7
    OutcomeKnown --> ReleasePending: Cancellation requires release
    ReleasePending --> Released: Matching confirmation for K7 and Ref7
    ReleasePending --> ReleasePending: Reconcile or retry original K7
```

*Figure 15.1. The operation retains external progress and cancellation intent. Requests separately controls whether the case is available to Maya.*

The diagram omits a definitive provider refusal and the no-call suppression branch to concentrate on cancellation and release. The transition table covers suppression. The implemented state model must also classify refusal and unresolved recovery explicitly, rather than treating every error as release pending.

**Alternatives.** A workflow engine replaces the hand-written operation record with orchestration code. It records each completed step in an event history and replays the code after a restart, so that code must be deterministic. Microsoft's engines are Durable Functions and the Durable Task SDKs for .NET; the SDKs run on the Durable Task Scheduler, a generally available Azure backend. Dapr Workflow has been stable since Dapr 1.15 and runs on the Dapr runtime. Temporal is MIT-licensed, has a stable .NET SDK and runs self-hosted or as Temporal Cloud. All three provide durable timers and waits for external events. Choose one when a process has many branches, waits days for people or timers, or must run old and new definitions side by side. Sinew 1.0.0 integrates with none of them. [Durable Task orchestrations](https://learn.microsoft.com/azure/durable-task/common/durable-task-orchestrations) · [Temporal Workflow Definition](https://docs.temporal.io/workflow-definition)

## Implement the late-success transition

Follow the input from the provider adapter. It identifies the tenant, the original allocation O7 and the database reference Ref7. The adapter must establish that the result belongs to the configured provider attempt. A resource name that merely resembles Maya's requested database is insufficient.

The local persistence transaction should perform the following work.

1. **Locate and protect O7.** Use the tenant and original operation identity. Lock or conditionally update its current version so competing handlers cannot accept incompatible transitions.
2. **Classify the input.** Compare the retained provider reference and terms. An identical result is repeatable. A conflicting reference under the same attempt requires investigation.
3. **Retain the result.** Store Ref7 even when cancellation prevents readiness. An unwanted success still creates a real resource to account for.
4. **Read the retained cancellation intent.** If the operation has been withdrawn, select release rather than readiness. Requests also rejects a late readiness outcome under its current-state guard.
5. **Create the release instruction, K7, once.** Record the target O7 and Ref7 with the release obligation. Constrain the identity so repeated outcomes cannot create new independent cleanup operations.
6. **Stage the release instruction.** Put the outgoing K7 command and changed operation state in this same transaction.
7. **Commit and then acknowledge.** A repeated incoming delivery can find the accepted transition. The provider release runs later, outside the transaction.

The onboarding demo's Fulfilment module implements most of this transition. `TaskSettlement` decides it inside the transaction that records the provider outcome: it retains the provider reference and rereads the job, so a result that arrives after Maya cancelled becomes `release-pending`. The release then uses the deterministic key `release-<operation>`, which plays the part of K7. The same transaction stages `ResourceProvisionedV1` for Requests, which finds the case cancelled, records the reference and stages `ReleaseResourceV1` under that key, so Fulfilment receives the release it already holds. Workers lease one task at a time with `FOR UPDATE SKIP LOCKED`, so several can run, and a task the provider keeps failing becomes `needs-attention` after eight attempts by default. Two parts of the transition are not implemented. In Fulfilment, a conflicting reference for the same operation overwrites the earlier one instead of raising an investigation; Requests only logs the conflict and changes nothing. Every provider error is treated as uncertain and retried, with no separate definitive refusal. [Task settlement](../../src/Modules/Fulfilment/ServiceMind.Fulfilment/Domain/TaskSettlement.cs)

A concrete implementation can retain a transition record like the following.

```json
{
  "operationId": "O7",
  "providerReference": "Ref7",
  "cancelRequested": true,
  "cleanup": {
    "releaseId": "K7",
    "targetOperationId": "O7",
    "targetReference": "Ref7",
    "state": "pending"
  }
}
```

Every field has a purpose. O7 connects the result to its original allocation. Ref7 names the exact resource. The cancellation flag records intent independently of external progress. K7 lets the worker investigate an uncertain release without inventing another cleanup. The target fields keep the replacement allocation, O8, outside this action.

Sinew's pinned saga and consumer examples supply durable mechanisms to examine when building this adapter. The transition policy and resource matching remain application responsibilities. [Pinned process and late-outcome examples](https://github.com/thomas-tran/sinew/tree/v1.0.0/tests/Sinew.Messaging.Tests/Checkout)

## Move the interruption through cleanup

Oliver sees two records side by side. Maya’s database case (R42) says Cancelled. The allocation job (O7) now holds the provider’s database reference (Ref7). If he deletes the second record to make the screen look tidy, which database will the cleanup worker release? Keep Ref7 and give its release an identity of its own, K7. Follow K7 through Figure 15.2 twice, first losing the request before it reaches the provider and then losing the reply after release. The user’s cancellation stands in both histories. What Oliver must investigate changes.

```mermaid
sequenceDiagram
    accTitle: Figure 15.2
    accDescr: After Requests commits cancellation, Fulfilment remembers it while O7 is still in flight. The provider returns Ref7. Fulfilment commits Ref7 and release K7 together. After a restart it finds K7, sends the release and reconciles the same K7 if the reply disappears.
    participant M as Maya
    participant R as Requests
    participant F as Fulfilment process
    participant D as Fulfilment database
    participant P as Provider
    F->>P: Allocate under O7
    M->>R: Cancel R42
    R->>R: Commit cancellation and outgoing work
    R-->>F: Cancel O7
    F->>D: Retain cancellation intent
    P-->>F: Success for O7, Ref7
    F->>D: Commit Ref7 and release K7 together
    Note over F,D: Stop and restart before release
    F->>D: Discover pending K7
    F->>P: Release Ref7 under original K7
    Note over F,P: Reply may disappear
    F->>P: Reconcile original K7
    P-->>F: Confirm target release
    F->>D: Mark matching K7 complete
```

*Figure 15.2. A restart after the late-success transaction finds retained cleanup. A lost release reply requires investigation of K7, with Ref7 still identifying its target.*

At the first stop, Ref7 and K7 are both present. Restarting cannot require Maya to cancel again. At the second stop, the provider may already have released Ref7. Repeating a new generic “delete database” action would discard the very identity needed to understand that uncertainty.

The adapter's recovery depends on the provider contract. A supported idempotency key or operation lookup can establish the result. Otherwise preserve unresolved cleanup and expose it to the authorised operator. A retry helper can schedule attempts but cannot determine whether another external effect is safe.

Test both orderings. In the main history, Requests accepted readiness before Maya cancelled, so the cancellation itself must withdraw availability and arrange the same targeted release. A system that tests only the late-success branch can leave an already exposed resource usable.

## Retain deadlines across restart

A **deadline** is the instant at which the process's waiting policy changes. A timeout notification says that wait budget elapsed. It does not prove the provider failed.

Store the deadline with the operation or use a durable scheduler whose work is retained with the relevant transition. An in-memory timer disappears when the process stops. On restart, discover overdue work from records.

Now deliver a timeout and success concurrently. If success is accepted first under current policy, the timeout must recognise that state. If cancellation commits first, late success becomes cleanup. A guarded transition establishes an inspectable local order. Delivery order across systems is not itself the source of authority.

A delayed timeout must not reset ReleasePending to Pending. That would erase a stronger fact and could permit another creation attempt. Classify the current state before every transition.

## Carry the process through a new release

Long-running work can outlive the binary that started it. Keep enough process definition and contract information for a later host to interpret retained states and scheduled actions.

For the original allocation, O7, a deployment must preserve the original terms, the provider reference and the release instruction, K7. A new handler cannot silently reinterpret K7 as release of whichever database Maya currently uses. If stored state changes shape, define the migration and compatibility rules before switching writers.

A new process definition may change future behaviour. Existing approved work retains its accepted terms and completion policy unless an authorised amendment changes them. Chapter 28 follows that compatibility problem through a deployment. The present requirement is to retain the information that deployment must preserve.

### Work the acceptance cases before adding more tasks

Use independent histories with the same transition table.

1. **Cancellation after readiness.** Accept Ref7, then cancel. Require K7 for Ref7 and no change to access the case did not create.
2. **Cancellation before start.** Retain cancellation, then deliver the old start. Require no provider creation.
3. **Late success.** Cancel after provider acceptance, deliver the database reference Ref7 and stop before release. Require pending K7 after restart.
4. **Lost release reply.** Let release succeed, hide its reply and investigate using the original identity. Require a known result or visible uncertainty.
5. **Replacement present.** Create the separately authorised replacement allocation O8 with its own database reference. Replay the O7 success and K7 completion. Require O8's database to remain untouched.
6. **Repeated success.** Deliver Ref7 twice. Require one intended K7 and an explainable handling history.

The demo's production verification script runs the onboarding workflow against a provider fixture. It checks a broker outage, duplicate delivery, provider reconciliation and cancellation, and it delivers a late success after cancellation and requires one release. Compare its cases with these six and add the ones it lacks. Evaluate actual records and provider state, rather than treating an HTTP response as the complete result.

## Run, expect, break

**Run.** From the repository root, build the onboarding demo in Release and run its end-to-end script with a new data directory.

```powershell
dotnet build -c Release src/ServiceMind.Demo
$data = "artifacts/demo-check-$([Guid]::NewGuid().ToString('N'))"
./scripts/Test-ServiceMindDemo.ps1 -Binary src/ServiceMind.Demo/bin/Release/net10.0/ServiceMind.Demo.exe -DataPath $data
```

**Expect.** The script prints one line per scenario. Two of them follow this chapter:

```text
Maya: lost provider reply recovered one resource. Timeline caught up, assistant revocation held, and cancellation preserved existing access.
Maya: a cancellation during an uncertain provider result released only that allocation.
```

The first ends with the main history. Maya cancels the plan P12 after it is complete. Her existing repository access stays, and each resource the plan created is released once under the key `release-<operation>`. The second is the late-success branch. Maya cancels a second plan while its database result is uncertain, and the late result becomes a release under the same kind of key.

**Break.** In `AfterOutcome` in `src/Modules/Fulfilment/ServiceMind.Fulfilment/Domain/TaskRules.cs`, change the cancelled branch's `TaskStates.ReleasePending` to `TaskStates.Preserved`, rebuild and rerun with a new data directory. The late-cancellation check then throws `Cancellation failed to release the late allocation.` The plan reports itself settled while the provider's database still exists, which is why a late success must stage the release instruction, K7, in the same transaction that retains the provider reference, Ref7.

ServiceMind can now carry an exact request through approval, interruption and cleanup. Chapter 16, *Where artificial intelligence belongs in an application*, asks what changes when the request is not exact.

[Book contents](../CONTENTS.md) · [Previous chapter](14-eventual-consistency-and-distributed-workflows.md) · [Next chapter](16-where-artificial-intelligence-belongs-in-an-application.md)
