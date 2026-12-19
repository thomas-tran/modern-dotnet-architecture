# Verify ServiceMind locally before Azure

The current package set uses Sinew 1.0.0 for dispatch, PostgreSQL persistence, RabbitMQ transport and Azure Service Bus transport. Re-run this suite when changing those versions together. [Stable release and upgrade notes](https://github.com/thomas-tran/sinew/releases/tag/v1.0.0)

Run this check from the repository root. You need the .NET 10 SDK, PowerShell 7, Docker with Compose and Node.js 22.14 or later. Docker starts PostgreSQL 17 and RabbitMQ 4. The .NET web and worker processes run on your machine and bind to loopback. The existing browser demo uses its own data and port.

```
dotnet build ServiceMind.slnx --configuration Release
./scripts/Test-ServiceMindProduction.ps1 -Binary ./src/ServiceMind.Demo/bin/Release/net10.0/ServiceMind.Demo.exe
```

The recorded run used Windows. On macOS or Linux, pass the same executable path without `.exe`. The launcher allocates ports and creates disposable test identities for each run. It removes the run’s containers, volumes and private test signing key when it finishes. The synthetic provider ledger remains under `artifacts/production-proof/` for inspection.

## What the run exercises

| Journey | Observable result |
| --- | --- |
| Staff approval | An employee confirms revised terms. A stale approval, an unassigned reviewer, an assistant and a token from another tenant are rejected. An approved decision committed during a RabbitMQ outage stays available under the same idempotency key. After recovery, Timeline and Notifications each process their own delivery. The fixture republishes the original approval notification and verifies that one notification is recorded. |
| Staff completion and cancellation | Enrolment through the Moodle REST connector leaves GitHub and desktop access waiting. The worker observes course completion and all five tasks become ready. The provider commits one database allocation and drops the response. ServiceMind reconciles the original allocation. Cancellation releases that database, preserves pre-existing repository access and retains training history. |
| Contractor completion | The contractor presents a holder-bound SD-JWT signed by the independent test issuer. Wrong-account and expired credentials are rejected. The valid presentation discloses course completion without the score and unlocks the remaining tasks even while Moodle shows the course as incomplete. Reuse of the same challenge is rejected. |
| Contractor restart and expiry | Verified progress survives a web restart. The fixture advances only the original database's due time in PostgreSQL, then restarts the worker. ServiceMind releases that database, keeps the other approved tasks in place and settles the later cancellation. The test allows time for the broker relay lease to expire before checking the Timeline entry. |

### Service desk sample

The service desk journeys now run in the separate [service desk sample](../../samples/ServiceMind.ServiceDesk/README.md). Its own production check uses signed test identities and a disposable PostgreSQL container, without the onboarding worker or RabbitMQ. Run it from `samples/ServiceMind.ServiceDesk`:

```
dotnet build ServiceMind.ServiceDesk.slnx --configuration Release
./scripts/Test-ServiceMindProduction.ps1 -Binary ./src/ServiceMind.ServiceDesk/bin/Release/net10.0/ServiceMind.ServiceDesk.exe
```

| Journey | Observable result |
| --- | --- |
| Equipment request | Signed test identities exercise the headset module. The script rejects a stale review and recovers the decision and pending manual dispatch task after the hosts restart. The operator records dispatch and the requester confirms receipt. [Companion exercise](../../samples/ServiceMind.ServiceDesk/guide/03-headset-request.md) |
| Service desk | The VPN handoff preserves the original deadline. A critical escalation creates an on-call alert for operator acknowledgement. Private activity stays restricted, and the requester confirms recovery. Payroll lookups show published updates only, including after restart. [Companion exercise](../../samples/ServiceMind.ServiceDesk/guide/04-service-desk.md) |
| Knowledge and copilot | A signed publisher publishes an operator-only VPN guide. An operator finds the guide and receives an exact citation in a draft. The draft survives restart. Withdrawing the guide makes both the direct citation and stored draft unavailable. A publisher cannot use the copilot without the operator role. [Companion exercise](../../samples/ServiceMind.ServiceDesk/guide/05-knowledge-copilot.md) |
| Queue isolation | Intake, specialist and on-call signed users have distinct permissions. After handoff, the source queue cannot list, read, modify or draft from the VPN incident. Only the assigned on-call queue receives and can acknowledge the alert. [Companion exercise](../../samples/ServiceMind.ServiceDesk/guide/06-queue-permissions-and-recovery.md) |
| Problem, change and CMDB | Signed specialist users link repeat incidents, record root cause, evaluate dependencies, reject stale and self-approval, record the independently approved change and manual rollback, and inspect version history and restored records. [Operations lab](../../samples/ServiceMind.ServiceDesk/guide/08-problem-change-cmdb.md) |
| Major incident and automation | A signed commander declares a critical service incident and publishes separate service communications. An independent reviewer approves exact recovery targets. The web restart resumes paused approved work, two web executors process retained runs, changes in queue or article publication block execution, and all requester confirmations precede recovered status. Restore checks the completed and blocked workflow histories. [Major incident lab](../../samples/ServiceMind.ServiceDesk/guide/09-major-incident-recovery.md) |
| SLA management and analytics | Assert versioned policy publication, immutable original targets, legacy assignment backfill, aggregate-only tenant role, specialist and employee scopes, and model abstention. Seed a labelled cohort for the analytics workload and time-split evaluation. Verify restored SLA assignments and aggregate counts. [Analytics and SLA lab](../../samples/ServiceMind.ServiceDesk/guide/10-analytics-sla.md) |

Add `-VerifyLocalRecovery` to either check to observe readiness during a database restart and validate retained workflow records from a restored PostgreSQL database. The onboarding check restores the staff and contractor plans. The service desk check also measures a mixed HTTP workload. The script prints its proof directory. The [Azure pilot runbook](../../samples/ServiceMind.ServiceDesk/infra/azure/PILOT.md) defines the live Entra, standby failover and point-in-time restore rehearsals.

The run uses real PostgreSQL persistence, RabbitMQ transport, Sinew delivery and SdJwt.Net verification. The provider fixture serves Moodle-shaped responses and records the other provisioned effects. An Azure pilot still has to qualify browser sign-in with Entra, Service Bus delivery, access through GitHub and Azure Virtual Desktop, database grants on the dedicated Azure server and course completion on the selected Moodle site. See the [production implementation plan](PRODUCTION-PLAN.md).

The records from here to the end of this page were taken before the service desk moved to its own sample, when one host and one script covered both applications. The sample's production check now covers these service desk results.

The signed suite also exercises business-calendar publication, holiday traversal, calendar binding, application-role restrictions, monitoring event deduplication, independent remediation approval, intentional response loss, multiple executors and restart before health verification. Its recovery mode checks the restored operation identifier, provider receipt, verified incident and calendar assignment. The integration load scenario reads two SLA resources, monitoring receipts and remediation operations. [Lab](../../samples/ServiceMind.ServiceDesk/guide/11-business-calendar-integrations-remediation.md)

The 17 December 2026 final Release rehearsal validated a disappearing provider receipt, status-only reconciliation and restoration of the dispatch seal. It completed 150 of 150 scoped integration reads at 22 ms p95, 150 of 150 analytics requests at 248 ms p95 on a 12,732-incident cohort, and 225 of 225 desk requests at 19 ms p95. Database restart readiness took 4.78 seconds and logical restore verification took 3.40 seconds. [Raw benchmark evidence](../../samples/ServiceMind.ServiceDesk/benchmarks/pilot-local/README.md).

The enterprise integration suite tests signed collector scope, duplicate and stale batches, reviewed source snapshots, stale configuration review, cross-service impact redaction and dual-queue approvals. The paging fixture validates Events v2 serialization, queue routing, rate-limited retry, ambiguous acceptance, local acknowledgement and verified recovery. The recovery path compares restored discovery and paging records with the source database while outbound effects are disabled. [Inventory, discovery and paging lab](../../samples/ServiceMind.ServiceDesk/guide/12-inventory-discovery-paging.md).

The 17 December 2026 UTC Release verification measured 485 configuration items, 482 relationships and 400 ingested observations. Inventory and paging reads each completed 150/150 requests at 13 ms and 7 ms p95 respectively. Forty distinct pages drained through two executors in 3.53 seconds with a 100 ms provider fixture delay. Database restart readiness was 4.77 seconds and logical restore verification 3.85 seconds. [Evidence](../../samples/ServiceMind.ServiceDesk/benchmarks/pilot-local/README.md).

The 18 December 2026 signed Release automation increment verified independent model promotion and revocation, exact recipe targets, source withdrawal before execution, authenticated signal replay, adversarial abstention, and provider-verified VPN and Payroll recoveries. The locally trained classifier classified all 36 synthetic holdout cases correctly and abstained on all eight separate safety cases. Scoped qualification reads completed 150/150 at 28 ms p95. The distinct-incident proposal workload completed 30/30 at 46 ms p95, with the expected recipe and learned engine validated. Both services recorded evidence across all six qualification checks. Ambiguous paging and outstanding records stayed visible for operator investigation. [Companion lab](../../samples/ServiceMind.ServiceDesk/guide/13-governed-ai-automation-and-qualification.md) · [Benchmark evidence](../../samples/ServiceMind.ServiceDesk/benchmarks/pilot-local/README.md).

The database restart recovered readiness in 4.77 seconds. A logical dump and restore completed signed verification in 3.72 seconds, retaining both completed advanced operations, their proposal identities, the evaluated corpus results and current independent model deployment decisions. [Recovery timings](../../samples/ServiceMind.ServiceDesk/benchmarks/pilot-local/recovery-automation.json).

## Live pilot qualification preparation

The 18 December 2026 Azure context attempt returned AADSTS90002 for the cached Free Trial tenant. The authenticated resource-group preflight recorded blocked access and no origin. Live Entra browser sign-in, actual PagerDuty notification, managed remediation provider action, cloud scale, failover and point-in-time restore therefore remain unverified. [Sanitized actual preflight result](../../samples/ServiceMind.ServiceDesk/benchmarks/pilot-local/azure-pilot-preflight-blocked.json).

The signed local Release assessment exercised the deployment-scoped qualification ledger. It denied wrong-tenant and single-queue access, manager self-review, malformed evidence, stale review and unauthorized submission. The separately accepted blocked-result version retained its blocked state. A subsequent passing observation required a distinct review and retained both versions. Both the demo and integration profiles retain rehearsal status. [Rehearsal evidence](../../samples/ServiceMind.ServiceDesk/benchmarks/pilot-local/pilot-evidence-review.json).

The signed PostgreSQL read workload exercised 202 evidence versions across eleven gates and completed 150/150 requests at ten per second with 30 ms p95. The native React regression passed all 23 journeys. Local PostgreSQL restart readiness recovered in 4.84 seconds, and logical dump/restore with record verification completed in 4.06 seconds. [Load observations](../../samples/ServiceMind.ServiceDesk/benchmarks/pilot-local/load-pilot-qualification.json) · [Recovery](../../samples/ServiceMind.ServiceDesk/benchmarks/pilot-local/recovery-pilot-qualification.json).
