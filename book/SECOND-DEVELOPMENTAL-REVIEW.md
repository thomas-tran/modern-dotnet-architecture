# Second developmental review

Reviewed on 14 December 2026 against the current manuscript and companion source.

## Editorial judgement

The manuscript has broad technical coverage and a coherent architectural direction. Its next revision should address the distance between explanation and construction. Removing repetition will improve pace. Connecting the implementations will determine whether a reader can apply the architecture.

The previous [chapter journey review](CHAPTER-JOURNEY-REVIEW.md) remains relevant. This review adds a narrower assessment of what the chapters actually deliver and how to revise them. No chapter prose or reader editions were changed during this review.

## The book's promise needs a practical centre

The existing application source contains the eligibility host. Other executable lessons isolate policy, transaction, validation, disclosure and accounting properties. Those lessons are valuable. They do not yet form an application in which a reader can submit a request, approve its revision and recover its allocation after an interruption.

Make one local transaction-to-resource journey the practical centre of the edition. It can use synthetic identities and a provider simulator. It should include a saved case, an accepted revision, one approval, retained outgoing work, a consumer job and an identifiable provider result. Show how the same records change as each chapter adds a capability.

This recommendation is a proposed implementation milestone. It is not a claim that the complete workflow is already present.

Keep isolated Python and SQLite exercises when they reveal a mechanism especially clearly. Follow each with the mapping to the .NET application. Explain which fields, constraints, transactions and tests correspond. A change in implementation language should help readers understand a specific idea and return them to the application they are constructing.

## Priority findings

| Priority | Manuscript evidence | Recommended revision | What would establish improvement |
| --- | --- | --- | --- |
| Essential | Chapters 6–10 discuss durable operations, but the running application remains an advisory query. | Add one persistent submission and approval path. Show where the policy ends and the storage transaction begins. | A reader creates R42, edits its terms and observes a rejected stale approval through the application. |
| Essential | Chapter 22 has a five-task dictionary exercise and a design walkthrough. It provides no running model-to-tool loop or durable coordinator. | Build a bounded agent interaction that proposes tasks, requests missing information and reads progress. Link accepted tasks to the earlier workflow. | A recorded exchange leads to validated terms, a distinct human approval and observable task outcomes. Direct tool calls establish the access restrictions. |
| Essential | Chapter 26's executable lesson begins after cryptographic verification. Chapters 25–26 do not provide a working integration with the proposed .NET library. | Add a pinned issuer, holder and verifier example with synthetic keys and selected disclosures. Keep the transactional receipt lesson as the application acceptance step. | A valid presentation works. Changes to a disclosure, presenter association or challenge fail at the expected boundary. Inspect the received values to establish that the score was withheld. |
| Essential | Chapter 30 contains a placeholder what-if command. There is no companion infrastructure directory. | Supply one explained Bicep deployment and one pipeline path for the architecture selected in Chapter 29. Introduce their parameters and role assignments before execution. | An adopter can provision the stated sandbox from the supplied files and run the documented functional and denied-access checks. State the environment actually verified. |
| Essential | Chapter 19 delegates model selection to the reader. Chapters 18–20 describe evaluation but contain no completed comparison. | Publish one modest local evaluation with model artifact, prompt, rubric, held-out synthetic data, machine and results. Supply saved responses so the argument remains accessible without model execution. | The reader can compare the parser and candidate on the same tickets, including errors and clarification cost, then understand the adoption decision. |
| Important | Chapter 33 specifies a dispatch benchmark and twice describes the steps to conduct and interpret it. | Run one equivalent-work benchmark or develop one complete hypothetical result explicitly labelled as illustrative. Explain how the result changes a decision. | The reader can explain setup, included checks, uncertainty and whether the measured difference matters. |
| Important | Chapters 29–32 have fewer concrete implementation artefacts than their operating guidance suggests. | Carry one deployment revision and one incident through mapping, release, diagnosis and restore. | The same image, schema, operation and permission records appear in the incident and recovery explanations. |

## Concepts should be revisited at increasing depth

Eliminating all repeated terms would damage comprehension. Readers need short reminders when an established idea gains a new consequence.

For example, introduce approval in Chapter 1 as agreement to particular terms. In Chapter 7, express the business policy. In Chapter 10, make the agreement hold under competing writes. In Chapter 24, examine how each entry path establishes the reviewer. Each return needs a new question and a different observable outcome.

Give each full definition, implementation listing and original experiment one primary home. Elsewhere, recall the exact result needed and continue. This keeps the reader oriented without another explanation of the whole mechanism.

