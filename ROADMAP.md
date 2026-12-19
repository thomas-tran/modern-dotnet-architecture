# ServiceMind roadmap

ServiceMind starts with Maya's database request and grows into a multi-task onboarding plan. The [publication proposal](book/PROPOSAL.md) fixes the reader journey. The [publication plan](book/PLAN.md) sets the manuscript and verification standard. The [use case](book/SERVICEMIND-USE-CASE.md) and [Sinew feature map](book/SINEW-FEATURE-COVERAGE.md) guide implementation.

## What runs today

| Area | Evidence |
| --- | --- |
| Full onboarding demo | Local browser and API exercise Maya’s five-task plan, Priya’s revision-aware approval, lost provider reply, assistant revocation, cancellation, expiry and Daniel’s verified training evidence. .NET and Docker runs preserve records across restart. [Demo guide](guide/02-servicemind-demo.md) |
| Headset requests | Equipment has its own routes and records. The browser and API cover model revision, human review, manual dispatch and requester receipt. [Companion exercise](guide/03-headset-request.md) |
| VPN incidents and payroll status | The desk preserves the original response clock through handoff, retains a critical alert in the operator inbox and separates private activity, published payroll updates and requester-confirmed repairs. [Companion exercise](guide/04-service-desk.md) |
| Knowledge and analyst copilot | Tenant-scoped indexed search and read-time citation checks support VPN and payroll. Operators can draft from an active source and verify a citation before acting. [Companion exercise](guide/05-knowledge-copilot.md) |
| Queue permissions and recovery rehearsal | Signed test identities separate intake, specialist, on-call and publisher access. The pilot rehearsal measures a mixed local workload, database restart and logical restore. [Companion exercise](guide/06-queue-permissions-and-recovery.md) |
| React workspace | Employee overview, incident queue with focused case and cited copilot, equipment, status, publishing and onboarding share one application shell and the current API. [Workspace guide](guide/07-workspace.md) |
| Broker-backed staff and contractor workflows | Separate .NET web and worker processes use PostgreSQL and RabbitMQ through Sinew 1.0.0. Signed identities, Moodle REST and SD-JWT evidence, recovery, cancellation, expiry and restart passed against local fixtures on the stable package set. [Local verification](docs/servicemind/LOCAL-PRODUCTION-VERIFICATION.md) |
| Eligibility | Synthetic caller and advisory duration checks over HTTP. The Windows x64 JIT and Native AOT builds passed the same ten cases and home page check. [Eligibility lab](guide/01-onboarding-eligibility.md) |
| Persistent Requests | SQLite-backed intake, term revisions, approval and cancellation through a separate .NET host. Tests cover stale and competing approvals, caller denial and restart recovery. Approval commits the decision and outgoing work together. [Requests API](src/ServiceMind.Requests/README.md) |
| Reliable messaging mechanisms | Connected SQLite producer and consumer lessons demonstrate rollback, replay, independent subscriber effects and conflicting-payload rejection. Deliberate early commit and shared inbox faults fail as expected. [Lesson suite](src/ServiceMind.Lessons/README.md) |
| AI and digital trust exercises | Saved candidate validation, scoped retrieval, five-task accounting and bounded recorded tool use. The pinned SD-JWT protocol exercise verifies selective presentation and rejects invalid proofs. The SQLite challenge lesson separately tests receipt acceptance. [Companion exercises](book/EDITION-NOTES.md) |
| Local and Azure foundations | Chapter 28's PostgreSQL and RabbitMQ recipe was verified separately. The Azure messaging and identity Bicep foundation compiles and has a manual preview example. [Azure foundation](infra/azure/README.md) |
| Performance | The PowerShell startup run records 12 paired first-response samples per executable with Sinew 1.0.0, the environment and executable hashes. [Raw measurements](benchmarks/startup-sinew-1.0.0-observations.json) |
| Reader formats | HTML, tagged PDF and EPUB cover all 40 chapters with 85 authored figure descriptions. The format checks and EPUBCheck passed. [Publishing guide](publishing/README.md) |

## Joint ebook and service desk build

