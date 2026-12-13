# Principal technical author's recommendation

If I were responsible for publishing **Architecting Modern .NET Applications**, I would undertake a structural revision before expanding the existing chapters.

The book has the potential to occupy a distinctive position in the .NET architecture space. Its strongest opportunity is to explain how several modern architectural approaches work together through the evolution of a single application.

My ambition would be to produce a book that a senior developer can learn from, a solution architect can reference during a design discussion, and an engineering team can use when establishing a greenfield project.

## 1. Establish a stronger identity for the book

I would refine the publication identity slightly.

# Architecting Modern .NET Applications

### Vertical Slices, Event-Driven Architecture and AI Agents

**A practical guide to designing reliable, maintainable and intelligent applications with .NET**

*Featuring ServiceMind, an open-source reference application built with Sinew, local AI and SD-JWT.*

The book should have three architectural pillars.

| Pillar | Central question |
|---|---|
| **Vertical Slice Architecture** | How do we organise software so that business capabilities can evolve independently? |
| **Event-Driven Architecture** | How do we coordinate business processes reliably across time and failure boundaries? |
| **AI-enabled architecture** | How do we introduce intelligent behaviour while preserving deterministic business rules and human authority? |

Sinew provides the implementation framework connecting these pillars. SD-JWT introduces an advanced identity and privacy scenario. Native AOT demonstrates runtime optimisation. Azure demonstrates operational deployment.

This hierarchy will prevent the book from becoming a collection of unrelated technologies.

---

## 2. Tell the story of an evolving architecture

This is my most important editorial recommendation.

Readers should experience the circumstances that cause an architecture to evolve. Each architectural pattern should arrive when ServiceMind encounters a problem that justifies its introduction.

### The architectural journey

```mermaid
flowchart TD
    A["A simple service request"] --> B["A growing collection of features"]
    B --> C["Vertical Slice Architecture"]
    C --> D["Increasing business complexity"]
    D --> E["Domain policies and modular boundaries"]
    E --> F["Work must survive application failure"]
    F --> G["Event-Driven Architecture"]
    G --> H["Reliable messaging and coordination"]
    H --> I["Users submit ambiguous requests"]
    I --> J["Local AI and constrained agents"]
    J --> K["External organisations join"]
    K --> L["Selective disclosure and digital trust"]
    L --> M["Operational and scaling requirements"]
    M --> N["Azure deployment and performance engineering"]
```

For example, the transactional outbox chapter should begin with a reasonable implementation that fails under realistic conditions.

The reader discovers the failure, investigates its cause, considers alternatives and understands why the outbox is appropriate.

That progression develops architectural judgement.

---

## 3. Introduce architectural storytelling

The existing ServiceMind scenario is good, but its fictional organisation needs more depth.

I would introduce a recurring cast of people with different responsibilities and competing requirements.

| Character | Responsibility | Architectural concern |
|---|---|---|
| Maya | New software engineer | Developer experience |
| Priya | Engineering manager | Approval and accountability |
| Alex | Platform engineer | Provisioning and reliability |
| Sarah | Security architect | Identity and least privilege |
| Daniel | External contractor | Privacy and verifiable evidence |
| Oliver | Operations engineer | Monitoring and recovery |
| ServiceMind Assistant | AI agent | Interpretation and delegated capabilities |

These characters should encounter consequences that motivate technical decisions.

### Example of publication-grade storytelling

> **Monday, 9:12 AM**
>
> Priya approves Maya's request for a development database. The application confirms her decision, and Maya receives an updated status.
>
> Three minutes later, the platform team discovers that RabbitMQ has been unavailable since 9:08 AM.
>
> At 10:30 AM, Maya contacts the service desk. Her request says approved, but she still has no database.
>
> Oliver searches the application logs. He can find the approval. He cannot find a provisioning operation.
>
> The team now faces a deceptively simple question.
>
> **What exactly did the application promise when it returned a successful response?**

This is where the transactional outbox chapter should begin.

The reader now has a reason to understand atomicity, dual writes, message delivery and recovery.

---

## 4. Teach architecture through competing designs

Every significant architectural decision should include credible alternatives.

Currently, the manuscript introduces several good solutions too quickly.

For example, a chapter on application organisation should examine four possible designs.

