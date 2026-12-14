# Chapter 32. Reliability, security and production readiness

Oliver looks up Maya’s original allocation (O7) in the provider simulator and finds the database it created (Ref7). The team then restores an earlier snapshot of the application database. The restored job says the allocation is still pending, while the provider still has the database.

Every process can start successfully while the restored application is about to repeat an effect. Restoring files and reopening traffic is therefore only part of recovery. The team must decide which service it can safely resume and what evidence it needs for the uncertain interval.

**Production readiness** is a judgement about a workload's agreed behaviour and operating arrangements. **Reliability** concerns whether intended outcomes hold under relevant conditions. A **failure domain** contains components that can fail together. These concepts become useful when tied to the actual approval-to-resource journey.

## Define the outcome before choosing the target

A **service-level indicator**, or **SLI**, measures an outcome. A **service-level objective**, or **SLO**, sets a target for that measurement and its scope. A **recovery point objective**, or **RPO**, states the acceptable data-loss interval. A **recovery time objective**, or **RTO**, states the acceptable restoration interval for a defined service. [Reliability targets](https://learn.microsoft.com/en-us/azure/well-architected/reliability/metrics)

Use an illustrative objective: 95% of approved simulator cases reach Ready within five minutes of approval commit under a stated arrival rate. This is an exercise target, not a measured ServiceMind promise.

Suppose 100 approved cases include 94 Ready within the interval, four blocked by evidence and two unresolved. Under that readiness definition, the result is 94%, which misses the objective. Dropping the six other cases from the denominator would conceal the experience.

An objective about reaching an actionable state could count a correctly explained block differently. Choose that definition before measurement. It answers a different question. Human review wait also belongs to a different interval from approval-to-ready processing.

For P12, define plan readiness independently of a database task's readiness. Required repository and workspace outcomes must also satisfy the accepted plan. An optional welcome notification need not determine completion if the plan policy makes it an observer.

## Follow a dependency loss to the promises it affects

```mermaid
flowchart TB
    accTitle: Figure 32.1
    accDescr: Web, relay and fulfilment share a database failure domain. The relay and worker also share a messaging dependency. The provider holds separate state and current authority comes from its own source. Restoring one dependency leaves the others with their own histories.
    Web[Requests host] --> DB[Shared database failure domain]
    Relay[Relay role] --> DB
    Worker[Fulfilment role] --> DB
    Relay --> Broker[Messaging failure domain]
    Broker --> Worker
    Worker --> Provider[Independent provider state]
    Web --> Authority[Identity and current authority source]
```

*Figure 32.1. Separate logical owners can share operational dependencies. Provider state can survive an application-database loss.*

A database outage can prevent new approvals from committing. A broker outage can leave approval available when its instructions are retained locally. A missing authority source can prevent a delegated read or resource start under the chosen freshness policy.

Do not combine those conditions into one blanket “system down” label. Define the available service at each stage and tell the operator which promises are suspended. Redundancy can reduce infrastructure interruption while leaving application defects such as duplicate creation untouched.

Keep independent state independent in the drill. Resetting the simulator with the restored database would hide the surviving external resource and produce a misleading recovery result.

## Restore the record, then reconcile the outside world

Use a backup that contains D4 and the original O7 before its provider result was saved. Record the restore point and the incident interval. The provider inventory remains current.

The expected history is explicit.

| Restored record | Independent observation | Safe interpretation |
| --- | --- | --- |
| O7 pending | Provider lookup confirms Ref7 | The resource exists even though the restored local result is missing. |
| O7 pending | Provider cannot establish the outcome | The operation remains uncertain. |
| R42 cancelled | Provider confirms Ref7 | Readiness remains withdrawn and targeted cleanup is owed. |
| Old challenge unused | It may have been consumed after the backup | The restored flag alone cannot prove it is unused in the full history. |

The last row connects recovery with Chapter 26. Under this recovery procedure, invalidate restored outstanding challenges and issue fresh ones before reopening evidence intake. That avoids accepting a presentation based solely on a rolled-back one-time flag.

Review authority records too. A restored local grant can predate a revocation. Re-establish current assignments or suspend the affected actions under the adopted policy. The fact that a backup contains an allow does not make it current.

If operations accepted after the restore point are absent locally, the application needs independent evidence to discover them. Provider inventory, an accepted external journal or another retained record may help. If no source can establish that set, report unresolved loss. Do not claim complete recovery merely because known O7 was repaired.

```mermaid
flowchart TB
    accTitle: Figure 32.2
    accDescr: The old snapshot can return O7 to Pending while the provider still holds Ref7 and current grants have changed. Pause ambiguous effects, check each source, then resume permitted work and retain the unresolved cases.
    Backup[Restore the application snapshot] --> Local[Local O7 pending again]
    Backup -. does not rewind .-> Provider[Provider still holds Ref7]
    Backup -. does not rewind .-> Authority[Current grants may differ]
    Local --> Reconcile[Pause ambiguous effects and reconcile]
    Provider --> Reconcile
    Authority --> Reconcile
    Reconcile --> Resume[Resume permitted work and retain unresolved cases]
```

*Figure 32.2. Restoring one database rewinds neither provider effects nor current authority. Both must be reconciled before ambiguous execution resumes.*

## Implement a staged resumption procedure

Place the restored job beside the provider’s current record. The job says O7 is pending. The provider says O7 already produced Ref7. Each is a plausible account of its own system at a different instant. If workers resume immediately, the first action after a technically successful restore could be a second allocation. Resume reads under the stated recovery policy, keep ambiguous external writes paused, and have Oliver reconcile O7 with the provider before deciding which work can run.

```mermaid
sequenceDiagram
    accTitle: Figure 32.3
    accDescr: The operator records the restored interval and pauses ambiguous writes. After checking current grants, challenges and original provider operations, they retain confirmed outcomes and cleanup. Compatible roles then resume in stages and account for the original obligations.
    participant O as Recovery operator
    participant D as Restored database
    participant A as Authority review
    participant P as Provider inventory
    participant W as Runtime roles
    O->>D: Restore selected point and record the interval
    O->>W: Keep ambiguous external writes paused
    O->>A: Re-establish current grants and challenge policy
    O->>P: Reconcile retained operation identities
    P-->>O: Confirmed resources and unresolved outcomes
    O->>D: Record current accepted outcomes or cleanup
    O->>W: Resume compatible roles by stage
    W-->>O: Account for original obligations
```

*Figure 32.3. Recovery restores a service through reconciled state and current authority. Network availability alone cannot establish safe external execution.*

Work through the implementation.

1. **Select the restore point.** Preserve backup identity, schema version and application manifest.
2. **Identify retained and potentially lost work.** Include outgoing rows, inboxes, jobs, challenges and cleanup.
3. **Protect the resumption boundary.** Pause new ambiguous creation while allowing the chosen diagnostic and read services.
4. **Reconcile current authority.** Repair stale grants and invalidate outstanding challenge context under the adopted policy.
5. **Query original provider operations.** Recover Ref7 by O7 rather than creating a replacement.
6. **Apply current case intent.** Accept availability only where policy allows it. Otherwise retain the original resource for cleanup.
7. **Resume compatible consumers.** Repeated messages may appear after restoring handling evidence. Business constraints and original provider identities still matter.
8. **Account for every exercise operation.** Classify confirmed, blocked, compensated, uncertain and lost outcomes.

This is a design walkthrough for the real backup and provider adapters. The independent simulator makes it possible to inject the disagreement. The full recovery claim requires running that procedure against the actual environment.

## Review access and operating authority together

A **threat model** names assets, actors, boundaries and plausible ways those boundaries can be crossed. Apply it to the same recovery path rather than producing an unrelated checklist.

| Asset | Failure or attack condition | Boundary to test |
| --- | --- | --- |
| Case privacy | Forged tenant or restored stale grant | Current scoped resource policy |
| Decision integrity | Agent or worker attempts human approval | Actor kind, reviewer relationship and guarded write |
| Provider authority | Operator blindly creates after a timeout | Original-operation reconciliation |
| Evidence integrity | Altered or replayed presentation | Protocol verification and one-time current acceptance |
| Recovery control | Broad replay action reaches another tenant | Operator policy and consumer-specific recovery |

Test an allowed action and an intended denial under each runtime identity. Keep deployment, migration and operator permissions separate from ordinary application access. A private endpoint or valid token does not replace those application relationships.

Cost also belongs to readiness. Active replicas, database capacity, model compute, backup retention and diagnostic storage affect the adopted operating plan. Use workload assumptions and measured usage before choosing sizing. There is no universal resource configuration that follows from the diagram alone.

## Finish with an operating decision

A readiness review should answer who measures the agreed outcomes, who responds to a stranded operation, how long data and deduplication evidence are retained and what happens after a restore. Attach unresolved work to those concrete promises.

A successful local test establishes its tested conditions. It does not qualify a real identity provider, cloud network, issuer status service or external provider automatically. The useful publication example still has to behave correctly under the failures it teaches.

### Exercise the restored case

Restore the snapshot before Ref7 was recorded while retaining the simulator resource. Predict what a worker sees before running. Require it to find the original resource or retain uncertainty without another blind create.

Then repeat with a cancellation in the surviving history and a restored old challenge. Explain which actions may resume first, which authority must be refreshed and what evidence could still be lost.

Once Oliver can account for Ref7 after a restore, Alex proposes a faster path through the application. Sarah has one condition for a fair comparison. The faster path must still refuse the callers the original path refused. Chapter 33 puts that condition into the benchmark itself.

[Book contents](../CONTENTS.md) · [Previous chapter](31-observability-diagnostics-and-operational-recovery.md) · [Next chapter](33-understanding-the-cost-of-application-architecture.md)
