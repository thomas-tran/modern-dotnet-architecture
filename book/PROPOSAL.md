# Publication proposal

**Architecting Modern .NET Applications**

*Vertical Slices, Event-Driven Architecture and AI Agents*

## Editorial decision

Write a practical architecture book for developers and technical leads building or evolving a .NET application. The reader should be able to explain what an application decision establishes, who owns the work it creates, what happens when a dependency fails, and how to test the result.

Use ServiceMind, a service desk for development resources, as the recurring application. Begin with Maya’s database request because the reader can understand the work before learning the software vocabulary. Expand to a five-task onboarding plan after showing how a single decision survives competing writes and interrupted delivery. Introduce Daniel’s contractor training evidence as a separate case with a different trust problem.

The book’s main design decisions are about code organisation, business ownership and communication across time. AI, selective disclosure, Azure and Native AOT earn their chapters when they solve an explicit problem in the workflow. Each mechanism needs a practical alternative and a reason for the choice.

## Why the eight-part sequence works

| Part | New problem introduced | The result the reader can carry forward |
| --- | --- | --- |
| I | One request produces several decisions and outcomes | Separate a request, its eligibility, approval and resource availability. |
| II | Changes to review and submission must remain understandable and safe | Locate the feature, name the owner and preserve the terms that the reviewer actually saw. |
| III | Confirmed work must survive interrupted delivery and repeated attempts | Trace a committed instruction, one intended effect, delayed views and cleanup. |
| IV | Ambiguous text makes a rigid form or parser costly for some cases | Compare a simpler baseline, validate proposals, then restrict the assistant’s role and tools. |
| V | The organisation needs proof from outside its own directory | Establish who presents the evidence, what the issuer proved, and whether it still applies when work starts. |
| VI | Dependencies and operating identities change across environments | Reproduce a local setup, map it to Azure and investigate an interrupted case from the records. |
| VII | Startup, queue service and completed onboarding have different bottlenecks | Measure equivalent work, explain the limits of a result and choose a narrowly targeted change. |
| VIII | A team or business domain may change the reasons for the original design | Test a transition without losing outstanding work and repeat the reasoning in procurement. |

The order serves the dependencies between ideas. Part II can preview events because module boundaries need a name for published facts. Part III teaches the delivery contract. Part IV can discuss a delegated status read after the earlier chapters establish caller identity and access. Part V takes the deeper look at trusted identities and credentials. Chapter 4 chooses a starting deployment. Chapters 37 and 38 deal with migration and ownership only after the reader has operational evidence to work from.

## Where to reduce repetition

| Related chapters | Division of responsibility |
| --- | --- |
| 4, 5–8 | Chapter 4 chooses a starting deployment. Chapter 5 locates the cost of a change. Chapter 6 groups operations. Chapter 7 protects business policy through dependency direction. Chapter 8 names capability owners and enforces their boundaries. |
| 3, 9, 34 | Chapter 3 runs the small application. Chapter 9 explains how its Sinew feature fits together. Chapter 34 proves runtime compatibility under a measured publishing setup. |
| 11–17 | Move from meaning and compatibility through the HTTP handoff, producer commitment, receiver and provider recovery, delayed views, and finally multi-step coordination. |
| 18–23 | Establish whether a model improves the task, run one locally, validate its proposal, constrain retrieval, coordinate approved tasks and restrict delegated calls. |
| 23–27 | Chapter 23 deals with a software actor’s bounded access. Chapter 24 establishes authority across all entry paths. Chapter 25 teaches what can be disclosed. Chapter 26 checks a presentation and saves evidence. Chapter 27 decides what to do when that evidence expires. |
| 28–32 | Separate startup and connectivity, target cloud mapping, controlled rollout, daily diagnosis and restore behaviour. |
| 33–36 | Separate dispatch cost, AOT compatibility, measurements of real responses and downstream capacity. |
| 37–40 | Distinguish keeping an existing deployment, extracting ownership, transferring architecture to another domain and applying the complete reasoning to a failure. |

Each new walkthrough should examine a decision its neighbouring chapter does not already demonstrate. Where another chapter establishes a guarantee, refer to it and continue with the new condition.

## Depth and example choices

