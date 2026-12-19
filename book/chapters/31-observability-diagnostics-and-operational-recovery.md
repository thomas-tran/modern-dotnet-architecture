# Chapter 31. Observability, diagnostics and operational recovery

The team has recorded the deployment and confirmed that its worker can receive messages. Maya’s database case (R42) still shows **Awaiting fulfilment**. The web endpoint answers health probes and the fulfilment queue is empty. Oliver has to decide whether to replay a message, restart a process or investigate the provider.

Priya offers to approve the request again. Oliver has one lookup to make before he answers her. Choose where you would spend it. This is a worked sandbox scenario with the three-day approval D4 and allocation O7.

| Observation | Available evidence |
| --- | --- |
| Requests | Priya’s approval (D4) is recorded. Maya’s database case is awaiting fulfilment. |
| Outgoing publisher | The allocation command (M9) was sent. |
| Fulfilment consumer | The inbox entry and original allocation job (O7) were saved. |
| Provider attempt | The call timed out before a result was saved. |
| Timeline | The approval activity exists. |

Cover the provider row for a moment. An empty queue fits two histories equally well. In one, a worker saved its job and has yet to call the provider. In the other, the provider created a database and its reply was lost. The queue looks identical in both.

Uncover the row. The timeout establishes an attempt. It still leaves the outside result open. Oliver can tell Priya that her decision is safely recorded and look up O7 with the provider. Finding an existing allocation would give him a resource to reconcile. An inconclusive lookup leaves the job open under that same identity.

## Give each observation a job

**Observability** concerns whether available signals let an operator understand the system's behaviour. A **log** records an event with context. A **metric** measures an aggregated quantity over time. A **span** describes a bounded execution, and a **trace** connects related spans.

A log can say the provider response timed out. A metric can show the age of unresolved allocations. A trace can show how long the attempt waited. The durable operation record establishes the business work still owed.

Sampling may omit ordinary traces. A missing span cannot prove an attempt never ran. Keep enough durable decision, handling and operation evidence to investigate a case independently of a sampled trace.

.NET exposes ActivitySource and Activity for custom tracing. Instrument meaningful boundaries and configure the host's collector or exporter separately. Creating an activity source alone does not establish that observations are being collected. [Distributed tracing instrumentation](https://learn.microsoft.com/en-us/dotnet/core/diagnostics/distributed-tracing-instrumentation-walkthroughs)

