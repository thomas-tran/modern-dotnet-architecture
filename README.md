# Architecting Modern .NET Applications

**Vertical Slices, Event-Driven Architecture and AI Agents**

The companion targets .NET 10 and Sinew 1.0.0, including the matching PostgreSQL, RabbitMQ and Azure Service Bus adapters.

Follow a seven-day development database request through ServiceMind, the reference application for this guide. The first lab lets you run one ticket as an employee, a manager and an assistant acting for the manager. Compare which callers Sinew permits to review the request and what the duration policy decides.

The thirty-eight chapters follow the request through feature design, durable delivery, AI assistance, verified evidence, operations and architectural change. The companion includes a full browser onboarding demo, an advisory eligibility lab, and a small persistent Requests API. The demo composes two modules, Requests and Fulfilment, each with its own data and versioned message contracts. It tracks five required tasks, approval, training evidence, and recovery against a simulated provider. The local hosts use synthetic identities.

## Read and run

- [Run the full onboarding demo](guide/02-servicemind-demo.md) with .NET 10 or Docker, in the browser lab or the React workspace.
- [Verify the staff and contractor workflows locally](docs/servicemind/LOCAL-PRODUCTION-VERIFICATION.md) using PostgreSQL, RabbitMQ and provider fixtures.
- Explore the optional [service desk sample](samples/ServiceMind.ServiceDesk/README.md), a separate solution with incidents, equipment, knowledge, problem and change management, major incidents, analytics, inventory, paging, governed automation and the Azure pilot.

- [Introduction](book/INTRODUCTION.md) · [Contents](book/CONTENTS.md) · [Reference architecture](book/REFERENCE-ARCHITECTURE.md)
- [Onboarding eligibility lab](guide/01-onboarding-eligibility.md) · [Persistent Requests API](src/Hosts/ServiceMind.Requests.Api/README.md)
- [C# mechanism lessons](src/ServiceMind.Lessons/README.md) · [Companion verification](scripts/Test-Companion.ps1)
- [Build the HTML, PDF and EPUB editions](publishing/README.md)

## Project direction

[ServiceMind application design](docs/servicemind/APPLICATION-DESIGN.md) · [Application implementation plan](docs/servicemind/IMPLEMENTATION-PLAN.md) · [Production implementation plan](docs/servicemind/PRODUCTION-PLAN.md) · [Roadmap](ROADMAP.md)

[Publication proposal](book/PROPOSAL.md) · [Publication plan](book/PLAN.md)

Licensed under [Apache 2.0](LICENSE). ServiceMind is an independent educational reference. Qualify the design for your own workload before production use.