| Design | Strengths | Costs | Suitable circumstances |
|---|---|---|---|
| Traditional layered architecture | Familiar structure and separation of responsibilities | Feature changes can span multiple layers | Conventional applications with stable responsibilities |
| Clean Architecture | Explicit dependency direction and isolated business rules | Additional abstractions and mapping | Complex domains with important invariants |
| Vertical Slice Architecture | Feature cohesion and independent evolution | Requires discipline around shared behaviour | Applications undergoing frequent feature changes |
| Modular monolith with vertical slices | Business ownership and cohesive features | Requires enforceable module boundaries | Growing greenfield applications |

Then demonstrate why ServiceMind selects its particular combination.

### The architectural philosophy I recommend

| Architectural principle | Application in ServiceMind |
|---|---|
| Modular monolith | Organise business capabilities |
| Vertical slices | Organise individual operations |
| Clean Architecture | Protect important business rules |
| CQRS | Separate commands and queries where useful |
| Domain-driven design | Model business concepts and invariants selectively |
| Event-driven architecture | Coordinate independent reactions and durable workflows |
| Ports and adapters | Isolate external infrastructure when justified |

The book should explicitly explain where these approaches complement one another and where their excessive application introduces unnecessary complexity.

This could become one of the book's most valuable contributions.

---

## 5. Restructure the book into eight parts

I recommend consolidating some existing chapters and introducing several foundational chapters that are currently missing.

The following is my proposed second-edition manuscript structure.

### Part I — Foundations of modern application architecture

| Chapter | Proposed title |
|---|---|
| 1 | The architecture behind a simple request |
| 2 | Understanding the forces that shape software architecture |
| 3 | Introducing ServiceMind, our reference application |
| 4 | Choosing an architecture for a greenfield .NET application |

Introduce architectural characteristics, maintainability, coupling, cohesion, reliability, complexity and architectural trade-offs.

### Part II — Designing around business capabilities

| Chapter | Proposed title |
|---|---|
| 5 | Rethinking traditional layered architecture |
| 6 | Understanding Vertical Slice Architecture |
| 7 | Combining vertical slices with Clean Architecture |
| 8 | Designing a modular monolith |
| 9 | Building the first complete feature with Sinew |
| 10 | Modelling business rules, approvals and concurrency |

This should be one of the most substantial parts of the book.

### Part III — Designing event-driven applications

| Chapter | Proposed title |
|---|---|
| 11 | Thinking in commands, queries and events |
| 12 | Designing event contracts and integration boundaries |
| 13 | Moving from synchronous calls to asynchronous messaging |
| 14 | Reliable messaging with the transactional outbox |
| 15 | Idempotency, inboxes and duplicate delivery |
| 16 | Eventual consistency and distributed workflows |
| 17 | Sagas, compensation and long-running processes |

This is the second major architectural foundation.

### Part IV — Building intelligent applications

| Chapter | Proposed title |
|---|---|
| 18 | Where artificial intelligence belongs in an application |
| 19 | Running small language models locally |
| 20 | Designing structured and deterministic AI integrations |
| 21 | Retrieval-augmented generation and knowledge boundaries |
| 22 | Building an event-driven AI onboarding agent |
| 23 | Governing agent identity, capabilities and human approval |

The AI assistant becomes a genuine participant in the architecture.

### Part V — Identity, privacy and digital trust

| Chapter | Proposed title |
|---|---|
| 24 | Designing identity and authorisation boundaries |
| 25 | Understanding selective disclosure with SD-JWT |
| 26 | Verifying contractor credentials |
| 27 | Integrating verifiable evidence into business workflows |

### Part VI — From development to production

| Chapter | Proposed title |
|---|---|
| 28 | Building a reproducible local development environment |
| 29 | Mapping the reference architecture to Azure |
| 30 | Infrastructure as code and deployment automation |
| 31 | Observability, diagnostics and operational recovery |
| 32 | Reliability, security and production readiness |

### Part VII — Performance engineering

| Chapter | Proposed title |
|---|---|
| 33 | Understanding the cost of application architecture |
| 34 | Source generation, Sinew and Native AOT |
| 35 | Measuring application and workflow performance |
| 36 | Scaling event consumers and AI workloads |

### Part VIII — Applying the architecture

| Chapter | Proposed title |
|---|---|
| 37 | Evolving the modular monolith |
| 38 | When to introduce microservices |
| 39 | Applying the architecture to another business domain |
| 40 | Architectural lessons and future evolution |

The final chapter count should remain flexible during technical editing.

---

## 6. Introduce a commercial-grade chapter standard