**Alternatives.** The mainstream .NET option for these signals is OpenTelemetry. Code records spans through `ActivitySource` and measurements through `Meter`, and the OTLP exporter sends both to a collector or monitoring service. Sinew 1.0.0 emits on a source and meter named `Sinew`, which the host must subscribe to. Across the outbox it stores the W3C `traceparent` with each staged row, links the relay's send span to every staging span and makes the consumer's span a child of the staging span. Its guide says no trace has yet been followed through a real broker. OpenTelemetry's messaging conventions, still marked Development, prefer a span link for that consumer step. A trace shows where O7's attempt spent its time. It is sampled, so the operation record still decides what is owed. [OpenTelemetry in .NET](https://learn.microsoft.com/dotnet/core/diagnostics/observability-with-otel) · [Messaging span conventions](https://opentelemetry.io/docs/specs/semconv/messaging/messaging-spans/)

## Connect attempts without confusing their identities

Use the identifiers already introduced.

| Identifier | What it answers in the incident |
| --- | --- |
| R42 | Which continuing case does Maya mean? |
| Review revision 2 and D4 | Which terms did Priya accept? |
| M9 | Which incoming command delivery led to local work? |
| O7 | Which intended provider allocation must be reconciled? |
| Attempt identifier | Which execution or lookup are we examining? |
| Release manifest | Which code, schema and configuration ran? |

A **correlation identifier** groups related observations. A **causation identifier** points to an event or command that initiated another action. Neither replaces a uniqueness constraint or establishes completion.

Record environment and run identity too. The same abbreviated teaching label can appear in local and Azure exercises. An operator must not confuse their records.

This synthetic structured event describes the uncertain call. It is an example for the proposed instrumentation, rather than an event emitted by today's eligibility host.

```json
{
  "event": "provider.outcome-uncertain",
  "environment": "azure-synthetic",
  "caseId": "R42",
  "reviewRevision": 2,
  "operationId": "O7",
  "messageId": "M9",
  "attempt": 1,
  "phase": "allocation",
  "reason": "response-timeout",
  "nextAction": "reconcile-original-operation"
}
```

The record names the original operation and the uncertain phase. It omits the ticket, raw credential and provider secret. A later reconciliation has its own attempt and phase while retaining O7.

The nextAction field is guidance. Editing a log cannot authorise a provider operation. The operator tool must check current access and state.

## Implement a stage-based investigation path

Build the protected operator view around the next outstanding obligation.

1. **Read the permitted case.** Show current state, reviewed terms and decision identity.
2. **Inspect publication.** Report pending, claimed, retrying or sent outgoing work with its last classified error.
3. **Inspect receiving commitment.** Locate the intended consumer's handling record and business job.
4. **Inspect external uncertainty.** Show the original provider identity, attempts, known reference and supported lookup action.
5. **Inspect return delivery.** A resource can be confirmed in Fulfilment while its outcome still waits for Requests.
6. **Inspect acceptance.** Requests can reject readiness after cancellation or evidence expiry while retaining a cleanup obligation.
7. **Link the responsible procedure.** Offer the authorised action appropriate to the actual stage.

The view combines information without giving it permission to write every owner's tables. Each repair enters through the operation responsible for that transition.

```mermaid
sequenceDiagram
    accTitle: Figure 31.1
    accDescr: Oliver finds D4 approved, M9 sent and O7 unresolved. Fulfilment checks recovery authority and looks up O7, finding Ref7. It commits that reference and reports the result. Requests uses current case intent to accept readiness or record cleanup.
    participant O as Oliver
    participant R as Requests view
    participant F as Fulfilment operation
    participant P as Provider simulator
    O->>R: Investigate R42 under operator access
    R-->>O: D4 recorded, M9 sent, O7 unresolved
    O->>F: Request reconciliation of original O7
    F->>F: Check current operation and recovery authority
    F->>P: Lookup original operation
    P-->>F: Existing Ref7
    F->>F: Commit reference and outgoing outcome
    F-->>R: Deliver original outcome
    R->>R: Accept readiness or retain targeted cleanup
    R-->>O: Explain resolved or remaining obligation
```

*Figure 31.1. Investigation moves forward from confirmed local work to the uncertain external effect. Reconciliation preserves the original operation instead of starting a replacement.*

If the provider confirms that it created database Ref7, Fulfilment records the reference. Requests then checks whether Maya’s case still permits her to use it. If the provider cannot establish the outcome, retain uncertainty and escalate under its contract. A fast restart is not evidence that another creation is safe.

## Distinguish retryable, rejected and isolated work

Compare two deliveries waiting for attention. M9 lost its connection while the broker acknowledgement was in flight. The other delivery uses a contract version the worker cannot read. A reconnect can make progress on M9 because the receiver can recognise a duplicate. Reconnecting a hundred times will deliver the same unreadable bytes to the second handler. Keep the payload and failure classification available to the owner who can supply a compatible reader. A retry count by itself gives Oliver no basis for choosing the repair.

A **dead-letter queue** retains deliveries that normal broker handling could not complete under its policy. **Quarantine** is application-controlled isolation of rejected work with a reason and recovery path. Neither is equivalent to successful business completion.

Sinew's pinned consumer quarantine is opt-in. Its replay path re-enters the recorded consumer and its checks. A failed replay can remain active. The built operator endpoints have service-wide policy scope, so a tenant filter is not itself tenant authorisation. [Pinned quarantine guide](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/durability/quarantine.md)

For ServiceMind, expose those operations only to the intended operator scope or build a narrower application facade. Do not present them as a safe employee replay API without additional policy.

Outbox failure is a separate stage. The pinned consumer-quarantine mechanism does not provide an automatic quarantine for every outgoing row. Diagnose unreadable or unsendable publication using the publisher's actual records and repair procedure.

A changed payload must not be republished under an old message identity as if it were an ordinary retry. A corrected business action needs its own explicit contract and relationship to the original work.

## Alert on absence of progress

A queue can be empty while one O7 remains unresolved. New cases can complete quickly and hide the old case in an average. Track stage age and progress as well as attempt counts.

| Signal | What it may reveal | Owner who can act |
| --- | --- | --- |
| Oldest pending outgoing age | Relay stopped or unable to publish | Publishing role |
| Age of retained deliveries | Consumer unavailable or too slow | Receiving owner |
| Contract rejection count | Incompatible input or mapping | Producer and consumer maintainers |
| Uncertain provider-operation age | Unresolved remote effect | Fulfilment |
| Cleanup age | Known resource still owed release | Cleanup owner |
| Projection lag | Reporting behind authoritative progress | Timeline |

**Cardinality** is the number of distinct label values. Avoid using every case ID as a metric dimension. Keep per-case details in protected logs, traces and operational records, while metrics aggregate by bounded stage and outcome.

Liveness asks whether the process can run. Readiness asks whether it can accept its assigned work under policy. An HTTP role able to commit approval during a broker outage should not lose that ability merely because an unrelated observer is behind. Health probes must reflect the role's chosen promise.

## Rehearse the runbook with incomplete information

Give another operator R42 and the intended tools. Hide the provider reply in the simulator and ask them to locate the last confirmed boundary without direct database surgery.

A useful drill records diagnosis, selected action, elapsed recovery and correctness. Require one intended allocation, an explainable provider result and no unexplained pending cleanup. Fast replay that creates two resources fails the drill.

Then repeat with a missing receive grant and with an unsupported contract. The investigation should lead to permission repair or compatible handling rather than the provider lookup used in the first case. Same symptom, different evidence, different next action.

## Run, expect, break

**Run.** From the repository root, stage Priya's decision, D4, in a new lesson database and let three consumers receive it. Build the lessons project in Release once before the first run. [Lessons README](../../src/ServiceMind.Lessons/README.md)

```powershell
$db = Join-Path $env:TEMP "servicemind-$(New-Guid).db"
dotnet run -c Release --project src/ServiceMind.Lessons -- producer $db
dotnet run -c Release --project src/ServiceMind.Lessons -- consumer $db
```

**Expect.** The consumer prints the records that step 3 of the investigation path looks for.

```text
Timeline paused: fulfilment and notification recorded.
Fulfilment:O7, Notifications:D4, Timeline:D4
One effect per owner. Equivalent M10 reused O7. Conflicts rolled back.
```

`Timeline paused` is the missing-grant drill in miniature: the other two record their work while Timeline waits, then it catches up. M10 is an equivalent second allocation command, and it reuses O7 instead of creating another allocation.

**Break.** Repeat the run with a new `$db` and replace `consumer` with `consumer-shared-inbox`, which keys the inbox by message alone. After `Timeline paused`, the run ends with `SqliteException: SQLite Error 19: 'UNIQUE constraint failed: inbox.message'.` Notifications' receipt of the approval fact, E9, now blocks Timeline's. The error names a constraint, so a retry fails the same way every time: this is rejected work that needs a repair, not a reconnect.

**Companion lab.** The service-desk companion traces managed remediation and paging through lost responses and restores model and action provenance. [Companion labs and pilot evidence](../COMPANION-LABS.md)

The release manifest now explains what ran, and the runbook explains how one stalled case can be recovered. Chapter 32 removes part of the local history through a database restore and asks whether the same operating promises still hold.

[Book contents](../CONTENTS.md) · [Previous chapter](30-infrastructure-as-code-and-deployment-automation.md) · [Next chapter](32-reliability-security-and-production-readiness.md)
