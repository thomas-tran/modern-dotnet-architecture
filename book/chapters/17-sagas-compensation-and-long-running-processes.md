# Chapter 17. Sagas, compensation and long-running processes

A **saga** is a durable coordinator for a process composed of several local transactions. It records progress, sends commands and reacts to outcomes. A **compensating action** is a new business operation intended to counter an earlier effect, such as releasing a database that was created before cancellation.

Compensation has its own rules and failure paths. A release can fail, a provider may retain audit history, and some actions cannot be reversed. The coordinator therefore needs an explicit state model, stable identities and an operator path for unresolved work.

ServiceMind begins with one allocation. A guarded operation state machine may be sufficient. As onboarding grows into several tasks and deadlines, a persisted coordinator can make the overall process easier to understand. This chapter develops that transition without claiming the planned ServiceMind saga is already implemented. [Saga pattern](https://learn.microsoft.com/en-us/azure/architecture/patterns/saga)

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

Suppose the first edition has five required tasks and a later release adds a security review task. Existing approved plans describe five tasks. Their coordinator must retain that completion rule unless an authorised amendment changes it.

Store the approved plan and process definition identity. The new host can support both old and new definitions while pending work drains. If migration is required, specify its mapping, affected states and rollback consequences. A process upgrade that silently injects a new required task can leave every old plan incomplete without a user decision explaining why.

This is one reason to begin with the smallest guarded state machine that expresses the workflow. A saga library provides durable mechanics, but its stored process remains a long-lived application contract.

## Exercise and worked reasoning

Run the transition table on paper for two cases. In the first, cancellation reaches the coordinator before the start instruction. In the second, the provider reply is lost after allocation.

The first requires remembered cancellation that suppresses a later O7. The second requires reconciliation that can discover Ref7 before deciding whether to retry or release. A saga provides a durable place to track those facts. It cannot supply provider capabilities that do not exist.

Then add replacement O8. Deliver an old O7 success and repeat its cleanup twice. Write the records that prove Ref8 remains intact and K7 remains one intended release. This is the acceptance scenario to implement before presenting ServiceMind's coordinator as verified.

[Book contents](../CONTENTS.md) · [Previous chapter](16-eventual-consistency-and-distributed-workflows.md) · [Next chapter](18-where-artificial-intelligence-belongs-in-an-application.md)
