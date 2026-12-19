# ServiceMind implementation plan

The [application design](APPLICATION-DESIGN.md) defines the target. Build and verify the demonstration in this repository, with one runnable journey from submission to outcome. Keep the standalone book separate from development status.

| Increment | Deliverable | Acceptance evidence | Book |
| --- | --- | --- | --- |
| 1. Runnable local demo | Browser UI, .NET 10 host, Sinew commands and queries, versioned plan, seeded actors, SQLite data and worker | Maya submits seven days, edits to three, stale approval conflicts, exact retry returns original decision, independent deliveries and task states survive restart | 4, 6, 9–16 |
| 2. Provider and cancellation | Separate durable provider simulator, stable operation and release identities, operator controls | Pause dispatch and retain approval, lose the provider reply, recover original reference, cancel and release only attributable resources | 15–17, 31, 40 |
| 3. AI and training | Candidate extraction and clarification, optional local inference, scoped status tool, training assignment and completion | Missing duration prompts clarification. Agent can read a granted plan and cannot approve. Revocation takes effect on another read. | 18–23 |
| 4. Contractor evidence | Synthetic issuer and holder, real SdJwt.Net verification, one-use acceptance | Daniel shows completion while withholding score. Replay fails. Evidence unlocks only matching tasks. Recheck before provider start and result acceptance. | 24–27 |
| 5. Repeatable demonstration | PowerShell acceptance runner, Docker build and durable data volumes, operator guidance | Same synthetic history runs through the HTTP interface, including process restart and working browser flow. No Azure resources required. | 28, 31 |
| 6. Production-profile messaging | PostgreSQL migrations, Sinew outbox, relay and inbox with RabbitMQ, real broker restart and independent subscriptions | Repeat local fault matrix across actual processes and prove transaction participation with PostgreSQL. Add quarantine and authorised replay. | 12–17, 28, 31 |
| 7. Advanced Sinew and scale | Retained reminders and expiry, cancellable progress, route manifest review, bounded saga and cohort exercise | Demonstrate persisted schedules, repeated delivery, revoked access, uncertain provider effects and exact cohort outcome accounting. Qualify ordering, batching and partitioning separately. | 17, 22–23, 34–36 |
| 8. Azure qualification | Container Apps, PostgreSQL, Service Bus, scoped identities, Bicep and protected deployment | Prove allowed and denied access with actual identities, compatible rollout, one provider recovery incident, restore and teardown. | 29–32 |
| 9. Evolution and publication | Equivalent JIT/AOT comparisons, projection migration and execution-owner cutover, matched companion and book | Reconcile outstanding work through cutover. Rebuild editions and have an independent reader complete a clean local walkthrough. | 33–40 |

## Implementation order for the local demo

1. Extend the solution with a dedicated demonstration host. Retain the small teaching hosts and their contracts. Build the end-to-end workflow in vertical slices by introducing one operation at a time.
2. Add an application database and an independently persistent provider simulator. Commit the approval receipt, decision and outgoing work in one transaction. Give the operator explicit controls for pausing delivery and losing a provider reply.
3. Surface the same API in a browser view. Show actor, displayed revision, pending work, outcome and activity. Keep reviewer approval as a separate action.
4. Add deterministic intake and the optional local runner, delegated status and synthetic training evidence. Exercise schema validation, challenge consumption and account binding before accepting a receipt.
5. Verify through the public entry points and Docker where available. Record each proved condition with its actual environment and keep Azure deployment as its own gate.

## Demonstration evidence

Increments 1–5 form the local demo. The Windows HTTP suite and the Linux container suite exercised both synthetic employees, a stale approval, a successful approval retry, an unavailable relay, independent Timeline and notification delivery, a lost provider reply, cancellation during uncertainty, training evidence, grant revocation against an open stream, database expiry and restart recovery. The browser proof reached all five task outcomes through the visible controls.

A cached Qwen3 1.7B model served by Ollama 0.12.11 produced a verified three-day candidate through the optional adapter. This is an integration smoke result. The held-out model evaluation and model selection remain separate work.

Use the [demo walkthrough](../../guide/02-servicemind-demo.md) and [acceptance script](../../scripts/Test-ServiceMindDemo.ps1) to reproduce the exercised scope.

## First service desk increment

Add a separate equipment module to the existing host. Move the onboarding routes into their own module and share the SQL transaction implementation, caller context and Sinew dispatch. Equipment owns the versioned headset terms, reviewer decision and manual dispatch task. Approval writes the decision and task in one transaction. The employee records receipt after dispatch. Use the same workflow through SQLite and the PostgreSQL application schema.

