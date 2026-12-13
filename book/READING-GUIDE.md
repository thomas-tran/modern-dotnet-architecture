# Reading the reference architecture

This book develops one architectural argument through forty chapters in the [proposal's exact order](CONTENTS.md). The central journey separates interpreting a request, establishing eligible terms, accepting a human decision and obtaining a resource. Read each new mechanism as a response to a problem in that journey.

## Understand the evidence behind an example

The manuscript uses three kinds of walkthrough.

| Kind | What the reader can establish | Current examples |
| --- | --- | --- |
| Executable application | Behaviour through the actual application's public entry point under the stated configuration | The Sinew eligibility query, synthetic caller denials and tested Windows x64 JIT/AOT response parity |
| Executable teaching model | The specific rule or transaction relationship implemented by a self-contained listing | C# reviewer policy and Python lessons for concurrency, messaging, contracts, AI validation, task accounting, disclosure digests and backlog arithmetic |
| Design acceptance walkthrough | Required records, transitions and observations for an integration still to be built or qualified | Complete durable ServiceMind workflow, live model evaluation, SD-JWT verification, Azure deployment and workload measurements |

The teaching models are intentionally smaller than the reference application. SQLite transaction results do not qualify PostgreSQL isolation or Sinew's adapter. A disclosure digest calculation does not verify a signed credential. A task-counting model does not provision an onboarding plan.

A design walkthrough can still be completed as a review exercise. Follow its inputs, guards and records, predict each result, then compare the reasoning with the worked answer. Treat the listed observations as requirements for later implementation. Do not report them as an executed integration result.

The [exemplar guide](EXEMPLAR-REVIEW.md) gives the existing verification commands. The [roadmap](../ROADMAP.md) tracks implementation and qualification separately from manuscript coverage.

## Read each diagram according to its view

A figure number identifies its chapter and position. Figure 14.2 is the second figure in Chapter 14. Captions state the scenario or relationship. Meaning comes from labels and adjacent explanation, without requiring colour.

| View | Read it as | Avoid inferring |
| --- | --- | --- |
| Context | People and external systems exchanging information with ServiceMind | Every box is a separate deployable service. |
| Source dependency | One component's source refers to another contract or policy | Every arrow is a runtime network call. |
| Runtime collaboration | Named owners exchange intent or established facts | A call or publication necessarily commits both owners' data. |
| Sequence | Participants occupy columns, interactions run from top to bottom | All possible executions follow this one order. |
| State | A labelled input permits a transition from one recorded state to another | A transition erases external effects or historical decisions. |
| Data | Records and identities have the relationships shown | Every relationship is one database transaction. |
| Topology or deployment | Processes and managed resources host the named responsibilities | A logical module must have its own host. |

Sequence figures normally use solid arrows for an invocation and dashed arrows for a response. Some workflow figures use dashed arrows to show deferred communication, as their captions explain. An arrow style alone never establishes persistence, delivery guarantees or a network boundary. The text and commit labels establish those properties.

A self-directed sequence arrow represents local work. A note marks a condition such as a paused subscriber or lost response. Read a failure note at that point in the sequence, then list what has already committed.

When a figure omits the relay or broker to focus on business ownership, its caption identifies the simplified view. Use Chapter 14 for the expanded approval-to-delivery path. These are different views of the same responsibility chain.

## Keep the recurring identities distinct

The abbreviated identities are fictional labels for explanation. A real implementation needs identifiers with its documented uniqueness scope.

| Label | Meaning | What repeating it means |
| --- | --- | --- |
| R42 | The continuing case | Return to the same case. |
| Input version 1 or 2 | Saved source text and context | Identify the same input for analysis. |
| Review revision 2 | Complete accepted terms | Identify exactly what the reviewer saw. |
| D4 | One accepted human decision | Refer to that historical decision. |
| M9 | The outgoing directed allocation instruction | Redeliver the same communication. |
| E9 | The published approval fact | Redeliver the same fact to a subscriber. |
| O7 | One intended provider allocation | Retry or reconcile the original effect. |
| Ref7 | The provider's resource reference | Identify the actual created resource. |
| K7 | The targeted release intention | Retry or reconcile cleanup of Ref7. |
| O8 | A replacement allocation intention | Perform separately authorised new work. |

Each identity belongs to its tenant and environment. Notifications and Timeline retain separate inbox scopes for E9. Two replicas of Notifications share one logical consumer scope.

Input version and review revision are deliberately different. Several interpretations or edits can precede a complete reviewable revision. A model result refers to its trusted source input. An approval refers to the accepted terms.

## Follow the prerequisites locally

Reading the architectural explanation requires no cloud subscription or local model. Chapter 3 introduces the tools for the current application. The code listings explain their purpose and state whether they are runnable.

The C# examples require the documented .NET SDK. The Python teaching models use the standard library. Chapter 28's Compose recipe requires Docker with Compose support and starts infrastructure dependencies only. Chapter 19 requires a separately installed local runner and selected model artifact. Neither is needed for the deterministic baseline.

The Azure chapters specify a target environment and qualification path. They do not supply a complete deployable application or establish real-service results. An adopting team must choose its subscription, region, sizing, identities and operating objectives.

## Use the book in a design review

For one operation, identify its caller, input, authority, accepted terms, committed records, next obligation and uncertain external effects. Then interrupt the workflow at one boundary and explain who recovers it.

If a term is unfamiliar, use the [glossary](GLOSSARY.md) and the linked chapter. The glossary supports in-context definitions. It does not replace the chapter's explanation before an implementation.

A review succeeds when another developer can predict the records and user-visible state after the interruption. A diagram that looks plausible without answering those questions needs further work.
