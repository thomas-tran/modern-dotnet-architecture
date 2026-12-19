# Architecting Modern .NET Applications

**Vertical Slices, Event-Driven Architecture and AI Agents**

The companion targets .NET 10 and Sinew 1.0.0, including the matching PostgreSQL, RabbitMQ and Azure Service Bus adapters.

Follow a seven-day development database request through ServiceMind, the reference application for this guide. The first lab lets you run one ticket as an employee, a manager and an assistant acting for the manager. Compare which callers Sinew permits to review the request and what the duration policy decides.

The forty chapters follow the request through feature design, durable delivery, AI assistance, verified evidence, operations and architectural change. The companion includes a full browser onboarding demo, an advisory eligibility lab, and a small persistent Requests API. The demo tracks five required tasks, approval, training evidence, and recovery against a simulated provider. The local hosts use synthetic identities.

## Read and run

- [Run the React employee portal and analyst workspace](guide/07-workspace.md).

- [Run the full onboarding demo](guide/02-servicemind-demo.md) with .NET 10 or Docker.
- [Request and deliver a headset](guide/03-headset-request.md) in the same companion app.
- [Triage a VPN incident and check payroll status](guide/04-service-desk.md) in the service desk lab.
- [Search, cite and withdraw a knowledge article](guide/05-knowledge-copilot.md), then review an analyst draft.
- [Follow queue permissions and rehearse PostgreSQL recovery](guide/06-queue-permissions-and-recovery.md).
- [Investigate recurring problems, maintain the CMDB and govern service changes](guide/08-problem-change-cmdb.md).
- [Coordinate a major incident and verify an approved recovery workflow](guide/09-major-incident-recovery.md).
- [Explore enterprise analytics, SLA policy management and predictive recovery risk](guide/10-analytics-sla.md).
- [Publish business calendars, ingest monitoring alerts and verify managed remediation](guide/11-business-calendar-integrations-remediation.md).
- [Coordinate enterprise inventory, reconcile discovery and inspect paging delivery](guide/12-inventory-discovery-paging.md).
- [Evaluate AI automation recipes and inspect enterprise integration qualification](guide/13-governed-ai-automation-and-qualification.md).
- [Qualify the Azure pilot, live identity, provider and recovery evidence](guide/14-live-pilot-qualification.md).
- [Verify the staff and contractor workflows locally](docs/servicemind/LOCAL-PRODUCTION-VERIFICATION.md) using PostgreSQL, RabbitMQ and provider fixtures.

- [Introduction](book/INTRODUCTION.md) · [Contents](book/CONTENTS.md) · [Reference architecture](book/REFERENCE-ARCHITECTURE.md)
- [Onboarding eligibility lab](guide/01-onboarding-eligibility.md) · [Persistent Requests API](src/ServiceMind.Requests/README.md)
- [C# mechanism lessons](src/ServiceMind.Lessons/README.md) · [Companion verification](scripts/Test-Companion.ps1)
- [Build the HTML, PDF and EPUB editions](publishing/README.md)

## Project direction

[ServiceMind application design](docs/servicemind/APPLICATION-DESIGN.md) · [Application implementation plan](docs/servicemind/IMPLEMENTATION-PLAN.md) · [Production implementation plan](docs/servicemind/PRODUCTION-PLAN.md) · [Roadmap](ROADMAP.md)

[Publication proposal](book/PROPOSAL.md) · [Publication plan](book/PLAN.md)

Licensed under [Apache 2.0](LICENSE). ServiceMind is an independent educational reference. Qualify the design for your own workload before production use.
