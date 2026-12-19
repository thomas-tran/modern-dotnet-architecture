# ServiceMind roadmap

ServiceMind starts with Maya's database request and grows into a multi-task onboarding plan. The [publication proposal](book/PROPOSAL.md) fixes the reader journey. The [publication plan](book/PLAN.md) sets the manuscript and verification standard. The [use case](book/SERVICEMIND-USE-CASE.md) and [Sinew feature map](book/SINEW-FEATURE-COVERAGE.md) guide implementation.

## What runs today

| Area | Evidence |
| --- | --- |
| Full onboarding demo | Local browser and API exercise Maya’s five-task plan, Priya’s revision-aware approval, lost provider reply, assistant revocation, cancellation, expiry and Daniel’s verified training evidence. .NET and Docker runs preserve records across restart. [Demo guide](guide/02-servicemind-demo.md) |
| Headset requests | Equipment has its own routes and records. The browser and API cover model revision, human review, manual dispatch and requester receipt. [Companion exercise](samples/ServiceMind.ServiceDesk/guide/03-headset-request.md) |
| VPN incidents and payroll status | The desk preserves the original response clock through handoff, retains a critical alert in the operator inbox and separates private activity, published payroll updates and requester-confirmed repairs. [Companion exercise](samples/ServiceMind.ServiceDesk/guide/04-service-desk.md) |
| Knowledge and analyst copilot | Tenant-scoped indexed search and read-time citation checks support VPN and payroll. Operators can draft from an active source and verify a citation before acting. [Companion exercise](samples/ServiceMind.ServiceDesk/guide/05-knowledge-copilot.md) |
| Queue permissions and recovery rehearsal | Signed test identities separate intake, specialist, on-call and publisher access. The pilot rehearsal measures a mixed local workload, database restart and logical restore. [Companion exercise](samples/ServiceMind.ServiceDesk/guide/06-queue-permissions-and-recovery.md) |
| React workspace | In the service desk sample, the employee overview, incident queue with focused case and cited copilot, equipment, status and publishing share one application shell and API. The onboarding demo has its own workspace. [Workspace guide](samples/ServiceMind.ServiceDesk/guide/07-workspace.md) · [Onboarding workspace](guide/02-servicemind-demo.md#use-the-react-workspace) |
| Broker-backed staff and contractor workflows | Separate .NET web and worker processes use PostgreSQL and RabbitMQ through Sinew 1.0.0. Signed identities, Moodle REST and SD-JWT evidence, recovery, cancellation, expiry and restart passed against local fixtures on the stable package set. [Local verification](docs/servicemind/LOCAL-PRODUCTION-VERIFICATION.md) |
| Eligibility | Synthetic caller and advisory duration checks over HTTP. The Windows x64 JIT and Native AOT builds passed the same ten cases and home page check. [Eligibility lab](guide/01-onboarding-eligibility.md) |
| Requests module | `src/Modules/Requests` owns intake, term revisions, approval and cancellation, with a pure approval policy, one conditional commit, retry receipts and problem details. SQLite serves the reader labs and PostgreSQL the integration tests; both stage the outgoing messages in the decision's transaction. 135 unit, 15 integration (Testcontainers) and 67 HTTP tests pass. [Requests API](src/Hosts/ServiceMind.Requests.Api/README.md) |
| Reliable messaging mechanisms | Connected SQLite producer and consumer lessons demonstrate rollback, replay, independent subscriber effects and conflicting-payload rejection. Deliberate early commit and shared inbox faults fail as expected. [Lesson suite](src/ServiceMind.Lessons/README.md) |
| AI and digital trust exercises | Saved candidate validation, scoped retrieval, five-task accounting and bounded recorded tool use. The pinned SD-JWT protocol exercise verifies selective presentation and rejects invalid proofs. The SQLite challenge lesson separately tests receipt acceptance. [Companion exercises](book/EDITION-NOTES.md) |
| Local and Azure foundations | Chapter 25's PostgreSQL and RabbitMQ recipe was verified separately. The Azure messaging and identity Bicep foundation compiles and has a manual preview example. [Azure foundation](infra/azure/README.md) |
| Performance | The PowerShell startup run records 12 paired first-response samples per executable with Sinew 1.0.0, the environment and executable hashes. [Raw measurements](benchmarks/startup-sinew-1.0.0-observations.json) |
| Reader formats | HTML, tagged PDF and EPUB cover all 38 chapters with their authored figure descriptions. The format checks and EPUBCheck passed. [Publishing guide](publishing/README.md) |

## Joint ebook and service desk build

Deliver the standalone service desk as the production application. Use its implemented workflows and verification evidence in the ebook. Onboarding remains the continuing reader example. The [production plan](docs/servicemind/PRODUCTION-PLAN.md#service-desk-release-path) defines the release gates and the [publication plan](book/PLAN.md#the-wider-product-scenario) maps verified behaviour to reader exercises.

| Sequence | Product increment | Acceptance |
| --- | --- | --- |
| 1 | Onboarding and equipment modules | Onboarding and equipment now own their routes and records and share caller context, Sinew dispatch and SQL transactions. Evaluate shared approval code as further catalogue services are added. |
| 2 | Headset request | The companion covers stale review, decision retry, decline, manual dispatch and requester receipt. Qualify the workflow with pilot users and the intended reviewer and operator accounts. |
| 3 | VPN incidents and payroll status | The companion covers triage, handoff, critical alerts and acknowledgement, public payroll publication and requester-confirmed recovery. Pilot qualification still includes a live on-call channel and business calendar. |
| 4 | Knowledge and assisted handling | The service desk cites exact revisions and rechecks audience, publication and incident revision when reopening a draft. Qualify query load and compare a pinned model with the deterministic baseline before enabling model inference for pilot data. |
| 5 | Controlled pilot | Provision the dedicated trial subscription with the [Azure pilot runbook](samples/ServiceMind.ServiceDesk/infra/azure/PILOT.md). Qualify live Entra access, application continuity, load, managed standby failover and point-in-time restore. Compare the pilot outcomes with the incumbent desk. |
| 6 | Problem, change and CMDB | The React workspace correlates specialist-queue incidents, records known errors, manages a service-scoped dependency graph, and captures independent change approval with versioned assessment and manual implementation evidence. [Operations lab](samples/ServiceMind.ServiceDesk/guide/08-problem-change-cmdb.md) |
| 7 | Major incident and recovery workflow | Coordinate service incidents, publish updates, cite diagnostic evidence and independently authorize a bounded recovery plan. Retain execution and confirmation state for transactional recovery. [Major incident lab](samples/ServiceMind.ServiceDesk/guide/09-major-incident-recovery.md) |
| 8 | Enterprise analytics and SLA management | Role-scoped dashboards, immutable incident deadline assignments, versioned SLA policy publication, conditional recovery risk estimates, time-split evaluation and a populated synthetic analytics fixture. [Analytics and SLA lab](samples/ServiceMind.ServiceDesk/guide/10-analytics-sla.md) |
| 9 | Business calendars, integrations and managed remediation | Versioned IANA-zone working calendars with dated holidays and immutable SLA binding. Signed monitoring workload ingestion, assessed fixed recipes, independent approval, leased execution, operation reconciliation and exact health verification. [Companion lab](samples/ServiceMind.ServiceDesk/guide/11-business-calendar-integrations-remediation.md) |
| 10 | Cross-service inventory, discovery and paging | Tenant-wide dependency impact with scoped detail, dual-queue coordination, signed collector observations and reviewed reconciliation, plus durable PagerDuty-compatible trigger, acknowledgement and resolution delivery. [Companion lab](samples/ServiceMind.ServiceDesk/guide/12-inventory-discovery-paging.md) |
| 11 | Governed AI recipes, evaluation and integration qualification | Fixed, versioned recipes with exact knowledge and target binding, independently promoted learned classifier and rules baseline, service-scoped integration evidence, signed fixture recovery and measured local workloads. [Companion lab](samples/ServiceMind.ServiceDesk/guide/13-governed-ai-automation-and-qualification.md) |
| 12 | Live enterprise pilot qualification | Qualification workspace and deployment-bound evidence review implemented. Read-only checks cover Azure context, browser identity, provider receipts and recovery markers. Live execution is blocked because the cached trial tenant cannot authenticate. Activate the dedicated pilot, qualify actual recipients, managed effects, load, standby failover and point-in-time recovery. [Companion lab](samples/ServiceMind.ServiceDesk/guide/14-live-pilot-qualification.md) |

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

## Companion architecture migration

The [editorial and architecture review](book/EDITORIAL-AND-ARCHITECTURE-REVIEW.md) sets out six migration phases. Phases 0 to 2 are complete as of 19 December 2026. The first half of Phase 3 is complete too: the onboarding demo now runs on the Requests module and a new Fulfilment module, a parity test compares it with the earlier demo, and Fulfilment reports provisioned and released resources to Requests as the book describes.

| Phase | State | Next step or acceptance |
| --- | --- | --- |
| 0. Stabilise | Done | Central build and package settings, a format gate, CI for every test project, architecture tests with a shrinking baseline, contract snapshots. |
| 1. Cut scope | Done | The IT service desk is a separate solution in [samples/ServiceMind.ServiceDesk](samples/ServiceMind.ServiceDesk/README.md). The onboarding solution builds without it. |
| 2. One Requests module | Done | `book/lesson-sources.json` points the Requests chapters at module files. |
| 3A. Port the Demo to Requests and Fulfilment | Done | The demo's plan routes run on `src/Modules/Requests` and `src/Modules/Fulfilment`. A 97-observation parity test records the earlier demo and lists 15 accepted differences. The table-ownership baseline is empty. |
| 3A.2 Report resource outcomes to Requests | Done | Fulfilment publishes `ResourceProvisionedV1` and `ResourceReleasedV1` on the `resource-outcomes` topic. The `requests` consumer guards readiness in its inbox transaction, makes a case Ready when every required task is accepted, and stages `ReleaseResourceV1` for what a cancelled or superseded case no longer needs. `TaskProgressedV1` is retired and recorded as removed. Entity names match `infra/azure/messaging.bicep`. |
| 3B. Split the rest of DemoStore | Next | Move Timeline, Notifications and Analysis out of the demo host into modules with their own schemas and consumers. Split the worker into the roles the Azure template names, so each can take its own identity. |

Port plan for the onboarding demo, carried from Phase 2 and completed in Phase 3A:

1. **Close the module's gaps first.** Per-case reviewer assignment and the contractor flag (the Demo stores both per plan; the module has only per-tenant reviewer grants). The database-reuse term and its fixture rule. Storing the intake candidate. Delegated agent reads with acting-for and a time-limited grant. An operator read, a list query and a progress read model, probably through a reader interface in the Contracts project. Decide whether evidence and training records belong to Requests or to an Evidence module, since they reference plan revisions today.
2. **Move task work to Fulfilment.** Approval stages the fulfilment commands, and Fulfilment creates the tasks. Fulfilment owns the cancellation transitions (cancelled, release-pending, preserved), driven by the cancel-operation message.
3. **Prove parity.** Run one scenario script against the Demo's routes and the module-backed routes. Compare status codes, state, revision, stable decision and operation identifiers, and the kinds and number of staged messages after each step, including rollbacks. Cover intake (create, repeat, changed, hidden), terms (bounds, reuse rule, stale, unchanged), approval refusals and the concurrent race, retry keys, cancellation before and after approval, the agent's grant (on, off, expired) and the evidence challenge bound to a revision. List the accepted differences explicitly: error body shape, receipt scope and key length, and message names.
4. **Delete the duplicates.** `Features/PlanSlices.cs`; the plan, receipt and grant parts of `Data/DemoStore.cs` and their tables; the Demo outbox and relay in favour of the Sinew relay; `DemoReply` for these routes; and `Data/Sql.cs` once `WorkflowStore` and `EvidenceStore` use explicit SQL for each engine.
5. **Compose and resync.** Host the module in the Demo with `AddRequestsModule` on PostgreSQL and the Requests contracts registered with Sinew messaging. If routes change, update the React workspace, `guide/02-servicemind-demo.md` and Chapters 11, 13 and 20.

Known gaps to close alongside: the end-to-end broker-outage and database-restart checks do not run in CI; expired retry receipts are never purged; the table-ownership architecture test reads SQL as text; the Azure Service Bus path has not run, and the worker runs the relay and every consumer in one process, so it cannot take the template's per-role identities until it is split; a production RabbitMQ broker must provision the `servicemind-resource-outcomes` exchange and the `requests` queue; earlier SQLite demo data folders are refused after the schema changes; existing PostgreSQL deployments have no migration from the earlier demo tables; and a second SD-JWT presentation in one process fails (an earlier defect).

## Publication gates

Run an independent .NET reader through the continuous workflow and use their findings to revise the explanations. Include a short trial that asks the reader to explain the stale approval, the delayed Timeline, and the original operation lookup. Ask a second reader to apply the service-boundary decision in Chapters 3 and 36 after changing release ownership. [Reader trial rationale](book/REFERENCE-BOOK-REVIEW.md)

Build HTML, PDF and EPUB with a source reference that matches the companion archive and verification record. Qualify the equipment exercise at that revision before including it in an edition. Confirm release versions, publisher metadata, manuscript rights and the publication date before distribution.
