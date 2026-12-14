# Chapter 17. Sagas, compensation and long-running processes

Maya cancels while the database provider is still working. By the time the provider replies, it has already created the database. The application now owes a release even though Maya's request is closed. A process with several independent steps needs a way to remember this kind of unfinished work.

A **saga** coordinates a business process across several local transactions, with an explicit policy for partial completion and failure. An **orchestrated saga** uses a durable coordinator that records progress, sends commands and reacts to outcomes. A **compensating action** is a new business operation intended to counter an earlier effect, such as releasing a database that was created before cancellation.

Compensation has its own rules and failure paths. A release can fail, a provider may retain audit history, and some actions cannot be reversed. The coordinator therefore needs an explicit state model, stable identities and an operator path for unresolved work.

ServiceMind begins with one allocation. A guarded operation state machine may be sufficient. As onboarding grows into several tasks and deadlines, a persisted coordinator can make the overall process easier to understand. Use the walkthrough to decide where the business process needs a coordinator and what that coordinator must retain. [Saga pattern](https://learn.microsoft.com/en-us/azure/architecture/patterns/saga)

## Distinguish orchestration and choreography

**Orchestration** gives a coordinator responsibility for deciding the next command from recorded progress. **Choreography** lets participants react to each other's events without one central process controller.

Both can support independent modules. Orchestration makes required sequencing and completion criteria visible in one process model. It introduces a coordinator that must be operated and versioned. Choreography keeps reactions local but can make a multi-step prerequisite or cancellation policy hard to discover.

For the five-task onboarding plan, choose an explicit process coordinator in the reference design. It knows which tasks are required and when a plan is complete. Each task owner still controls its own local operation and recovery.

## Model the late success before choosing a library

Maya cancels O7 while the provider is working. The provider later reports Ref7. That report is genuine. It is simply no longer a reason to make the case ready.

| Recorded operation state | Incoming fact | Required next action |
| --- | --- | --- |
| Pending O7 | Success for O7 | Record Ref7 and ask Requests whether readiness is still permitted. |
| Cancelled O7 | Success for O7 | Preserve cancellation and arrange release of Ref7. |
| New O8 pending | Old success for O7 | Reconcile O7 independently, leaving O8 untouched. |
| Release pending | Repeated late success | Reuse the original release identity. |
| Release pending | Release confirmation | Close the release only if reference and identity match. |

This table specifies the invariant more clearly than a generic rollback method. The resource reference and operation identity prevent cleanup from deleting a replacement allocation with the same human-friendly name.

```mermaid
stateDiagram-v2
    [*] --> Pending
    Pending --> Allocated: Current success accepted
    Pending --> Cancelled: Cancellation
    Cancelled --> ReleasePending: Late allocation confirmed
    Allocated --> ReleasePending: Cancellation and known reference
    ReleasePending --> Released: Release confirmed
    ReleasePending --> ReleasePending: Retry same release
```

*Figure 17.1. Provider state and cancellation intent are both retained. Repeated cleanup is a controlled operation, not an erasure of history.*

## Keep state and outgoing work together

When the coordinator changes to ReleasePending, it must also stage the release instruction in the same local transaction. Otherwise it can record that cleanup is needed and lose the message that performs it.

Incoming outcomes need the same inbox-and-effect discipline. A repeated provider success should not create another independent compensation. Persist a stable release key derived from the intended cleanup identity and enforce its uniqueness.

A deadline is also state. If the coordinator is restarted after the deadline, it needs to discover that timeout rather than depend on an in-memory timer. When using a scheduler, record the scheduled work with the relevant state transition and guard its eventual delivery against already completed progress.

Sinew's pinned saga and message-consumer facilities provide mechanisms to investigate when implementing this process. The business transition table remains ServiceMind's responsibility. Upstream tests in another domain can inform the exercise but do not establish that this application's state machine has passed. [Pinned late-outcome tests](https://github.com/thomas-tran/sinew/tree/v1.0.0-rc.2/tests/Sinew.Messaging.Tests/Checkout)

## Follow cancellation and compensation

```mermaid
sequenceDiagram
    participant M as Maya
    participant R as Requests
    participant C as Process coordinator
    participant P as Provider
    C->>P: Start O7
    M->>R: Cancel case
    R->>R: Record cancellation and outgoing command
    R-->>C: Cancel O7
    C->>C: Preserve cancellation intent
    P-->>C: Success, Ref7
    C->>C: Record Ref7 and stage release K7
    C->>P: Release Ref7 under K7
    P-->>C: Confirm release
```

*Figure 17.2. The late success supplies a reference for targeted compensation. The coordinator retains the cancelled business intention while reporting cleanup progress.*

1. **Create the operation.** Associate O7 with the approved case and revision.
2. **Record the cancellation.** Requests commits the user's decision and sends cancellation for O7.
3. **Preserve uncertain progress.** A timeout or cancellation does not prove the provider did nothing.
4. **Classify the success.** Match tenant, operation and provider reference. An unwanted allocation becomes cleanup work.
5. **Commit compensation.** Record the stable release identity and outgoing command together.
6. **Complete or escalate.** Accept a matching release confirmation or retain a visible blocked cleanup for an operator.

Try the opposite order. If success is accepted before cancellation, the subsequent cancellation must withdraw readiness and initiate release. Testing only cancellation-first leaves this second history unprotected.

## Expand to a task graph

An onboarding plan may require repository access, a database, collaboration tools, a workspace and training assignments. Some can proceed in parallel. Others have prerequisites. Store task identities and required dependencies with the approved plan revision.

Completion is a business rule. Five attempted tasks do not establish five successful outcomes. A plan with four completed tasks and one blocked task must remain incomplete or explicitly actionable. Define what the user can do with partial access and what cancellation should release.

Compensation can differ by task. Revoke a newly granted role only if this operation created it. Do not remove a role the employee already held before onboarding. Provider adapters need enough evidence to distinguish newly created effects from pre-existing resources.

## Handle process upgrades

A durable coordinator can outlive a deployment. Its stored state must remain readable by the new version. Adding a task to new plans should not silently add work to an already approved old plan.

Record a process or plan version and maintain handlers for outstanding versions during migration. A new timeout policy may apply prospectively or require a documented conversion. Compatibility includes waiting work and historical decisions, not only incoming DTOs.

An operator replay must use the original task and operation identities where recovering the original intention. A genuinely new approved action gets a new identity. Otherwise a deduplication mechanism may suppress needed work or a replay may create duplicate effects.

## Distinguish process completion from cleanup completion

A user can cancel onboarding while operators still owe cleanup. Treating cancellation as a single terminal state can hide that operational liability. Retain a business cancellation decision and separate progress for each compensating operation.

For the database task, record whether the allocation was never started, remains uncertain, is confirmed and awaiting release, or has been released. Each state implies a different next action. A generic failed flag gives neither the user nor operator enough information to decide safely.

The coordinator should expose the unresolved obligations without claiming that cancellation failed as a user decision. Maya can have a cancelled request and an operator-visible release still pending.

## Bound retries and timeouts by effect

Repeatedly querying a provider's operation status may be acceptable under a read budget. Repeatedly issuing a new creation request is a stronger action. Repeated release calls require the provider's documented idempotency or explicit reconciliation.

A timeout policy should therefore name the operation and its effect. A common retry helper can implement backoff and cancellation, but the business decides whether the next attempt may repeat an external effect. Keep that decision out of a generic “retry all failures” wrapper.

Record why work is waiting. A deadline can trigger investigation or compensation only under the chosen process policy. It does not prove the provider's state.

## Version a waiting process

Suppose version 1 of the onboarding workflow has five required tasks and version 2 adds a security review. Existing approved plans describe five tasks. Their coordinator must retain that completion rule unless an authorised amendment changes it.

Store the approved plan and process definition identity. The new host can support both old and new definitions while pending work drains. If migration is required, specify its mapping, affected states and rollback consequences. A process upgrade that silently injects a new required task can leave every old plan incomplete without a user decision explaining why.

This is one reason to begin with the smallest guarded state machine that expresses the workflow. A saga library provides durable mechanics, but its stored process remains a long-lived application contract.

## Define a transition as guarded local work

A **state machine** names the states an operation can occupy and the transitions allowed between them. A transition has a current state, an input, a guard and committed consequences. A guard is the condition that must hold before the transition is accepted.

For O7, late success while cancellation is recorded has a specific transition. The input contains the original operation and Ref7. The guard confirms they belong to that operation. The consequences record the reference and create one release obligation K7. The case remains unavailable. Save those local consequences together.

The provider release occurs after that commit. It must not run inside a long-held database transaction in an attempt to make the network call atomic with local storage. A database rollback cannot make a remote provider forget a completed release. The release job instead retains a stable identity and reconciliation policy.

This transition can be implemented with a small operation record before a general saga framework is justified. A framework can help with persistence, correlation and scheduling. It cannot determine the correct business guard or which resource a compensation is allowed to touch.

## Handle a timeout and a late success together

A **deadline** is the instant after which the workflow changes its intended behaviour. A timeout notification tells the coordinator that its wait budget has elapsed. It does not prove the provider failed.

Suppose the deadline fires while the success message is in transit. Both messages can be legitimate. If success commits first under current authority, the timeout becomes a no-op or follows the policy for an already allocated resource. If cancellation commits first, late success supplies the reference for cleanup. A guarded transaction makes the accepted ordering inspectable.

Retain the outcome even when it does not advance the happy path. Dropping a late success loses the evidence needed to remove the resource. Returning the operation to Pending because a timeout handler ran later can also erase the recovery decision. Each handler must classify the current state.

## Decide compensation policy task by task

The onboarding plan contains effects with different reversal properties. A temporary database may be released. Repository access may be removed. A welcome notification cannot be unsent. A training assignment may remain as a useful record even after the wider plan is cancelled.

Define whether the business requires all-or-nothing access, partial useful completion or explicit manual review. Then identify the action for each completed task. Compensation is a new authorised operation with its own identity, owner and outcome. Its success criteria may differ from restoring every byte of the previous world.

If a release fails repeatedly, the coordinator can retain CleanupRequired and surface the resource reference to the authorised operator. That state is operationally meaningful even though the user's request is already cancelled. The case can show **Cancelled** while the release operation still shows **Cleanup required**.

## Walk a restart while cleanup is pending

1. **Record cancellation and Ref7.** Confirm that K7 is retained as owed work.
2. **Stop the coordinator before sending release.** Restart it with no process memory.
3. **Discover K7 from storage.** The workflow should not require a user to repeat cancellation.
4. **Lose the release response deliberately in the simulator.** Keep the original release key on recovery.
5. **Reconcile the release.** Establish the provider's recorded result or retain explicit uncertainty.
6. **Close only the matching operation.** A replacement O8 and its resource remain unaffected.

This is a design acceptance walkthrough until the companion simulator and durable coordinator exist. The expected records and assertions should guide their implementation. A framework sample passing in another domain does not substitute for these application-specific cases.

## Exercise and worked reasoning

Run the transition table on paper for two cases. In the first, cancellation reaches the coordinator before the start instruction. In the second, the provider reply is lost after allocation.

The first requires remembered cancellation that suppresses a later O7. The second requires reconciliation that can discover Ref7 before deciding whether to retry or release. A saga provides a durable place to track those facts. It cannot supply provider capabilities that do not exist.

Then add replacement O8. Deliver an old O7 success and repeat its cleanup twice. Write the records that prove Ref8 remains intact and K7 remains one intended release. This is the acceptance scenario to implement before presenting ServiceMind's coordinator as verified.

[Book contents](../CONTENTS.md) · [Previous chapter](16-eventual-consistency-and-distributed-workflows.md) · [Next chapter](18-where-artificial-intelligence-belongs-in-an-application.md)
