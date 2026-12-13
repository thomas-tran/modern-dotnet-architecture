# Publication plan

## Title and promise

**Architecting Modern .NET Applications**
*Vertical Slices, Event-Driven Architecture and AI Agents*

ServiceMind is the companion application. An employee asks for a development database for seven days and writes that a manager already approved it. The reader follows the request from an ASP.NET Core feature through Sinew dispatch, a human decision, a broker outage and eventual fulfilment. Later chapters use the same request to examine local AI, selective disclosure, Azure operations and Native AOT.

The book teaches developers to decide where a business rule belongs, which writes must commit together, what a caller can do, and what evidence supports a claim about recovery or performance. Readers should be comfortable with C#, HTTP and basic SQL. Each part introduces its own infrastructure. The opening lab needs the .NET 10 SDK and a browser. Containers, models and cloud resources arrive as the story requires them.

## Reader paths

| Reader | Suggested path |
| --- | --- |
| Application developer | Parts I–III in order. Use the later parts when adding AI, credentials or cloud hosting. |
| Architect or reviewer | Start with ownership, dependency direction and workflow design in chapters 2, 4, 7, 9, 10 and 12. |
| AI or identity practitioner | Read chapters 1, 7 and 8 for the authority model, then Parts IV and V. |
| Platform engineer | Read chapters 10–12 for failure semantics, then Parts VI and VII. |

## Reader outcomes and editorial conventions

| Reader starting point | Decision the reader should be able to make | Where the manuscript tests it |
| --- | --- | --- |
| Developer comfortable with C#, HTTP and SQL | Place a shared catalogue rule and a feature-specific response in the correct owners. | Chapter 5 asks the reader to add repository access as a second resource. |
| Architect reviewing a greenfield design | Draw source dependencies and protect a concurrent write under a changing reviewer assignment. | Chapter 7 asks the reader to transfer the approval guard to purchasing. |
| Engineer adding a consumer | Select the transaction, queue and deduplication scope for an independent subscriber. | Chapter 10 makes one subscriber miss an event after a deliberate inbox-key change. |
| AI or identity specialist | Identify which evidence can support a decision and which actor may commit it. | The reference walkthrough follows stale model output and contractor evidence that expires in flight. |

Use *case* for the durable request, *revision* for reviewable terms, *decision* for the human approval and *operation* for an intended provider effect. Preserve these names and identities across figures, source excerpts and examples. Label proposed ServiceMind behaviour where it first appears. Give a runnable example its prerequisites, command, predicted observation and a way to explain a different result. Captions identify the question the figure answers and the direction of its arrows. Use Australian English in prose and retain exact spellings in code identifiers and quoted responses.

## Book structure

- **Front matter.** Title page, edition, scope and disclaimers, audience and prerequisites, how to read the diagrams, and how to use the companion repository.
- **Eight planned parts.** Each opens with a user-visible problem, explains the previous design assumption that changed, and ends with a verified milestone and review questions.
- **Back matter.** Glossary, bibliography, decision index, version matrix, local setup and cleanup, troubleshooting, and the benchmark reproduction guide.

The [annotated contents](CONTENTS.md) define each chapter's teaching question, diagram and exercise. The [delivery roadmap](../ROADMAP.md) records implementation status. Target roughly 2,500–4,500 words for a substantial concept chapter and 1,500–2,500 for a short lab. Adjust length to the decisions and code the reader needs to understand.

## Edition structure and migration

| Proposed part | Editorial sequence | Material in the present manuscript |
| --- | --- | --- |
| I · Foundations | The architecture behind a simple request · Understanding the forces that shape software architecture · Introducing ServiceMind, our reference application · Choosing an architecture for a greenfield .NET application | Introduction and chapters 1–4 |
| II · Business capabilities | Layered organisation, vertical slices, Clean Architecture, modular boundaries, a Sinew feature, concurrent approval | Chapters 2 and 4–8. Develop the first two exemplary chapters here. |
| III · Events | Commands and facts, versioned contracts, asynchronous communication, transactional outbox, inbox, eventual consistency, compensation | Chapters 9–12, 23 and 29. Develop the third exemplary chapter here. |
| IV · Intelligent applications | Where inference belongs, small local models, structured output, permitted retrieval, event-driven onboarding, governed agent tools | Chapters 13–16, 28 and 30 |
| V · Digital trust | Authority boundaries, selective disclosure, contractor verification, evidence expiry in flight | Chapters 6, 7 and 17–20 |
| VI · Operating the application | Local containers, Azure mapping, infrastructure as code, diagnosis and recovery, production qualification | Chapters 3 and 21–24 |
| VII · Performance | Cost of dispatch, Native AOT, measuring completion, scaling consumers and inference | Chapters 25–32. Move harness instructions and raw data to appendices. |
| VIII · Applying the design | Evolving the monolith, extraction criteria, a second domain, lessons from the two onboarding journeys | New synthesis using the earlier experiments. Transfer exercise follows a purchase approval through delivery. |

The present 32 chapter paths remain the working references. The table describes the proposed edition and allows consolidation after reader trials. Plan for roughly 90,000–120,000 words, with room for short labs. Expand a chapter when a reader needs another example, decision or failure trace. Keep manuscript identifiers stable until cross-references and edition navigation can move together.

