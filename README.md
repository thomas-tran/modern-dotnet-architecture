# Architecting Modern .NET Applications

**Vertical Slices, Event-Driven Architecture and AI Agents**

Follow a seven-day development database request through ServiceMind, the reference application for this guide. The first lab lets you run one ticket as an employee, a manager and an assistant acting for the manager. Compare which callers Sinew permits to review the request and what the duration policy decides.

The forty chapters follow the request through feature design, durable delivery, AI assistance, verified evidence, operations and architectural change. The [whole-book editorial review](book/EDITORIAL-REVIEW.md) records the concept, walkthrough and diagram changes. The chapters distinguish executable lessons from the target application and integrations that still require implementation and verification.

## Start here

[Read the publication proposal](book/PROPOSAL.md) · [Browse the 40-chapter edition](book/CONTENTS.md)

- [Read the introduction](book/INTRODUCTION.md) and [Chapter 1](book/chapters/01-the-architecture-behind-a-simple-request.md)

- Read the three exemplary chapters on [vertical slices](book/chapters/06-understanding-vertical-slice-architecture.md), [Clean Architecture and approval](book/chapters/07-combining-vertical-slices-with-clean-architecture.md) and [reliable event-driven processing](book/chapters/14-reliable-messaging-with-the-transactional-outbox.md).
- [Run the onboarding eligibility lab](guide/01-onboarding-eligibility.md)
- [Run the persistent Requests workflow](src/ServiceMind.Requests/README.md)
- [Run the C# mechanism lessons](src/ServiceMind.Lessons/README.md) and [PowerShell verification](scripts/Test-Companion.ps1)
- [Read the publication plan](book/PLAN.md) and [annotated contents](book/CONTENTS.md)
- [Read the book proposal](PLAN.md) and the [ServiceMind reference architecture](book/REFERENCE-ARCHITECTURE.md)
- [Follow the implementation and chapter roadmap](ROADMAP.md)
- [Build the web, PDF and EPUB reader editions](publishing/README.md)

The local companion includes an advisory eligibility lab and a persistent Requests API. The API saves confirmed terms, approval, cancellation and outgoing work in SQLite. The lab uses synthetic identities on loopback. Later chapters develop messaging delivery, local model evaluation, selective disclosure and Azure deployment.

Licensed under [Apache 2.0](LICENSE). ServiceMind is an independent educational reference. Qualify the design for your own workload before production use.
