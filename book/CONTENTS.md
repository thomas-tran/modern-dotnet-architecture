# Contents

The [publication proposal](PROPOSAL.md) sets the edition order. **Draft** links open existing manuscript text for editorial review. **Outline** identifies a commissioned chapter that still needs its own manuscript. Supporting notes contain earlier experiments and examples.

[Introduction](INTRODUCTION.md) · [Publication plan](PLAN.md) · [Exemplar exercises](EXEMPLAR-REVIEW.md)

## Part I — Foundations of modern application architecture

| Chapter | Title | Manuscript status |
| --- | --- | --- |
| 1 | [The architecture behind a simple request](chapters/01-the-architecture-behind-a-simple-request.md) | Draft |
| 2 | [Understanding the forces that shape software architecture](chapters/02-understanding-the-forces-that-shape-software-architecture.md) | Draft |
| 3 | [Introducing ServiceMind, our reference application](chapters/03-introducing-servicemind-our-reference-application.md) | Draft |
| 4 | [Choosing an architecture for a greenfield .NET application](chapters/04-choosing-an-architecture-for-a-greenfield-dotnet-application.md) | Draft |

## Part II — Designing around business capabilities

| Chapter | Title | Manuscript status |
| --- | --- | --- |
| 5 | Rethinking traditional layered architecture | Outline. Trace a change to approved duration through a controller, service and repository. Compare the files and tests a team must change. Sources: [Understanding Vertical Slice Architecture](chapters/06-understanding-vertical-slice-architecture.md), [Choosing an architecture for a greenfield .NET application](chapters/04-choosing-an-architecture-for-a-greenfield-dotnet-application.md) |
| 6 | [Understanding Vertical Slice Architecture](chapters/06-understanding-vertical-slice-architecture.md) | Draft |
| 7 | [Combining vertical slices with Clean Architecture](chapters/07-combining-vertical-slices-with-clean-architecture.md) | Draft |
| 8 | Designing a modular monolith | Outline. Place Requests, Analysis and Fulfilment in one deployment. Draw write ownership and identify one forbidden cross-module dependency. Sources: [Choosing an architecture for a greenfield .NET application](chapters/04-choosing-an-architecture-for-a-greenfield-dotnet-application.md) |
| 9 | Building the first complete feature with Sinew | Outline. Build the first Sinew use case from input to response. Follow the generated route and exercise an access denial. Sources: [Understanding the forces that shape software architecture](chapters/02-understanding-the-forces-that-shape-software-architecture.md), [Understanding Vertical Slice Architecture](chapters/06-understanding-vertical-slice-architecture.md) |
| 10 | [Modelling business rules, approvals and concurrency](chapters/10-modelling-business-rules-approvals-and-concurrency.md) | Draft |

## Part III — Designing event-driven applications

| Chapter | Title | Manuscript status |
| --- | --- | --- |
| 11 | [Thinking in commands, queries and events](chapters/11-thinking-in-commands-queries-and-events.md) | Draft |
| 12 | Designing event contracts and integration boundaries | Outline. Version the approval fact. Give an older subscriber an event with an additional optional field and inspect its behaviour. Sources: [Thinking in commands, queries and events](chapters/11-thinking-in-commands-queries-and-events.md) |
| 13 | Moving from synchronous calls to asynchronous messaging | Outline. Interrupt a synchronous provider call after approval. Decide which result is immediate and which obligation needs durable delivery. Sources: [Thinking in commands, queries and events](chapters/11-thinking-in-commands-queries-and-events.md), [Reliable messaging with the transactional outbox](chapters/14-reliable-messaging-with-the-transactional-outbox.md) |
| 14 | [Reliable messaging with the transactional outbox](chapters/14-reliable-messaging-with-the-transactional-outbox.md) | Draft |
| 15 | [Idempotency, inboxes and duplicate delivery](chapters/15-idempotency-inboxes-and-duplicate-delivery.md) | Draft |
| 16 | Eventual consistency and distributed workflows | Outline. Pause the timeline subscriber while fulfilment proceeds. Explain the two visible states and reconcile them after recovery. Sources: [Idempotency, inboxes and duplicate delivery](chapters/15-idempotency-inboxes-and-duplicate-delivery.md), [Sagas, compensation and long-running processes](chapters/17-sagas-compensation-and-long-running-processes.md) |
| 17 | [Sagas, compensation and long-running processes](chapters/17-sagas-compensation-and-long-running-processes.md) | Draft |

## Part IV — Building intelligent applications

