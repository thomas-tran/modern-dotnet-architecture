# Architecting Modern .NET Applications

**Vertical Slices, Event-Driven Architecture and AI Agents**

ServiceMind is the companion application for this independent guide. It follows an employee asking for a seven-day development database. A small model can suggest the right service. Only an authorised person can approve it. Readers should be able to trace that distinction from the browser to a test.

## Publication proposal

Follow the [full editorial proposal](book/PROPOSAL.md) and its [eight-part chapter sequence](book/CONTENTS.md).

A senior .NET developer should finish this book able to take a second business process, draw its write boundaries, choose a slice for each decision and prove what happens when delivery fails. A solution architect should be able to use the same figures in a design review. The editorial benchmark is the connection between explanation, architecture views and inspectable code in [Microsoft’s architecture book](https://learn.microsoft.com/en-us/dotnet/architecture/modern-web-apps-azure/) and its [eShopOnWeb companion](https://github.com/NimblePros/eShopOnWeb#ebook).

Follow Maya from a single development database to a proposed onboarding plan containing repository access, a workspace, collaboration tools and training. Priya approves a specific revision. Fulfilment reconciles each operation with its provider. The assistant can interpret a ticket and read a permitted status. Daniel, an external contractor, adds one new question to the same workflow. Can an external issuer establish current training while keeping his score private?

Vertical slices organise changes inside a module. Event contracts carry committed decisions to other owners. AI contributes candidate terms under the same revision and access rules as a human submission. Sinew supplies observable dispatch and messaging behaviour. The application supplies the business policy. Core SD-JWT supplies a way to present selected evidence when a first-party lookup is insufficient. Each technology earns its place through a reader experiment.

## Audience and approach

- .NET developers build one feature at a time and inspect failure cases.
- Architects compare the cost of a direct read, an isolated decision and a durable workflow.
- AI and identity engineers evaluate extraction separately from authority.
- Operators repeat the same scenarios locally and in a disposable Azure environment.

Start with .NET 10 and published Sinew packages. Keep the first decision exercise runnable without a model, external account or network service. Grow into a modular monolith with a local PostgreSQL store, RabbitMQ and hosted workers. Keep cloud-specific code at the edges. Extract a separate runtime only when isolation, ownership or measured performance justifies it.

## Reference journey

```mermaid
flowchart LR
  A[Employee ticket] --> B[Suggested service and duration]
  B --> C[Eligibility policy]
  C --> D[Manager reviews revision]
  D --> E[(Decision and two outbox records)]
  E --> F[Relay]
  F -->|FulfilRequest| G[Fulfilment worker]
  F -->|RequestApproved| X[Approval event exchange]
  X --> N[Notifications queue]
  X --> T[Activity timeline queue]
  G --> H[Simulated database]
```

This is the target workflow. The roadmap records delivery separately. Requests owns the revision and approval. Analysis owns suggestions. Fulfilment owns provider operations. Notifications reacts to recorded facts. A cancelled request stays cancelled even if a provider succeeds late.

The [reference architecture](book/REFERENCE-ARCHITECTURE.md) defines the domain model, lifecycle, trust boundaries, transactions and decision index for the edition.

## Architecture decisions

1. Organise handlers, validation and messages by feature. Keep rules that multiple slices share in plain C#. A simple read can project directly from storage.
2. Use Sinew to dispatch typed operations, enforce caller kinds and named policies and expose changes for review. Never infer an identity from ticket text. The local demonstration must clearly label simulated identities.
3. Keep the approval and its outgoing command in a local transaction. Use client receipts, inbox entries and provider operation IDs for their distinct retry boundaries.
4. Compare the same typed eligibility decision under JIT and Native AOT. Keep the provider SDK, broker and model outside that comparison. Measure performance independently of model latency.
5. Offer local inference with Ollama after a deterministic baseline. Compare Qwen3 1.7B with smaller and larger candidates on synthetic tickets. Treat output as untrusted.
6. Make selective disclosure optional. Use SdJwt.Net for externally issued contractor training evidence when a directory lookup is insufficient. Verification establishes eligibility only. Keep preview agent delegation in an isolated experiment.

## Editorial contract

Draft each chapter and its acceptance scenario before building the companion feature. The [publication plan](book/PLAN.md) defines the workflow, manuscript states and publication requirements. The [annotated contents](book/CONTENTS.md) explain what each chapter teaches.

Each chapter starts with a decision, diagram and smallest failure. Explain alternatives, dependency direction and who owns each write. Include runnable code, a failure exercise, expected outcomes, operating limits, a versioned source reference and next steps. Distinguish proposals from measured results. Use numbered, labelled diagrams with text explanations. Publish a tagged reference implementation before adapting each chapter for DEV, Medium and LinkedIn.

Use synthetic information and development-only identities. No production certification, vendor endorsement or performance guarantee is implied. Assess security, privacy, accessibility, licence terms and operational costs before distribution or deployment. The repository licence is [Apache 2.0](LICENSE).

## Design references

- [Microsoft web application architecture guide](https://learn.microsoft.com/en-us/dotnet/architecture/modern-web-apps-azure/)
- [Azure event-driven architecture](https://learn.microsoft.com/en-us/azure/architecture/guide/architecture-styles/event-driven)
- [Sinew](https://github.com/thomas-tran/sinew)
- [SD-JWT .NET](https://github.com/openwallet-foundation-labs/sd-jwt-dotnet)
- [Full roadmap](ROADMAP.md)