Run the stale review, approval retry, decline, dispatch and receipt cases through HTTP. Preserve the onboarding demo and use the new flow as an optional ebook companion lab. The [roadmap](../../ROADMAP.md#joint-ebook-and-service-desk-build) defines the subsequent incident, status and knowledge increments.

## Version and qualification decisions

Problem, change and configuration management extend the specialist workspace with their own Sinew operations and durable records. Correlation is advisory, dependency assessment is computed from saved inventory, and knowledge guidance cites an active revision. A separate human change reviewer must hold the matching specialist queue role, and a stale graph or overlapping schedule blocks approval. Record manual implementation and rollback outcomes and retain each version for audit. [Operations lab](../../samples/ServiceMind.ServiceDesk/guide/08-problem-change-cmdb.md)

Major incident coordination owns linked incident references, command transfer, communications and review. The dedicated recovery recipe persists exact targets and an independent ten-minute execution grant. Web replica background workers revalidate the saved scope and publication, commit the local guidance changes and workflow progress atomically, and wait for every linked requester to confirm. [Major incident and recovery lab](../../samples/ServiceMind.ServiceDesk/guide/09-major-incident-recovery.md)

The analytics increment adds a versioned SLA policy and immutable incident assignment, extent-limited dashboard queries and a conditional survival model with evidence thresholds and a time-split holdout. Enterprise analytics access is aggregate-only. The signed suite seeds more than twelve thousand synthetic records, measures both dashboard and prediction routes and verifies restored policy assignments. [Analytics and SLA lab](../../samples/ServiceMind.ServiceDesk/guide/10-analytics-sla.md)

The [service desk lab](../../samples/ServiceMind.ServiceDesk/guide/04-service-desk.md) adds deterministic incident triage, handoff, critical on-call alerts, and requester verification. A separate record tracks which published payroll update a user saw. Use the local operator inbox and elapsed-time targets to verify the flow. Qualify any live paging destination, staffing model and business calendar during the controlled pilot.

Start from the pinned .NET 10, Microsoft.Data.Sqlite and Sinew versions already in the repository. Use SdJwt.Net 1.0.10 from Chapter 23 for the credential demonstration. The SQL demo implements the application’s durable transitions in a single process. Wire the Sinew PostgreSQL and RabbitMQ packages into the production-profile increment after verifying store and transport compatibility with the selected Sinew tag.

The baseline can be replayed with deterministic actors, fixed task definitions and simulated provider effects. Real provisioning, a comparative model evaluation, broker deployment and Azure rollout have their own acceptance gates. Record budgets and service objectives from observed quantities when a production-oriented environment is selected. [Roadmap](../../ROADMAP.md)

The calendar and managed integration increment is implemented in the Analytics and Integrations modules. The [companion lab](../../samples/ServiceMind.ServiceDesk/guide/11-business-calendar-integrations-remediation.md) covers clock assignment, monitoring ingestion, independent approval and provider health. Keep live adapter qualification and deployment measurement in the production release gate.

The enterprise inventory increment adds combined dependency impact with scoped projections, signed discovery batches, reviewed source snapshots and a read-only Azure collector. Critical incident paging commits trigger, acknowledgement and resolution intent with the associated incident lifecycle and uses a leased PagerDuty adapter. [Companion lab](../../samples/ServiceMind.ServiceDesk/guide/12-inventory-discovery-paging.md).

The automation increment adds four advanced recipes, exact operator-knowledge binding, labelled evaluation against a rule baseline, independent deployment authorization, incident-bound proposals and stable links to provider-verified remediation runs. Qualification records distinguish the deployment profile, observed connector receipts and unresolved evidence. The next increment qualifies actual pilot providers and representative model outcomes before enabling learned inference in production. [Companion lab](../../samples/ServiceMind.ServiceDesk/guide/13-governed-ai-automation-and-qualification.md).

The live-pilot increment implements deployment-bound qualification evidence with separate manager and reviewer decisions and read-only Azure, Entra browser, provider, recovery and restore verification harnesses. The dedicated trial tenant could not authenticate on 18 December 2026, leaving Azure and external provider execution blocked. Local signed and browser evidence exercises the review workflow. Continue cloud execution after dedicated subscription sign-in and provider setup. [Companion lab](../../samples/ServiceMind.ServiceDesk/guide/14-live-pilot-qualification.md).