Deliver the standalone service desk as the production application. Use its implemented workflows and verification evidence in the ebook. Onboarding remains the continuing reader example. The [production plan](docs/servicemind/PRODUCTION-PLAN.md#service-desk-release-path) defines the release gates and the [publication plan](book/PLAN.md#the-wider-product-scenario) maps verified behaviour to reader exercises.

| Sequence | Product increment | Acceptance |
| --- | --- | --- |
| 1 | Onboarding and equipment modules | Onboarding and equipment now own their routes and records and share caller context, Sinew dispatch and SQL transactions. Evaluate shared approval code as further catalogue services are added. |
| 2 | Headset request | The companion covers stale review, decision retry, decline, manual dispatch and requester receipt. Qualify the workflow with pilot users and the intended reviewer and operator accounts. |
| 3 | VPN incidents and payroll status | The companion covers triage, handoff, critical alerts and acknowledgement, public payroll publication and requester-confirmed recovery. Pilot qualification still includes a live on-call channel and business calendar. |
| 4 | Knowledge and assisted handling | The service desk cites exact revisions and rechecks audience, publication and incident revision when reopening a draft. Qualify query load and compare a pinned model with the deterministic baseline before enabling model inference for pilot data. |
| 5 | Controlled pilot | Provision the dedicated trial subscription with the [Azure pilot runbook](infra/azure/PILOT.md). Qualify live Entra access, application continuity, load, managed standby failover and point-in-time restore. Compare the pilot outcomes with the incumbent desk. |
| 6 | Problem, change and CMDB | The React workspace correlates specialist-queue incidents, records known errors, manages a service-scoped dependency graph, and captures independent change approval with versioned assessment and manual implementation evidence. [Operations lab](guide/08-problem-change-cmdb.md) |
| 7 | Major incident and recovery workflow | Coordinate service incidents, publish updates, cite diagnostic evidence and independently authorize a bounded recovery plan. Retain execution and confirmation state for transactional recovery. [Major incident lab](guide/09-major-incident-recovery.md) |
| 8 | Enterprise analytics and SLA management | Role-scoped dashboards, immutable incident deadline assignments, versioned SLA policy publication, conditional recovery risk estimates, time-split evaluation and a populated synthetic analytics fixture. [Analytics and SLA lab](guide/10-analytics-sla.md) |
| 9 | Business calendars, integrations and managed remediation | Versioned IANA-zone working calendars with dated holidays and immutable SLA binding. Signed monitoring workload ingestion, assessed fixed recipes, independent approval, leased execution, operation reconciliation and exact health verification. [Companion lab](guide/11-business-calendar-integrations-remediation.md) |
| 10 | Cross-service inventory, discovery and paging | Tenant-wide dependency impact with scoped detail, dual-queue coordination, signed collector observations and reviewed reconciliation, plus durable PagerDuty-compatible trigger, acknowledgement and resolution delivery. [Companion lab](guide/12-inventory-discovery-paging.md) |
| 11 | Governed AI recipes, evaluation and integration qualification | Fixed, versioned recipes with exact knowledge and target binding, independently promoted learned classifier and rules baseline, service-scoped integration evidence, signed fixture recovery and measured local workloads. [Companion lab](guide/13-governed-ai-automation-and-qualification.md) |
| 12 | Live enterprise pilot qualification | Qualification workspace and deployment-bound evidence review implemented. Read-only checks cover Azure context, browser identity, provider receipts and recovery markers. Live execution is blocked because the cached trial tenant cannot authenticate. Activate the dedicated pilot, qualify actual recipients, managed effects, load, standby failover and point-in-time recovery. [Companion lab](guide/14-live-pilot-qualification.md) |

## Remaining onboarding and architecture work

| Order | Milestone | Acceptance |
| --- | --- | --- |
| 1 | Production provider qualification | Exercise the pilot GitHub team, Entra groups, Azure Virtual Desktop, dedicated PostgreSQL server, and Moodle course with the intended identities. Check access, exact database cleanup, shared grant preservation and provider timeout recovery. [Production plan](docs/servicemind/PRODUCTION-PLAN.md) |
| 2 | Model evaluation | Compare the rules baseline with a pinned local model on labelled synthetic cases. Retain prompt, responses, quality and resource observations, including usable drafts and failures. |
| 3 | Working onboarding agent | Run P12 with five independently tracked tasks and an R42 reuse check. Demonstrate proposal, clarification, human approval, restricted status reads, and denied or revoked access. |
| 4 | Advanced Sinew demonstrations | Qualify scheduled reminders and expiry, a bounded saga, cancellable progress streaming, manifest changes and quarantine recovery. Measure cohort load and evaluate ordering, batch and encryption where the use case requires them. |
| 5 | Credential issuer qualification | Verify a real training issuer, holder and contractor account mapping. Test expiry during provisioning and rehearse issuer key rotation. |
| 6 | Azure deployment and recovery | Deploy the hosts, database and network in a sandbox. Test scoped identity, schema compatibility, messaging recovery, tracing and teardown. Carry the same deployment through an incident and restore. |
| 7 | Application and workflow performance | Compare equivalent dispatch work and measure accepted, completed, blocked and uncertain cohort work under provider limits. Record raw samples, recovery and the evidence that would reopen the sizing decision. |
| 8 | Evolution | Rehearse projection migration and execution cutover with pending and cleanup work. Recheck the original design decision using measured evidence. |

Link every completed milestone to the chapter where a reader can reproduce its result. Use the [companion verification script](scripts/Test-Companion.ps1) for the existing mechanism exercises and [Requests acceptance script](scripts/Test-Requests.ps1) for the local lifecycle.

## Publication gates

Run an independent .NET reader through the continuous workflow and use their findings to revise the explanations. Include a short trial that asks the reader to explain the stale approval, the delayed Timeline, and the original operation lookup. Ask a second reader to apply the service-boundary decision in Chapters 4 and 38 after changing release ownership. [Reader trial rationale](book/REFERENCE-BOOK-REVIEW.md)

Build HTML, PDF and EPUB with a source reference that matches the companion archive and verification record. Qualify the equipment exercise at that revision before including it in an edition. Confirm release versions, publisher metadata, manuscript rights and the publication date before distribution.