I would adopt a consistent editorial framework for substantial chapters.

| Section | Purpose |
|---|---|
| Opening scenario | Establish a realistic problem |
| Learning objectives | Explain what the reader will understand |
| Architectural concepts | Develop the underlying theory |
| Initial design | Introduce the simplest reasonable solution |
| Limitations | Demonstrate where the initial design becomes insufficient |
| Alternative approaches | Compare credible solutions |
| Architectural decision | Explain the selected approach |
| Architecture diagrams | Establish structural and behavioural understanding |
| Implementation | Build the solution incrementally |
| Step-by-step walkthrough | Explain how the implementation executes |
| Failure scenarios | Demonstrate behaviour when dependencies fail |
| Testing strategy | Verify the architectural guarantees |
| Security considerations | Identify trust boundaries and risks |
| Trade-offs | Explain costs and limitations |
| Common mistakes | Help readers recognise problematic designs |
| Summary | Reinforce transferable principles |
| Exercises | Encourage independent application |
| Further reading | Provide authoritative references |

Individual chapters can vary their structure according to the subject.

### Recommended editorial targets

| Chapter type | Suggested length |
|---|---:|
| Introductory | 1,500–2,500 words |
| Architectural concepts | 3,000–5,000 words |
| Implementation | 3,500–6,000 words |
| Advanced technical subjects | 4,000–6,000 words |
| Practical laboratories | 1,500–3,000 words |

I would initially target approximately **90,000–120,000 words**, subject to technical and editorial review.

---

## 7. Establish a professional diagram language

The current sequence diagrams are useful. The next revision needs a broader visual vocabulary.

I recommend adopting C4-style architecture views alongside UML sequence and state diagrams.

| Diagram | Reader's question |
|---|---|
| System context | Who interacts with the system? |
| Container | What applications and infrastructure exist? |
| Component | How is a module organised internally? |
| Dependency | Which code depends on which other code? |
| Sequence | What happens during execution? |
| State machine | Which business transitions are permitted? |
| Data model | What information is persisted? |
| Event topology | Who publishes and consumes each event? |
| Trust boundary | Where does identity or information cross a boundary? |
| Deployment | Where does each component execute? |

### Example — vertical slices and module boundaries

```mermaid
flowchart TB
    API["ASP.NET Core application"]

    subgraph Requests["Requests module"]
        direction TB

        subgraph Features["Vertical slices"]
            Submit["Submit Request"]
            Review["Review Request"]
            Approve["Approve Request"]
            Cancel["Cancel Request"]
        end

        Domain["Shared request policies and invariants"]
        Store[("Requests schema")]
    end

    API --> Submit
    API --> Review
    API --> Approve
    API --> Cancel

    Submit --> Domain
    Approve --> Domain
    Cancel --> Domain

    Submit --> Store
    Review --> Store
    Approve --> Store
    Cancel --> Store
```

*Figure 6.3. Proposed organisation of the Requests module. Each feature owns its operation, while the module retains shared business invariants and persistence ownership.*

Every figure should have a number, descriptive caption, accompanying explanation and accessible text alternative.

---

## 8. Make Sinew a compelling reason to read the book

One risk is that readers perceive the publication as framework marketing.

The best way to address this is to establish the architectural problem first, demonstrate its implementation requirements and subsequently introduce the relevant Sinew capability.

### Proposed recurring feature — Inside Sinew

Throughout the book, include short technical sections explaining what the framework does internally.

| Topic | Inside Sinew explanation |
|---|---|
| Dispatch | How generated routes connect requests to handlers |
| Source generation | What happens during compilation |
| Pipeline behaviour | How cross-cutting concerns execute |
| Authorisation | How caller kinds and policies are evaluated |
| Integration events | How publication enters the messaging infrastructure |
| Transactional outbox | How business and messaging transactions are joined |
| Consumer inbox | How duplicate deliveries are recognised |
| Sagas | How long-running coordination is persisted |
| Native AOT | How generated code supports ahead-of-time compilation |
| Manifest governance | How route access changes become reviewable |

Include direct implementations where useful so readers can evaluate the abstraction and understand its cost.

**Developers should finish the book understanding both the architecture and why Sinew is a productive implementation choice.**

---

## 9. Make the AI onboarding agent the flagship use case

The current database request is an excellent introductory example. It is too small to demonstrate the full architectural potential of the application.

I would progressively evolve it into an intelligent employee onboarding workflow.

