# Architecting Modern .NET Applications

**Vertical Slices, Event-Driven Architecture and AI Agents**

ServiceMind is the reference application for the book. The edition follows the eight parts and forty chapter titles in the supplied editorial proposal. The [proposal](book/PROPOSAL.md) records that structure, the [contents](book/CONTENTS.md) track manuscript status, and the [publication plan](book/PLAN.md) defines how the chapters will teach it.

## Requirements established in the conversation

| Requirement | Where it guides the work |
| --- | --- |
| Follow the supplied proposal exactly | Preserve the part names, chapter titles, numbering and order in the contents. |
| Explain concepts and context before examples | Define each new term before using it to explain a design, diagram, API or exercise. |
| Write detailed book chapters with diagrams and walkthroughs | Explain why the design exists, how it executes, how it fails and how to interpret the result. |
| Combine vertical slices, event-driven architecture, AI, Sinew and SD-JWT | Introduce each subject through its meaning and role, then apply it to the continuing ServiceMind journey. |
| Begin locally and focus on Azure for the cloud track | Make local prerequisites explicit. Explain the cloud mapping after the local workflow. |
| Consider small local open-source models | Evaluate candidates against the use case. Name exact model and runtime versions when an experiment selects them. |
| Demonstrate advanced Sinew behaviour and Native AOT | Explain the framework mechanism and verify its behaviour through the documented operation. |
| Write the design before implementing the next feature | Draft the concepts, decision, walkthrough and expected result before building the corresponding companion slice. |
| Use publication references such as the Microsoft architecture books and eShopOnWeb | Aim for connected explanations, multiple architectural views, inspectable code and clear scope. |
| Follow repository conventions | Use feature, docs, bug or chore branch prefixes. Respect the requested attribution restrictions. |

## Teaching sequence

Each chapter answers a reader who is encountering its subject for the first time. It establishes a problem, defines the relevant concepts, explains their relationships, compares credible choices, applies a choice to ServiceMind and follows execution step by step. Every exercise includes prerequisites, commands or actions, expected observations and an explanation of what those observations establish.

A previous chapter may supply a prerequisite only when its definition is identified. Standalone readers receive a short recap and a link. Prior knowledge of architecture patterns, messaging, AI, credentials, cloud deployment and performance measurement is taught through the relevant parts. Programming and tool knowledge needed for a particular exercise is stated at that exercise.

## The example design and its decisions

The current ServiceMind design uses a modular monolith, feature slices and local transaction boundaries. It proposes PostgreSQL and RabbitMQ for the durable milestone, a provider simulator for reproducible failures and optional local inference. These are authored design choices to explain and evaluate through the book. Each decision needs alternatives, consequences and a condition for reconsideration. [Reference architecture](book/REFERENCE-ARCHITECTURE.md)

The names Maya, Priya, Alex, Sarah, Daniel and Oliver are the proposal’s recurring fictional participants. The development database request introduces the workflow. The AI onboarding plan expands it to several tasks. Business rules such as the seven-day limit and renewed review after evidence expiry belong to the example and need explicit explanation.

The existing executable targets .NET 10 with Sinew 1.0.0-rc.2. These describe the current companion snapshot. Final edition versions will be recorded after compatibility verification.

## Decisions still to resolve

The readers' prior programming depth, release version matrix, selected local model, minimum model hardware, cloud deployment configuration, measured service objectives, publication schedule and manuscript rights remain to be established. The plan supplies no invented values for them.

The proposed word ranges guide depth. Editorial review must judge whether a reader can understand and apply the subject. A chapter’s length, rendered diagrams or passing example tests alone cannot establish publication readiness.

The [roadmap](ROADMAP.md) identifies what exists, what has executable evidence and what still requires writing, implementation or review.
