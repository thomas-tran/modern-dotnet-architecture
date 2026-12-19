# ServiceMind application design

## The demonstration

Maya needs five things before joining Inventory. She asks for repository access, a development workspace, a temporary database, access to team tools, and a training assignment. The assistant proposes an onboarding plan. Maya confirms the exact terms and Priya approves that revision. The team can observe work in progress while some tasks wait for proof of completed training.

Daniel, a contractor, follows the same steps. The training provider issues portable evidence. Daniel discloses that he completed the course and keeps his score private. Maya can cancel while the provider is still working. ServiceMind tracks the original allocation, releases resources that belong to the plan, and preserves her earlier repository access.

The demonstration uses fictional identities and an independent simulated provider. Its baseline runs on .NET 10 and SQLite on a laptop. PostgreSQL, RabbitMQ and Azure are successive deployments of the architecture, with separate qualification. The book’s stateless eligibility host, Requests API, and mechanism lessons remain independent entry points.

## Structure and ownership

Use a modular monolith. A module owns the records and rules for a capability. A vertical slice handles one intention through the API, Sinew dispatch, business decision and storage. Apply the Clean Architecture dependency rule where business policy needs to run independently of infrastructure. Keep application-owned contracts at external boundaries. This lets a provider or inference runner change without redistributing state ownership. [Common web application architectures](https://learn.microsoft.com/en-us/dotnet/architecture/modern-web-apps-azure/common-web-application-architectures)

```mermaid
flowchart TB
    People[Employee, reviewer and operator] --> Web[ServiceMind .NET host]
    Web --> Dispatch[Sinew generated routes and access checks]
    Dispatch --> Requests[Requests module: plan, review, grants and training evidence]
    Web --> Analysis[Candidate and permitted explanation]
    Requests --> RequestsStore[(Requests records and outbox)]
    Analysis -. optional .-> Runner[Local inference runner]
    RequestsStore --> Relay[Relay and independent deliveries]
    Relay --> Fulfilment[Fulfilment module: tasks, attempts and release]
    Relay --> Timeline[Timeline]
    Relay --> Notices[Notifications]
    Fulfilment --> FulfilmentStore[(Fulfilment records and outbox)]
    FulfilmentStore -->|resource outcomes via relay| Requests
    Fulfilment --> Provider[Provider simulator]
    Provider --> Effects[(Independent provider records)]
```

| Responsibility | Owned decisions and records |
| --- | --- |
| Requests | Tenant, requester, assigned reviewer, draft, approved terms, decision, readiness, cancellation, accepted resource outcomes and release instructions, retry receipts, delegated status grants and training evidence |
| Analysis | Versioned candidate terms and the permitted sources used to explain them |
| Training evidence | Internal completion, contractor challenge and minimal receipt, kept by Requests; the host verifies the holder's presentation |
| Fulfilment | Five required tasks, stable operation identities, leases, attempts up to a limit, prerequisite checks through Requests, provider reference, ownership, expiry, targeted release, task activity and the resource outcomes it reports to Requests |
| Timeline and Notifications | Separate deliveries and display records. Timeline can lag while plan status remains current. |
| Problem management | Specialist-owned problem investigation, exact incident references, root cause, workaround and resolution evidence |
| CMDB | Tenant and service-scoped configuration inventory, directed dependencies, criticality and lifecycle revisions |
| Change management | Revisioned change terms, maintenance window, independent reviewer, captured dependency assessment and manual implementation outcome |
| Major incidents | Service-scoped declaration, commander, linked P1 evidence, public communications, recovery state and post-incident review |
| Recovery workflows | Immutable diagnosis and target references, independent short-lived approval, retained execution progress and requester verification |
| SLA policy | Tenant, service, initial priority, immutable published version, publication authority and the exact incident target assignments |
| Analytics and predictive insights | Role-filtered incident aggregates, service-level compliance, module states, bounded conditional survival estimates and time-split evaluation |

The operations modules share PostgreSQL transactions with the rest of the web application. A change's submitted graph fingerprint is compared against current configuration evidence before approval and implementation. An independent reviewer must hold both a specialist queue assignment and the change-reviewer role. The evidence assistant reuses permitted active knowledge and the bounded reranking adapter. This architecture uses synchronous decisions for locally owned state and retains asynchronous delivery for the onboarding provider workflows. [Problem, change and CMDB lab](../../samples/ServiceMind.ServiceDesk/guide/08-problem-change-cmdb.md)

The new recovery executor uses a durable, indexed queue of approved and monitoring runs in the application database. Serializable transactions and PostgreSQL `FOR UPDATE SKIP LOCKED` coordinate web replicas. The executor applies a fixed recovery recipe only after checking the current scope, revisions, source publication and expiry. Local incident effects and workflow progress share one transaction. The worker waits on requester confirmations and does not acquire authority to execute infrastructure commands. [Major incident and recovery lab](../../samples/ServiceMind.ServiceDesk/guide/09-major-incident-recovery.md)

On intake the incident module selects the current SLA policy by tenant, service and initial priority and atomically stores its immutable assignment with the incident. Analytics reads bounded, permission-filtered cohorts against indexed incident data in a repeatable-read snapshot. The statistical recovery model uses earlier right-censored observations and separates a matured holdout for evaluation. Enterprise viewers access aggregate summaries, specialists receive authorized queue projections, and employees see their own service levels. [Analytics and SLA lab](../../samples/ServiceMind.ServiceDesk/guide/10-analytics-sla.md)

Each module keeps its records and its outbox in its own SQLite file, and the host keeps timeline, notifications and relay deliveries in a third. Provider effects stay in another database so a saved provider action and an application write can fail independently. The first demo runs one host per data directory. The broker deployment replaces the local relay with Sinew's outbox, inbox and broker, and keeps each module in its own PostgreSQL schema. [Azure event-driven architecture](https://learn.microsoft.com/en-us/azure/architecture/guide/architecture-styles/event-driven)

## Workflow and data

| Record | Invariant |
| --- | --- |
| Plan | Scoped by tenant and stable plan identity. The owner confirms explicit terms. An edit creates a new review revision. |
| Decision | One human approval of the current confirmed revision. Repeat the same caller-scoped retry key to recover the committed result. |
| Task | One required row per task kind and plan. Every task has a stable operation identity. A course assignment and verified completion are separate facts. |
| Outbox and delivery | A decision and its outgoing work commit together. Recipients retain independent deliveries. Completing one delivery never removes another subscriber’s work. |
| Provider effect | Original operation identity uniquely identifies the result. Recovery looks up that operation. Release uses the exact resource reference and a stable release identity. |
| Training receipt | Bound to tenant, account, plan, review revision and validity interval. Contractor acceptance consumes the server-issued challenge in the same commit. |

```mermaid
sequenceDiagram
    participant M as Maya
    participant S as ServiceMind
    participant P as Priya
    participant W as Fulfilment
    participant V as Provider simulator
    M->>S: Submit and confirm seven-day terms
    P->>S: Open revision 1
    M->>S: Confirm three-day terms as revision 2
    P->>S: Approve revision 1
    S-->>P: Conflict. Read the current terms.
    P->>S: Approve revision 2
    S->>S: Commit decision, receipt and outgoing records
    S-->>P: Approval recorded
    S-->>W: Launch eligible tasks
    W->>V: Allocate using original operation
    V->>V: Save provider result
    Note over W,V: The reply can be lost here
    W->>V: Find the original result
    V-->>W: Return the same resource reference
    W-->>S: Save current outcome or retain cleanup
```

Repository and workspace tasks require current course-completion evidence. Training assignment and collaboration tools can proceed independently. A new database follows its allocation task. The book’s reuse case has its own database request and review. The local demonstration preserves resources it discovers as pre-existing. The extended workflow adds explicit reuse acceptance and a check for other active dependants before releasing that resource.

## Application contracts

| Operation | Caller | Observed result |
| --- | --- | --- |
| POST /api/plans | Employee or contractor | Saved intake and a candidate duration or clarification |
| PUT /api/plans/{id}/terms | Plan owner | New review revision for materially changed terms |
| POST /api/plans/{id}/approval | Assigned human reviewer | Approval receipt for the displayed revision. Repeated keys recover the decision. Stale revisions return 409. |
| GET /api/plans/{id}/progress | Current permitted reader | Bounded server-sent progress updates through a Sinew stream. Access is checked again before each snapshot. |
| POST /api/plans/{id}/cancellation | Plan owner | Recorded cancellation with retained cleanup for known and uncertain provider effects |
| POST /api/plans/{id}/evidence/verify | Holder for the selected case | Single-use acceptance of matching training evidence |
| GET /api/operator/plans/{id}/ledger | Operator | Original message, recipient and provider records for investigation |

The temporary database gets a persisted due time when ServiceMind accepts a provider result. At expiry, the worker retains a release for that exact database. The provider simulator applies the same release key on retry. The operator can advance the due time to exercise this behaviour during a short demo. The expiry record belongs only to a database created by the plan.

The first broker-backed deployment will publish versioned plan-approved facts and directed task-start commands. The producer owns the envelope and immutable message identity. Each consumer owns its inbox scope and its resulting writes. The provider adapter remains behind the operation boundary, with no provider call in the approval or receiving transaction. Keep the existing logical [contract and topology definitions](../../book/REFERENCE-ARCHITECTURE.md) as the starting point before defining the versioned wire payloads.

## AI and credential boundaries

A deterministic extractor is the default. It proposes a duration when one is stated and asks for clarification when it cannot identify one. The optional local runner returns structured candidate data through the same bounded adapter. Evaluate a small, locally licensed open-weight candidate against rules before making it the default. Store its exact artifact, input dataset, prompt, latency, memory, quality and missed-clarification results. A selected language model can propose and explain. The user confirms the terms. The reviewer approves. [Ollama structured output](https://docs.ollama.com/capabilities/structured-outputs)

The assistant’s progress tool needs a current plan-scoped grant and retains its agent caller kind. The server checks the requested plan and the represented account at every tool entry. Approval accepts a human reviewer under the current assignment. A text response never grants authority to change a plan.

For Daniel, use the core SdJwt.Net verifier on a presentation with holder key binding. Validate issuer and signature, disclosed completion, audience, nonce and lifetime. The application binds the session to Daniel’s synthetic account and current plan revision, consumes the challenge once, and retains the minimal decision and expiry. The selected presentation omits the score. Staff completion comes from an internal training assertion. Azure uses the organisation’s authenticated account and an explicit holder registration before acceptance. [RFC 9901 key binding](https://www.rfc-editor.org/rfc/rfc9901.html#section-3.3) · [SdJwt.Net library](https://github.com/openwallet-foundation-labs/sd-jwt-dotnet)

## Local and cloud deployment

| Concern | Laptop or Docker | Azure qualification target |
| --- | --- | --- |
| HTTP and background work | Single JIT host for the demonstration. Start the default baseline without any cloud account. | Container Apps with separately deployed ingress and workers when the execution or authorisation boundary requires it |
| Application data | SQLite for the single-host demo, then the book’s PostgreSQL recipe for durable integration | Azure Database for PostgreSQL with scoped access, schema migration and restore proof |
| Delivery | Local durable relay and named recipients, then RabbitMQ through Sinew messaging | Service Bus queues for directed work and topics with individual subscriptions for events |
| Identities | Synthetic account selector in the isolated lab | Microsoft Entra for users and scoped managed identities for relay, workers and observers |
| Inference | Deterministic fallback or optional local Ollama adapter | Separately qualified hosted inference; same candidate validation and tool authority |
| Recovery | Pause stages, lose a provider reply and restart the process | Measure backlog age, reconciliation, restore, retry and cleanup under the selected service limits |

```mermaid
flowchart TB
    User[Employee or reviewer] --> Identity[Microsoft Entra]
    User --> API[Container Apps ingress and Requests]
    Identity --> API
    API --> Postgres[(Azure Database for PostgreSQL)]
    Postgres --> Relay[Outbox relay identity]
    Relay --> Direct[Service Bus fulfilment queue]
    Relay --> Facts[Service Bus approval topic]
    Direct --> Worker[Fulfilment identity]
    Facts --> Notices[Notification subscription and identity]
    Facts --> History[Timeline subscription and identity]
    Worker --> Provider[Qualified provider adapter]
    Worker --> Postgres
```

Each consumer records its local outcome in PostgreSQL before completing its delivery. A directed fulfilment command and an approval event can arrive independently. Use the same durable operation identifiers when observing retries in both environments.

Keep one relay running or provision a trigger based on pending outbox work. A Service Bus queue can be empty while the outbox still contains all work. Qualify scaling, managed identities, network access, restore and costs on the actual environment. [Service Bus queues and topics](https://learn.microsoft.com/en-us/azure/service-bus-messaging/service-bus-queues-topics-subscriptions) · [Container Apps scaling](https://learn.microsoft.com/en-us/azure/container-apps/scale-app) · [Container Apps managed identities](https://learn.microsoft.com/en-us/azure/container-apps/managed-identity) · [Azure reliability guidance](https://learn.microsoft.com/en-us/azure/well-architected/reliability/)

Keep the Windows x64 Native AOT eligibility comparison as the qualified performance baseline. Promote a small progress or query host only after contract parity, native dependency and target image checks. Measure process startup separately from plan completion, which also includes human preparation, training evidence, broker delay and provider work. [ASP.NET Core Native AOT](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/native-aot?view=aspnetcore-10.0)

## Business-calendar and managed remediation boundaries

The calendar module publishes immutable working-day and shift definitions, IANA time zones and dated holidays. Each SLA policy revision binds an exact calendar version or elapsed time. Incident creation persists the resulting UTC deadlines, protecting historical assignments from later publication and escalation. The calculation consumes elapsed working seconds within local shifts, including real daylight-saving transitions. The current scope supports one shift per day.

Authenticated monitoring workloads carry specific VPN or payroll application roles. A transaction deduplicates the connector event and creates its specialist incident, SLA, alert and activity. Managed remediation is a separate authority. A permitted human operator requests a fixed recipe using an exact incident revision, active target revision and CMDB graph fingerprint. An independent reviewer supplies a ten-minute execution grant. Multiple replicas claim work using leased rows and PostgreSQL skip-locked selection. The operation ID is persisted before an external call, and every provider attempt is reserved transactionally. The HTTP request runs outside the database transaction.

```mermaid
flowchart LR
    M[Monitoring workload] --> A[Signed event API]
    A --> P[(PostgreSQL: event and incident)]
    O[Specialist operator] --> R[Remediation request]
    I[Independent reviewer] --> R
    R --> P
    P --> W[Leased execution worker]
    W --> H[Fixed HTTPS provider]
    H --> W
    W --> P
    P --> D[React queue and audit]
```

The provider is responsible for idempotently accepting the same tenant and operation ID and rejecting conflicting identities. An uncertain reply triggers a lookup. Any provider receipt permanently seals dispatch for that operation. A later disappearance of the receipt allows status-only reconciliation and retains the active target exclusion. Only exact provider identity and successful health evidence, with current approved application evidence, permit an atomic verified incident and completed operation. Failed or ambiguous outcomes keep the incident open. Active target and incident exclusions prevent competing operations. A restored database is inspected with outbound remediation disabled until existing effects have been reconciled. The production connector defaults to disabled and accepts only configured HTTPS origin, managed identity and service target allowlists. [Companion implementation lab](../../samples/ServiceMind.ServiceDesk/guide/11-business-calendar-integrations-remediation.md)

## Cross-service inventory and external paging

The configuration graph retains tenant and service ownership. Cross-service relationships require an inventory manager assigned to both specialist queues and exact endpoint revisions. The complete connected graph determines change and remediation risk and the assessment fingerprint. Restricted callers receive a count of affected configuration items in other queues. Historical assessments and AI assistance use the same scoped response projection. Cross-service execution requires dual-queue authority and the existing independent approval role.

Discovery accepts bounded batches from service-specific application identities, deduplicated by collector, service and batch ID, with monotonic source sequences. Observations have canonical external identities, separate review revisions and source snapshots. A review commits authoritative configuration and the observation decision together, checking both revisions. Collector reports cannot overwrite approved configuration or infer retirement from missing items. The read-only Azure collector submits minimal resource metadata.

```mermaid
flowchart LR
    C[Azure inventory collector] --> I[Authenticated discovery API]
    I --> O[(Observation ledger)]
    U[Inventory manager] --> R[Review observation and CI]
    O --> R
    R --> G[(CMDB and cross-service graph)]
    G --> A[Scoped impact and approval]
    P[P1 incident] --> D[(Paging intent)]
    D --> W[Leased paging executor]
    W --> PD[PagerDuty Events API]
    PD --> W
    W --> D
    H[Local on-call acknowledgement] --> D
    V[Verified incident recovery] --> D
```

The incident transaction appends a durable trigger event with a stable tenant/incident correlation key. Local acknowledgement and verified recovery enqueue follow-up actions. The executor reserves an attempt and lease, rechecks the local state and route fingerprint, and calls the fixed external endpoint outside the transaction. A correlated acceptance records API acceptance separately from human acknowledgement. Explicit rate limits allow bounded retries. Ambiguous replies and stale dispatch leases keep the original key and prevent another trigger. External delivery requires configured per-queue integration secrets and qualified escalation policies. [Companion lab](../../samples/ServiceMind.ServiceDesk/guide/12-inventory-discovery-paging.md)

## Governed automation and model evaluation

The Automation module owns versioned recipe definitions, published evidence bindings, immutable model evaluations, deployment decisions and incident-bound proposals. The Integrations module owns managed execution and provider health receipts. Advanced proposals combine authenticated service-specific monitoring signals, a trained local text classifier or rules baseline, an active CI and independently configured recipe targets. Every recommendation has a fixed recipe in the catalogue and cites an exact published operator article.

```mermaid
flowchart TD
    M[Signed monitoring signal] --> I[Triaged incident]
    I --> P[Governed recipe proposal]
    E[Labelled evaluation] --> R[Independent model reviewer]
    R --> P
    K[Published operator article] --> P
    C[Current configuration graph and target allowlist] --> P
    P --> A[Independent remediation approval]
    A --> W[Leased execution and reconciliation]
    W --> H[Exact provider health receipt]
    H --> V[Verified incident]
```

The learned model uses a reproducible, versioned local corpus. Its score and margin gate, recognized-word requirement and independent abstention cases limit recommendations. Model decisions and evaluation provenance persist per tenant and service. The proposal is bound to the requesting operator, evidence, current incident and CI revision, graph fingerprint, signal, recipe and model deployment version. A single linked remediation run preserves that provenance through execution. Changed evidence or revoked deployment blocks stale work; after uncertain effects the existing operation key remains available for reconciliation.

The qualification projection counts scoped, recorded connector evidence and outstanding cases while displaying the host profile and connector configuration. Actual production recipients, provider health, discovery identity and representative model quality require dedicated pilot validation. [Companion lab](../../samples/ServiceMind.ServiceDesk/guide/13-governed-ai-automation-and-qualification.md)

## Deployment-bound pilot evidence

The Automation module also owns versioned pilot qualification observations for eleven live release gates. The host supplies the deployment identity and immutable container image digest. The record key includes tenant, environment profile, deployment, release, gate and evidence version. A manager assigned to both specialist queues records the observation, opaque artifact reference, SHA-256 digest and outcome. An independent reviewer verifies the original evidence and records an acceptance or rejection. A later observation becomes the current pending version. Accepted blocked or failed observations retain their outcome.

The tenant-scoped ledger contains no uploaded raw provider credentials or user session tokens. The workspace identifies demo and signed-fixture evidence as rehearsal. Production evidence recording requires a configured immutable release identity. Operational connector receipts and independently reviewed provider observations provide evidence of the deployed capability. [Live pilot companion lab](../../samples/ServiceMind.ServiceDesk/guide/14-live-pilot-qualification.md)