## Editorial method

Let a user-visible consequence introduce each decision. First show the simplest credible design and the observation that exposes its limit. Follow the change through a named owner, a transaction or trust boundary, a source excerpt and a test. Include a sequence diagram for each chapter and add the structural, state, topology or deployment view that answers its design question. Give figures numbers, captions and prose equivalents. A reader should be able to follow the figures on a monochrome printed page.

Use short “Inside Sinew” sections where generated dispatch, access declarations or store integration change the implementation. Document alternatives and reconsideration conditions in a decision index. Close each major part with a transfer exercise, worked answer and a companion snapshot. Plan a searchable web edition, print PDF, EPUB, errata and a version matrix. Obtain independent review for messaging, identity and AI chapters before marking the edition publication ready.

## Manuscript before implementation

1. **Draft the book map.** Establish the promise, scope, running scenario, chapter order and prerequisites. Keep the outline open to changes discovered in the examples.
2. **Draft the next chapter.** Write the problem, core concepts, alternatives and consequences. Draw the initial dependency, transaction or state diagram. Include a predicted failure and an observable outcome in plain language. Mark proposed code and predicted results.
3. **Review the design.** Check that every concept earns a place, the exercise tests the stated guarantee, and the owning module is clear. If two business outcomes could both be valid, state the policy the book chooses and what would make a team choose differently.
4. **Implement the chapter slice.** Treat the drafted outcome as an acceptance test. Build the smallest runnable version, including the documented failure path. Record decisions when implementation evidence changes the manuscript.
5. **Verify the chapter.** Run from a clean checkout. Compile included snippets. Save reproducible commands, outputs, environment and source revision. Update diagrams and remove claims the evidence does not support.
6. **Edit and publish.** Review technical accuracy, readability, accessibility and third-party rights. Tag the companion snapshot. The book is the canonical text. Adapt its experiments for DEV, Medium and LinkedIn after verification.

Use four manuscript states in the contents or chapter header: **Outline**, **Draft**, **Verified**, and **Publication ready**. A prototype can inform a chapter. The next implementation starts from a written chapter design and acceptance case. The existing eligibility prototype supplies evidence for the opening lab.

## What a complete chapter contains

| Section | Editorial requirement |
| --- | --- |
| Opening scene | Establish the reader's decision with a concrete ServiceMind incident. Give names and conditions the rest of the chapter can reuse. |
| Concepts and mental model | Define unfamiliar terms before introducing APIs. Explain source-code dependencies, execution order and related concepts separately. |
| Worked design | Compare the simplest viable approach with the proposed design. State ownership, transaction boundaries, dependencies and the conditions that would change the decision. |
| Figure and walkthrough | Use the view that answers the question. Label arrows and boundaries, number the steps, and explain the figure in prose so it stands without colour. |
| Implementation | Explain why the critical code works. Link to a tagged project and provide exact prerequisites, commands, expected outputs and cleanup. |
| Failure exercise | Make one condition fail intentionally. Show what the reader should observe, how to interpret it, and what successful recovery looks like. |
| Limits and alternatives | Identify known gaps, untested environments and dependencies. Link primary sources. Include one question that transfers the pattern to another domain. |

## Figures and evidence

Use context and deployment views for process and trust boundaries, code dependency diagrams for compile-time direction, sequence diagrams for transactions and delivery, and state diagrams for competing outcomes. Give each figure a stable number, caption and text alternative. Store editable sources with the manuscript and validate diagrams on GitHub, at narrow widths and in print before release.

Report whether a result came from a unit test, a live executable, a local container, an emulator or deployed resources. Record SDK, platform, packages and source revision. For benchmarks also record workload, hardware, warm-up and raw results. Native AOT publishing and parity tests establish compatibility in the tested environment. Quantify performance only after running the comparison.

## Publication and scope notices

Publish the manuscript source alongside the reference application. Prepare a linked web edition and a print-ready PDF from one manuscript after editorial review. Use synthetic tickets and credentials, label preview components explicitly, and distinguish an educational cloud sandbox from a validated production design. Azure is the first cloud track. AWS and Google Cloud remain future exercises. Confirm manuscript licensing and attribution before distribution. The code repository carries its existing [Apache 2.0 licence](../LICENSE). Product names and references do not imply vendor endorsement.

## Manuscript status and technical review

All 32 working chapters have drafts. Chapters 5, 7 and 10 are the first substantial editorial revisions. Read them in order for a worked sequence covering feature ownership, the approval rule and its asynchronous consequences. The local eligibility executable supports the first experiment. Chapter 7 runs a standalone C# policy table. Chapter 10 uses SQLite to model rollback and consumer-scoped deduplication. The full ServiceMind storage and broker integration is a subsequent milestone. Read the [reference design](REFERENCE-ARCHITECTURE.md) alongside the [exemplar review guide](EXEMPLAR-REVIEW.md).

1. [Understanding vertical slice architecture](chapters/05-submit-request.md)
2. [Combining vertical slices with Clean Architecture](chapters/07-approval-policy.md)
3. [From a business decision to reliable event-driven processing](chapters/10-approve-during-broker-outage.md)
