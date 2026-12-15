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
    Dispatch --> Plans[Onboarding plan and review]
    Dispatch --> Analysis[Candidate and permitted explanation]
    Dispatch --> Evidence[Training evidence]
    Plans --> Store[(SQLite application records and outbox)]
    Evidence --> Store
    Analysis -. optional .-> Runner[Local inference runner]
    Store --> Relay[Relay and independent deliveries]
    Relay --> Tasks[Task coordinator and fulfilment]
    Relay --> Timeline[Timeline]
    Relay --> Notices[Notifications]
    Tasks --> Provider[Provider simulator]
    Provider --> Effects[(Independent provider records)]
```

| Responsibility | Owned decisions and records |
| --- | --- |
| Plans | Tenant, requester, draft, approved terms, decision, cancellation, retry receipts, delegated status grants |
| Analysis | Versioned candidate terms and the permitted sources used to explain them |
| Training evidence | Internal completion, contractor challenge, holder verification and minimal receipt |
| Coordinator | Five required tasks, prerequisite checks, progress and retained launch work |
| Fulfilment | Stable allocation identity, attempt, provider reference, ownership and targeted release |
| Timeline and Notifications | Separate deliveries and display records. Timeline can lag while plan status remains current. |

Store the plan, messages and task ledger in one local SQLite database. Keep provider effects in another database so a saved provider action and an application write can fail independently. The first demo runs one host per database. The broker deployment later replaces the local relay transport and uses PostgreSQL for application and messaging state. [Azure event-driven architecture](https://learn.microsoft.com/en-us/azure/architecture/guide/architecture-styles/event-driven)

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
