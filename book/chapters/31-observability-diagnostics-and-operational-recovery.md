# Chapter 31. Observability, diagnostics and operational recovery

**Observability** is the ability to infer an application's behaviour from its emitted evidence. A **log** records an event, a **metric** measures a quantity over time, and a **trace** follows related execution through spans. A **runbook** describes an operator's steps for a known situation.

ServiceMind's support question is concrete: why has R42 remained awaiting fulfilment for an hour? A green HTTP health endpoint cannot answer it. Oliver needs to locate the next outstanding obligation and identify who owns recovery.

Follow the case through the diagnostic walkthrough. At each stage, decide which record can tell Oliver what should happen next.

## Correlate business work across attempts

Use case, revision, decision and operation identities alongside delivery message IDs. A trace ID identifies a particular execution path. A single operation can have several traces because of retries and delayed outcomes.

Do not force an HTTP span to remain open throughout a multi-hour workflow. End it when its immediate operation completes. Link later publish, consume and provider spans with safe business metadata and causation.

Logs should record a classified failure and identifiers. Default telemetry should exclude raw ticket text, private prompts, credentials and presentations. An investigation usually needs where work stopped, not a copy of every value that passed through it.

## Observe the stages independently

| Stage | Useful evidence | What a quiet metric cannot establish |
| --- | --- | --- |
| Requests commit | Last decision and pending obligation | HTTP success does not prove delivery. |
| Outbox relay | Pending count, oldest age, last successful send | Zero broker depth does not prove no work is owed. |
| Consumer | Attempts, inbox outcome, quarantine reason | Acknowledgement alone does not prove a remote effect. |
| Provider | O7 attempts, uncertainty and external reference | A timeout does not prove failure to allocate. |
| Projection | Last applied source version and lag | A missing activity does not prove no decision. |

Observe oldest age and unresolved counts as well as throughput. An average can hide one stranded case.

## Follow an outage

```mermaid
sequenceDiagram
    participant U as Employee
    participant O as Operator
    participant R as Requests records
    participant B as Delivery records
    participant F as Fulfilment
    U->>O: R42 still awaiting fulfilment
    O->>R: Inspect decision and outgoing obligation
    R-->>O: D4 committed and M9 sent
    O->>B: Locate delivery and rejection
    B-->>O: Contract failure, quarantined
    O->>F: Check whether O7 or provider effect exists
    F-->>O: No allocation attempt
    O->>O: Repair compatibility before authorised replay
```

*Figure 31.1. Investigation follows evidence from the last committed business transition to the failed boundary. Replay follows diagnosis and reconciliation.*

If M9 remains pending, investigate the relay. If it was sent, locate the consumer's handling. If O7 exists but the provider reply is uncertain, reconcile externally. Each result directs the next step.

## Distinguish dead-lettering and quarantine

A transport dead-letter queue retains deliveries rejected under broker policy. An application quarantine can retain a copy with application-specific failure context and replay tooling. They may differ in retention and authority.

Decide where the original evidence lives, who can inspect it and how replay preserves message and operation identity. Replaying with a new ID can bypass the consumer inbox while still needing the business operation guard.

A malformed or unknown contract is unlikely to improve through endless retries. Classify it separately from transient unavailability. Bound retries and expose the final actionable state.

## Walk a recovery runbook

1. **Confirm the case.** Check caller authority and identify the current case, decision and operation.
2. **Locate the obligation.** Inspect the owning outbox and its attempt/claim state.
3. **Follow delivery.** Find consumer outcome, inbox status and quarantine or broker failure.
4. **Check external uncertainty.** Query or reconcile O7 before creating new work.
5. **Correct the cause.** Restore a permission, compatible reader or dependency.
6. **Replay under policy.** Use an authorised recovery command with stable business identity.
7. **Confirm completion.** Reconcile expected operations, visible state and remaining backlog.
8. **Record the incident.** Preserve safe evidence and update the runbook where diagnosis was unclear.

A replay button without current state checks can turn an operator into an unguarded provisioning path. It must be a reviewed operation like any other command.

## Define health according to responsibility

Liveness asks whether a process can run. Readiness asks whether it can accept its assigned work under the chosen policy. Backlog and recovery signals describe progress after acceptance.

If the web process can durably accept approval during a broker outage, making its readiness depend unconditionally on broker reachability can remove that useful behaviour. A worker may instead need broker connectivity to perform its assigned role. Document the health policy for each host.

Keep overload distinct from outage. A queue can grow while every dependency is available because the offered work exceeds sustainable completion. The performance chapters measure that boundary.