### The business scenario

A new employee joins an organisation. The onboarding assistant receives the following request.

> Maya is joining the Inventory engineering team next Monday. Prepare her development environment, source repository access, collaboration tools and mandatory training assignments.

The assistant proposes a structured onboarding plan.

```mermaid
flowchart TD
    Request["Employee onboarding request"]
    AI["Local AI assistant"]
    Plan["Proposed onboarding plan"]
    Policy["Deterministic policy evaluation"]
    Approval["Human approval"]
    Event["OnboardingApproved"]

    Request --> AI
    AI --> Plan
    Plan --> Policy
    Policy --> Approval
    Approval --> Event

    Event --> Repository["Repository access"]
    Event --> Database["Development database"]
    Event --> Training["Training assignment"]
    Event --> Tools["Collaboration tools"]
    Event --> Environment["Development environment"]

    Repository --> Coordinator
    Database --> Coordinator
    Training --> Coordinator
    Tools --> Coordinator
    Environment --> Coordinator

    Coordinator["Onboarding workflow coordinator"]
    Coordinator --> Complete["Onboarding completed"]
    Coordinator --> Review["Manual intervention required"]
```

*Proposed business workflow. A detailed implementation would define explicit commands, event subscriptions, state transitions and compensation responsibilities.*

This single scenario naturally introduces:

- Vertical slices
- Event-driven architecture
- Local language models
- Human-in-the-loop decisions
- Parallel processing
- Distributed workflows
- Idempotency
- Saga coordination
- Partial failure
- Compensation
- Observability
- Performance engineering

The contractor variation introduces SD-JWT without changing the fundamental architecture.

It also provides a compelling performance demonstration for Sinew.

---

## 10. Introduce recurring architecture decision records

Each important decision should be documented in a concise, recognisable format.

### ADR-004 — Begin with a modular monolith

| Property | Decision |
|---|---|
| Status | Proposed |
| Context | A small team is developing a greenfield application with several related business capabilities. |
| Decision | Begin with a modular monolith organised around vertical slices. |
| Alternatives | Traditional layered monolith and independently deployed microservices |
| Benefits | Simpler deployment, local debugging and transaction management |
| Consequences | Module isolation requires deliberate enforcement |
| Revisit when | Independent scaling, security boundaries or ownership requirements justify extraction |

I would include a decision index in the appendices.

This would make the book particularly valuable to solution architects who want to reference individual decisions without rereading entire chapters.

---

## 11. Add recurring sections that build reader confidence

I recommend introducing five recognisable editorial callouts.

> **Architecture insight**
>
> A module owns a business capability. A vertical slice implements an operation within that capability. A deployment boundary determines where the code runs.

> **Common mistake**
>
> Publishing an integration event before the business transaction commits allows consumers to react to a decision that may subsequently roll back.

> **Inside Sinew**
>
> The generated dispatcher associates a typed request with its handler and access requirements during compilation.

> **Production consideration**
>
> A successful local messaging experiment establishes behaviour under its tested configuration. Production environments introduce additional operational and infrastructure requirements.

> **Try it yourself**
>
> Stop the notification consumer, approve three requests and inspect the state of the fulfilment workflow. Restart the consumer and verify the outstanding notifications.

These sections make a technical book easier to navigate and revisit.

---

## 12. Include the questions experienced architects actually ask

A publication-grade architecture book must address situations where its recommendations might be inappropriate.

I would explicitly include sections covering:

- When should you avoid vertical slices?
- When is a simple CRUD application sufficient?
- When does Clean Architecture introduce excessive abstraction?
- When does CQRS become unnecessary?
- When should two modules communicate synchronously?
- When should you avoid event-driven architecture?
- When is a saga excessive?
- When is a local language model unnecessary?
- When is a directory lookup preferable to SD-JWT?
- When does Native AOT introduce unacceptable limitations?
- When should a modular monolith remain a monolith?

These discussions establish credibility and help readers develop independent architectural judgement.

---

## 13. Design the book and repository as one publication

The companion repository should become part of the reading experience.

### Proposed repository structure