Use 90,000–120,000 words as a planning range for the full edition. Add depth when it helps readers make a decision or reproduce an outcome. Remove duplicate theory when a worked history already establishes the point. Use a shorter chapter where a rule or lab has one clear job.

Show Sinew’s generated routing and access checks through the running eligibility query. Explain the outbox, inbox, saga and manifest where each solves the business problem at hand. Tie framework claims to its pinned release. Use the five-task onboarding plan to show AI-assisted interpretation alongside human approval and explicit task completion. Compare a small local model against rules before selecting one.

Prefer directory evidence when the organisation already owns the training assertion. Use SD-JWT for the contractor scenario when selective disclosure reduces data collection and the issuer relationship justifies verification. Start the development journey on a laptop, map the same responsibilities to Azure, and qualify another cloud only when the adopter needs it. Compare Native AOT and regular publishing through the same public behaviour before measuring a runtime difference.

## Reader edition

The book should be understandable without a repository, cloud account or model download. Start sections with the reader’s problem when it gives the term meaning. Explain specialised terms before requiring them in an example. A small table or a labelled sequence should answer a question that prose alone would take longer to resolve.

Use the following evidence categories in the chapters that need them.

- An executable companion exercise names the tools, commands, inputs, expected output and test scope.
- A standalone teaching example isolates the rule it demonstrates and explains how to transfer its assertions to an application.
- A design walkthrough states its assumptions and gives the expected records and outcomes for a future implementation or an adopter’s system.

Reserve implementation milestones, editorial status and publication approvals for repository planning documents. The reader edition contains only the Introduction, chapters, exercises and reference material. Use working examples to show Sinew’s typed dispatch, access declaration and source generation. Treat messaging, agent control, digital trust and cloud integrations as architectural designs until their whole-system evidence exists.

The long-term publication includes a web edition, PDF, EPUB, companion source and figure assets. Books should retain the same figures, section titles and example boundaries across all formats. Maintain primary references where a feature, protocol or tool behaviour can change.

## Chapter outline

### Part I — Foundations of modern application architecture

| Chapter | Proposed title |
|---|---|
| 1 | The architecture behind a simple request |
| 2 | Understanding the forces that shape software architecture |
| 3 | Introducing ServiceMind, our reference application |
| 4 | Choosing an architecture for a greenfield .NET application |

### Part II — Designing around business capabilities

| Chapter | Proposed title |
|---|---|
| 5 | Rethinking traditional layered architecture |
| 6 | Understanding Vertical Slice Architecture |
| 7 | Combining vertical slices with Clean Architecture |
| 8 | Designing a modular monolith |
| 9 | Building the first complete feature with Sinew |
| 10 | Modelling business rules, approvals and concurrency |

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

### Part IV — Building intelligent applications

| Chapter | Proposed title |
|---|---|
| 18 | Where artificial intelligence belongs in an application |
| 19 | Running small language models locally |
| 20 | Designing structured and deterministic AI integrations |
| 21 | Retrieval-augmented generation and knowledge boundaries |
| 22 | Building an event-driven AI onboarding agent |
| 23 | Governing agent identity, capabilities and human approval |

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

## Release acceptance

Preserve chapter names and order unless a substantive dependency or audience issue warrants a change. Validate all navigation and illustrations after copy edits. Execute the printed lessons and exercise the application through its public interface. Record which results apply to the SQLite models, .NET eligibility host, local infrastructure and startup measurements.

Qualify the complete durable workflow, selected small-model evaluation, protocol-level credential verification and the Azure deployment separately. Require an independent technical and editorial review for a formal edition. The roadmap tracks companion milestones, review and publication metadata.

## Editorial references

- [Architect Modern Web Applications with ASP.NET Core and Azure](https://learn.microsoft.com/en-us/dotnet/architecture/modern-web-apps-azure/)
- [eShopOnWeb companion application](https://github.com/NimblePros/eShopOnWeb#ebook)
- [Designing Event-Driven Architecture](https://www.grizzlypeaksoftware.com/books/designing-event-driven-architecture)
- [Multi-Agent AI Engineering](https://www.packtpub.com/en-in/product/multi-agent-ai-engineering-9781806690879)
- [Azure Architecture Center event-driven design guidance](https://learn.microsoft.com/en-us/azure/architecture/guide/architecture-styles/event-driven)