## Preserve causation without leaking payloads

A publish span can identify the event it caused, and a consume span can identify the message that started it. Include case and operation identities in a controlled metadata convention rather than serializing the full payload into every span.

An operation can have multiple delivery attempts and provider attempts. A useful trace view shows those attempts as related executions. A flattened log that records only the final success hides how recovery occurred and can make a repeated external effect harder to detect.

Sampling also affects diagnosis. If ordinary traces are sampled, retain sufficient durable business and failure records to investigate an individual stalled case. A missing sampled span cannot be treated as proof that a step never ran.

## Test the runbook with limited context

Give a reviewer only a case ID and the intended operator tools. Introduce one known synthetic failure. Observe whether they can locate the owning stage and choose the safe next action without opening production tables manually.

If the runbook requires private source knowledge to interpret an opaque status, improve the operational reason and documentation. The test evaluates the system's supportability as well as the operator's familiarity.

A successful drill records both recovery time and correctness. Fast replay that creates two resources is not an acceptable recovery outcome.

## Explain logs, metrics and spans through one operation

A **span** records one bounded execution, such as handling M9 or calling the provider. A trace connects related spans for a particular attempt. Delayed work can start a new trace with a link to earlier context. The case and operation identities provide a durable route across those separate attempts.

A log can record that O7 moved to Reconciling after a provider timeout. A metric can count uncertain operations or measure their oldest age. A trace can show how long the timed-out attempt spent connecting and waiting. Those observations complement one another.

For high-volume metrics, avoid making each case ID a separate dimension. **Cardinality** is the number of distinct dimension values. Unbounded per-case labels can make a metric system expensive and difficult to query. Keep case identities in appropriately protected logs, traces and durable operational records, then aggregate stage measurements.

## Read a synthetic diagnostic record

The following is a proposed structured log record. It illustrates fields an operator needs and does not claim to be emitted by the current eligibility application.

```json
{
  "event": "provider.outcome-uncertain",
  "environment": "local-synthetic",
  "caseId": "R42",
  "revision": 2,
  "operationId": "O7",
  "deliveryId": "M9",
  "attempt": 2,
  "reason": "response-timeout",
  "nextAction": "reconcile-original-operation"
}
```

The operation identity tells Oliver what effect is uncertain. The delivery identity identifies the incoming communication, while attempt identifies the local execution being described. The record avoids copying ticket text, tokens or provider secrets. It should lead to the protected operation view where the retained evidence can be inspected.

The field nextAction is operational guidance. The recovery tool must still authorise the operator and validate current state. Editing a log field cannot grant permission to execute a provider call.

## Decide which alert should have fired

In the R42 incident, D4 is saved, the relay sent M9 and the consumer rejected the contract. The live queue can be empty even though O7 was never registered. An alert based only on queue depth cannot identify that case.

Follow the age of outstanding obligations across ownership boundaries. A growing age for unsent outbox records points to the relay. A contract rejection points to the consumer and its quarantine records. A job with an unresolved provider attempt belongs to Fulfilment. An alert should identify the oldest affected operation and the team that can act. Keep per-case details in an authorised investigation view rather than attaching every case identifier to a metric series.

Test with an old undelivered operation and a steady flow of new successes. Completion rate can look healthy while one operation remains stranded. The age signal should lead Oliver to the original affected case.

## Keep alerts tied to actionable conditions

Queue depth can rise during a healthy burst. Oldest age can reveal a small stranded set. Error rate can be low while the relay is stopped and performs no attempts. Observe progress, age and classified failure together.

An alert needs a condition, a named stage, an owner and a runbook entry. Choose thresholds from the workload's objectives rather than copying an arbitrary value. Include the environment and deployment revision so a synthetic drill cannot be mistaken for a production incident.

A **dead-letter queue** retains deliveries that the broker or consumer policy cannot complete normally. **Quarantine** is the application's controlled isolation of work that should not be retried blindly. In either case, zero main-queue depth does not mean all obligations succeeded. The reconciliation report must account for isolated work too.

## Exercise and worked reasoning

Inject a permission failure on one consumer while leaving the relay and other subscriptions active. Diagnose it using the intended telemetry, restore the narrow grant and replay. Require one logical effect for O7 and no unexplained gap in Timeline.

Then suppress a provider response after allocation. The same runbook must lead to reconciliation, not simply another queue replay. Compare the two investigations and identify which evidence prevents a duplicate resource.

[Book contents](../CONTENTS.md) · [Previous chapter](30-infrastructure-as-code-and-deployment-automation.md) · [Next chapter](32-reliability-security-and-production-readiness.md)