| Chapter | Title | Manuscript status |
| --- | --- | --- |
| 18 | [Where artificial intelligence belongs in an application](chapters/18-where-artificial-intelligence-belongs-in-an-application.md) | Draft |
| 19 | [Running small language models locally](chapters/19-running-small-language-models-locally.md) | Draft |
| 20 | Designing structured and deterministic AI integrations | Outline. Validate a structured suggestion against the catalogue, the evidence phrase and the current input version. Route ambiguous intent to a human. Sources: [Where artificial intelligence belongs in an application](chapters/18-where-artificial-intelligence-belongs-in-an-application.md), [Running small language models locally](chapters/19-running-small-language-models-locally.md) |
| 21 | [Retrieval-augmented generation and knowledge boundaries](chapters/21-retrieval-augmented-generation-and-knowledge-boundaries.md) | Draft |
| 22 | Building an event-driven AI onboarding agent | Outline. Have the assistant propose five onboarding tasks. Trace one human-approved revision through parallel work, partial failure and compensation. Sources: [Governing agent identity, capabilities and human approval](chapters/23-governing-agent-identity-capabilities-and-human-approval.md), [Onboard a cohort](working-notes/onboard-a-cohort.md) |
| 23 | [Governing agent identity, capabilities and human approval](chapters/23-governing-agent-identity-capabilities-and-human-approval.md) | Draft |

## Part V — Identity, privacy and digital trust

| Chapter | Title | Manuscript status |
| --- | --- | --- |
| 24 | [Designing identity and authorisation boundaries](chapters/24-designing-identity-and-authorisation-boundaries.md) | Draft |
| 25 | [Understanding selective disclosure with SD-JWT](chapters/25-understanding-selective-disclosure-with-sd-jwt.md) | Draft · [Decide whether a credential helps](working-notes/directory-or-credential.md) |
| 26 | [Verifying contractor credentials](chapters/26-verifying-contractor-credentials.md) | Draft |
| 27 | [Integrating verifiable evidence into business workflows](chapters/27-integrating-verifiable-evidence-into-business-workflows.md) | Draft |

## Part VI — From development to production

| Chapter | Title | Manuscript status |
| --- | --- | --- |
| 28 | Building a reproducible local development environment | Outline. Bring up the application, PostgreSQL, RabbitMQ and simulator locally. Offer inference as an optional profile and repeat a recovery drill. Sources: [Introducing ServiceMind, our reference application](chapters/03-introducing-servicemind-our-reference-application.md), [Mapping the reference architecture to Azure](chapters/29-mapping-the-reference-architecture-to-azure.md) |
| 29 | [Mapping the reference architecture to Azure](chapters/29-mapping-the-reference-architecture-to-azure.md) | Draft |
| 30 | [Infrastructure as code and deployment automation](chapters/30-infrastructure-as-code-and-deployment-automation.md) | Draft |
| 31 | [Observability, diagnostics and operational recovery](chapters/31-observability-diagnostics-and-operational-recovery.md) | Draft |
| 32 | [Reliability, security and production readiness](chapters/32-reliability-security-and-production-readiness.md) | Draft |

## Part VII — Performance engineering

| Chapter | Title | Manuscript status |
| --- | --- | --- |
| 33 | [Understanding the cost of application architecture](chapters/33-understanding-the-cost-of-application-architecture.md) | Draft |
| 34 | [Source generation, Sinew and Native AOT](chapters/34-source-generation-sinew-and-native-aot.md) | Draft |
| 35 | [Measuring application and workflow performance](chapters/35-measuring-application-and-workflow-performance.md) | Draft · [Onboard a cohort](working-notes/onboard-a-cohort.md), [Inject failure under load](working-notes/failure-injection-under-load.md), [Turn results into a capacity decision](working-notes/capacity-decision.md) |
| 36 | [Scaling event consumers and AI workloads](chapters/36-scaling-event-consumers-and-ai-workloads.md) | Draft · [Measure the cost of AI assistance](working-notes/cost-of-ai-assistance.md) |

## Part VIII — Applying the architecture

| Chapter | Title | Manuscript status |
| --- | --- | --- |
| 37 | Evolving the modular monolith | Outline. Revisit module boundaries as teams and workloads change. Evaluate a concrete extraction trigger against the cost of operating another host. Sources: [Choosing an architecture for a greenfield .NET application](chapters/04-choosing-an-architecture-for-a-greenfield-dotnet-application.md), [Reliability, security and production readiness](chapters/32-reliability-security-and-production-readiness.md) |
| 38 | When to introduce microservices | Outline. Evaluate a separate provisioning service against identity, scaling and release needs. Design a compatible migration and rollback. Sources: [Choosing an architecture for a greenfield .NET application](chapters/04-choosing-an-architecture-for-a-greenfield-dotnet-application.md), [Reliability, security and production readiness](chapters/32-reliability-security-and-production-readiness.md) |
| 39 | Applying the architecture to another business domain | Outline. Transfer the design to supplier quotes. Revisit revision guards, spending authority and the point at which funds must be reserved. Sources: [Combining vertical slices with Clean Architecture](chapters/07-combining-vertical-slices-with-clean-architecture.md), [Reliable messaging with the transactional outbox](chapters/14-reliable-messaging-with-the-transactional-outbox.md) |
| 40 | Architectural lessons and future evolution | Outline. Reconstruct the employee and contractor journeys and identify which decisions still hold when the workload or trust relationship changes. Sources: [Turn results into a capacity decision](working-notes/capacity-decision.md) |