Apply the same rule to failure scenarios. Losing a response is useful repeatedly when the uncertain boundary changes. A lost browser response asks whether the decision committed. A lost consumer acknowledgement asks whether its effect committed. A lost provider reply asks whether the external resource exists. State that progression explicitly.

## Strengthen explanation within the chapter

Several passages tell readers what a future implementation must satisfy. A publication needs to take them through the reasoning that establishes those requirements.

Use one small worked history before the general rule. In a contract chapter, show the old payload, the changed payload and the old reader's interpretation. In an authorisation chapter, show the trusted actor facts, the resource relationship and the resulting decision. In a recovery chapter, present the records the operator has before explaining the diagnosis.

Follow significant listings with two explanations. First trace the successful input through the code. Then change the smallest possible condition that exposes why the chosen mechanism matters. Let the reader predict the second outcome before showing it.

Distinguish an open design choice from an unfinished example. A provider's actual reconciliation capability can change the architecture. That uncertainty belongs in the explanation. A deployment instruction that requires an absent template is unfinished practical material and should be completed.

## Give diagrams more explanatory work

Figures such as 30.2 and 33.2 show an operator or author conducting a programme of work. They summarise procedures already available in the numbered steps. Prioritise diagrams that reveal relationships or ordering the reader would otherwise struggle to see.

For Chapter 30, show old and new application versions sharing an expanded schema, then mark the point at which removing a field makes rollback incompatible. For Chapter 33, show the timed region around both comparison paths, including which setup and checks occur outside it. The resulting figures help readers detect a mistake.

Use a small set of diagram conventions throughout. Distinguish a source dependency from a runtime call and a durable message. Mark transaction boundaries where atomicity matters. Give an interruption a precise position between two operations. Explain what a changed arrow or a moved interruption would do.

Keep an architecture overview at each major change to the system. Highlight the capability added in that part and explain the existing parts only as needed to locate it.

## Make chapter results concrete

A useful result is something a reader can inspect or defend.

| Chapters | Result to carry forward |
| --- | --- |
| 1–4 | A request history, observable requirements and a starting deployment decision. |
| 5–10 | Feature contracts, module ownership, a running dispatch path and a persistent revision-aware approval. |
| 11–17 | A compatible message, durable outgoing work, a duplicate-safe local effect and a recoverable external operation. |
| 18–23 | An evaluation, a validated proposal, an authorised source explanation and a bounded working agent. |
| 24–27 | A defined identity boundary, a verified presentation and a time-bounded accepted evidence record. |
| 28–32 | A reproducible environment, explained deployment files and an incident resolved from retained records. |
| 33–36 | Equivalent-work measurements, qualified runtime builds and a capacity decision supported by observations. |
| 37–40 | A migration decision, an extraction plan preserving outstanding work and a reasoned response to a new domain. |

Retain the eight parts as a sound organisation. Treat forty chapters as the current structure while revising. If a chapter cannot produce a distinct result after consolidation, propose a merge based on that evidence. Preserving a chapter count is weaker justification than giving the chapter a necessary job.

## Balance rigour with readability

Set a clear audience expectation. Recommend readers who can read basic C# and HTTP requests, while teaching the architectural concepts from their first use. Put optional SDK, shell and syntax help next to the first lab or in a short reference section. Explain the business difficulty before introducing several terms.

Let the cases supply interest without forcing a new character interaction into every section. A revealing query result, conflicting records or a misleading benchmark can open a chapter effectively. Give readers an opportunity to solve the problem.

State the scope of an executable lesson once before the exercise, then explain its practical consequence. Consolidate repeated statements about what is unverified. Preserve qualifications wherever they prevent an actual misunderstanding.

Rework the proposal and publication plan together. The plan still contains an unresolved audience definition and a general chapter checklist. Replace those with the proposed audience, the concrete results above and the chapter-specific work in the earlier review. Keep editorial management outside the reader edition.

## Recommended revision sequence

First repair the canonical histories and the repeated eligibility and concurrency explanations identified in the earlier review. Then complete the local approval-to-resource application and revise Chapters 10 and 13–17 around it.

Next complete one connected AI exercise, one actual .NET selective-disclosure integration and the Azure deployment files. Revise the surrounding chapters against those results. Expand the explanations where readers need mechanism and interpretation. Remove duplicated instructions and repeated future requirements.

Finish with a fresh reader exercise. Ask a developer unfamiliar with the repository to follow a changed request through approval, interrupted delivery and recovery, explaining why each record exists. Ask a second reader to challenge one alternative choice. Fix what they cannot explain before doing the final copy edit and format verification.

The publication claim should follow this work. Current format and example checks establish useful properties of particular artefacts. They do not establish that readers can construct or adapt the complete reference architecture.
