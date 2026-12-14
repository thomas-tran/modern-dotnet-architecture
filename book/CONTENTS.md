# Contents

The [publication proposal](PROPOSAL.md) sets the edition order. **Draft** links open existing manuscript text for editorial review. All forty chapters now have manuscript drafts. Supporting notes retain earlier experiments and examples. Each chapter identifies executable examples and proposed integration work; publication and independent technical review remain pending.

[Introduction](INTRODUCTION.md) · [Reading guide](READING-GUIDE.md) · [Glossary](GLOSSARY.md) · [Publication plan](PLAN.md) · [Exemplar exercises](EXEMPLAR-REVIEW.md) · [Editorial review](EDITORIAL-REVIEW.md) · [Edition notes](EDITION-NOTES.md) · [Build the reader editions](../publishing/README.md)

## Part I — Foundations of modern application architecture

| Chapter | Title | Manuscript status |
| --- | --- | --- |
| 1 | [The architecture behind a simple request](chapters/01-the-architecture-behind-a-simple-request.md) | Draft |
| 2 | [Understanding the forces that shape software architecture](chapters/02-understanding-the-forces-that-shape-software-architecture.md) | Draft |
| 3 | [Introducing ServiceMind, our reference application](chapters/03-introducing-servicemind-our-reference-application.md) | Draft |
| 4 | [Choosing an architecture for a greenfield .NET application](chapters/04-choosing-an-architecture-for-a-greenfield-dotnet-application.md) | Draft |

## Part II — Designing around business capabilities

Read Chapters 5–10 in order. Trace a change through layers, organise the operation as a slice, protect its business rules, place it inside a module, build the executable Sinew query and finally preserve an approval under competing writes. The HTTP feature and printed C# and SQLite lessons are runnable. The complete PostgreSQL workflow remains the subsequent companion milestone.

| Chapter | Title | Manuscript status |
| --- | --- | --- |
| 5 | [Rethinking traditional layered architecture](chapters/05-rethinking-traditional-layered-architecture.md) | Draft |
| 6 | [Understanding Vertical Slice Architecture](chapters/06-understanding-vertical-slice-architecture.md) | Draft |
| 7 | [Combining vertical slices with Clean Architecture](chapters/07-combining-vertical-slices-with-clean-architecture.md) | Draft |
| 8 | [Designing a modular monolith](chapters/08-designing-a-modular-monolith.md) | Draft |
| 9 | [Building the first complete feature with Sinew](chapters/09-building-the-first-complete-feature-with-sinew.md) | Draft |
| 10 | [Modelling business rules, approvals and concurrency](chapters/10-modelling-business-rules-approvals-and-concurrency.md) | Draft |

## Part III — Designing event-driven applications

Define messages and their contracts, then follow a decision through asynchronous handoff, outbox, inbox, delayed views and compensation. The transaction lessons are executable; the full broker integration remains a companion milestone.

| Chapter | Title | Manuscript status |
| --- | --- | --- |
| 11 | [Thinking in commands, queries and events](chapters/11-thinking-in-commands-queries-and-events.md) | Draft |
| 12 | [Designing event contracts and integration boundaries](chapters/12-designing-event-contracts-and-integration-boundaries.md) | Draft |
| 13 | [Moving from synchronous calls to asynchronous messaging](chapters/13-moving-from-synchronous-calls-to-asynchronous-messaging.md) | Draft |
| 14 | [Reliable messaging with the transactional outbox](chapters/14-reliable-messaging-with-the-transactional-outbox.md) | Draft |
| 15 | [Idempotency, inboxes and duplicate delivery](chapters/15-idempotency-inboxes-and-duplicate-delivery.md) | Draft |
| 16 | [Eventual consistency and distributed workflows](chapters/16-eventual-consistency-and-distributed-workflows.md) | Draft |
| 17 | [Sagas, compensation and long-running processes](chapters/17-sagas-compensation-and-long-running-processes.md) | Draft |

## Part IV — Building intelligent applications

Define the model task and evaluation first. Then introduce a local runner, output validation, permitted retrieval, five-task onboarding and agent authority. No model quality result is assumed.