```text
modern-dotnet-architecture/
│
├── book/
│   ├── front-matter/
│   ├── part-01-foundations/
│   ├── part-02-vertical-slices/
│   ├── part-03-event-driven/
│   ├── part-04-artificial-intelligence/
│   ├── part-05-digital-trust/
│   ├── part-06-production/
│   ├── part-07-performance/
│   ├── part-08-evolution/
│   └── appendices/
│
├── architecture/
│   ├── decisions/
│   ├── diagrams/
│   └── reference-architecture/
│
├── src/
├── tests/
├── labs/
├── benchmarks/
├── deploy/
│   ├── local/
│   └── azure/
│
└── publishing/
```

Each verified implementation milestone should correspond to a repository tag that readers can check out.

The publication should eventually provide:

- A searchable online reading experience
- A professionally typeset PDF
- An EPUB edition
- Versioned reference application source
- Downloadable architecture diagrams
- Reproducible laboratories
- Benchmark reports
- A glossary and architecture decision index
- An errata and revision history

---

## 14. Establish publication quality gates

I would require each chapter to pass the following editorial checks before publication.

| Quality dimension | Acceptance criteria |
|---|---|
| Architectural accuracy | Decisions and alternatives are technically justified |
| Technical depth | The reader understands how and why the solution works |
| Code correctness | Included implementation examples compile against the documented version |
| Reproducibility | Exercises can be completed from a clean checkout |
| Diagram quality | Figures are accurate, readable and consistent |
| Security | Trust boundaries and relevant failure conditions are addressed |
| Evidence | Measured claims have reproducible supporting results |
| Editorial quality | Terminology, spelling, voice and explanations are consistent |
| Educational value | Readers can apply the principle to another application |
| References | Important technical claims link to authoritative sources |

I would also introduce independent technical review by experienced .NET, messaging, AI and identity practitioners before the first formal edition.

---

## 15. My recommended implementation roadmap

| Phase | Deliverable |
|---|---|
| **Phase 1 — Editorial foundation** | Revised publication proposal, contents, architectural principles and writing standards |
| **Phase 2 — Reference design** | Canonical architecture, domain model, module boundaries, events and architectural decisions |
| **Phase 3 — Exemplary chapters** | Three complete publication-quality chapters establishing the writing standard |
| **Phase 4 — Core manuscript** | Vertical slices, modular architecture and event-driven architecture |
| **Phase 5 — Companion implementation** | Working local reference application verified against the manuscript |
| **Phase 6 — Advanced manuscript** | AI onboarding, SD-JWT, Azure and performance |
| **Phase 7 — Technical verification** | Integration testing, failure exercises and benchmark evidence |
| **Phase 8 — Publication** | Technical review, copy-editing, design, web edition and PDF |

The manuscript should continue to lead implementation. Each architectural section should be implemented and verified before the corresponding chapters are finalised.

## Recommended reference publications

I would use these as complementary editorial benchmarks.

| Reference | What to learn from it |
|---|---|
| [Architect Modern Web Applications with ASP.NET Core and Azure](https://learn.microsoft.com/en-us/dotnet/architecture/modern-web-apps-azure/) | Publication structure and accessible architectural explanations |
| [.NET Microservices Architecture](https://learn.microsoft.com/en-us/dotnet/architecture/microservices/) | Architectural depth, distributed systems and implementation guidance |
| [Azure Architecture Center](https://learn.microsoft.com/en-us/azure/architecture/) | Reference architectures and architectural decision-making |
| [Vertical Slice Architecture — Jimmy Bogard](https://www.jimmybogard.com/vertical-slice-architecture/) | Feature cohesion and organisation around change |
| [eShopOnWeb](https://github.com/NimblePros/eShopOnWeb) | Relationship between a technical book and its companion application |
| [Azure Event-Driven Architecture](https://learn.microsoft.com/en-us/azure/architecture/guide/architecture-styles/event-driven) | Event-driven design considerations and trade-offs |

## Final editorial recommendation

I would **pause the expansion of all 32 existing chapters and establish the second manuscript's editorial and architectural foundation first.**

The next deliverable should be a comprehensive publication blueprint followed by three exemplary chapters.

1. **Understanding Vertical Slice Architecture**
2. **Combining Vertical Slices with Clean Architecture**
3. **From a Business Decision to Reliable Event-Driven Processing**

These chapters should establish the technical depth, diagram quality, narrative style, implementation detail and educational standard for the entire publication.

The ultimate measure of success is whether a reader can finish the book, start an entirely different greenfield application and confidently explain their architectural decisions, implement them and demonstrate how the application behaves under failure.

That is what would make this a lasting .NET reference book and, consequently, a credible introduction to the Sinew ecosystem.