| Chapter | Title | Manuscript status |
| --- | --- | --- |
| 18 | [Where artificial intelligence belongs in an application](chapters/18-where-artificial-intelligence-belongs-in-an-application.md) | Draft |
| 19 | [Running small language models locally](chapters/19-running-small-language-models-locally.md) | Draft |
| 20 | [Designing structured and deterministic AI integrations](chapters/20-designing-structured-and-deterministic-ai-integrations.md) | Draft |
| 21 | [Retrieval-augmented generation and knowledge boundaries](chapters/21-retrieval-augmented-generation-and-knowledge-boundaries.md) | Draft |
| 22 | [Building an event-driven AI onboarding agent](chapters/22-building-an-event-driven-ai-onboarding-agent.md) | Draft |
| 23 | [Governing agent identity, capabilities and human approval](chapters/23-governing-agent-identity-capabilities-and-human-approval.md) | Draft |

## Part V — Identity, privacy and digital trust

Establish identity and relying-party policy before token mechanics. Follow Daniel from selective disclosure through bound verification to evidence that can expire during a workflow.

| Chapter | Title | Manuscript status |
| --- | --- | --- |
| 24 | [Designing identity and authorisation boundaries](chapters/24-designing-identity-and-authorisation-boundaries.md) | Draft |
| 25 | [Understanding selective disclosure with SD-JWT](chapters/25-understanding-selective-disclosure-with-sd-jwt.md) | Draft |
| 26 | [Verifying contractor credentials](chapters/26-verifying-contractor-credentials.md) | Draft |
| 27 | [Integrating verifiable evidence into business workflows](chapters/27-integrating-verifiable-evidence-into-business-workflows.md) | Draft |

## Part VI — From development to production

Explain containers and configuration before Azure resources and infrastructure automation. Follow identity, diagnostics and recovery through the same business journey.

| Chapter | Title | Manuscript status |
| --- | --- | --- |
| 28 | [Building a reproducible local development environment](chapters/28-building-a-reproducible-local-development-environment.md) | Draft |
| 29 | [Mapping the reference architecture to Azure](chapters/29-mapping-the-reference-architecture-to-azure.md) | Draft |
| 30 | [Infrastructure as code and deployment automation](chapters/30-infrastructure-as-code-and-deployment-automation.md) | Draft |
| 31 | [Observability, diagnostics and operational recovery](chapters/31-observability-diagnostics-and-operational-recovery.md) | Draft |
| 32 | [Reliability, security and production readiness](chapters/32-reliability-security-and-production-readiness.md) | Draft |

## Part VII — Performance engineering

Define baselines and measurement boundaries before comparing dispatch, runtime builds, workflow completion and worker scale. Numerical examples are labelled illustrations until measured.

| Chapter | Title | Manuscript status |
| --- | --- | --- |
| 33 | [Understanding the cost of application architecture](chapters/33-understanding-the-cost-of-application-architecture.md) | Draft |
| 34 | [Source generation, Sinew and Native AOT](chapters/34-source-generation-sinew-and-native-aot.md) | Draft |
| 35 | [Measuring application and workflow performance](chapters/35-measuring-application-and-workflow-performance.md) | Draft |
| 36 | [Scaling event consumers and AI workloads](chapters/36-scaling-event-consumers-and-ai-workloads.md) | Draft |

## Part VIII — Applying the architecture

Revisit the decisions under changing ownership and workload. Evaluate service extraction, transfer the design to procurement and close with an evidence-based review of the two ServiceMind journeys.

| Chapter | Title | Manuscript status |
| --- | --- | --- |
| 37 | [Evolving the modular monolith](chapters/37-evolving-the-modular-monolith.md) | Draft |
| 38 | [When to introduce microservices](chapters/38-when-to-introduce-microservices.md) | Draft |
| 39 | [Applying the architecture to another business domain](chapters/39-applying-the-architecture-to-another-business-domain.md) | Draft |
| 40 | [Architectural lessons and future evolution](chapters/40-architectural-lessons-and-future-evolution.md) | Draft |
