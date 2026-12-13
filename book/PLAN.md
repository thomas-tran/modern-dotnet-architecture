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
| Architect or reviewer | Start with ownership, dependency direction and workflow design in chapters 3, 4, 7, 9, 10 and 12. |
| AI or identity practitioner | Read chapters 1, 7 and 8 for the authority model, then Parts IV and V. |
| Platform engineer | Read chapters 10–12 for failure semantics, then Parts VI and VII. |

## Book structure

- **Front matter.** Title page, edition, scope and disclaimers, audience and prerequisites, how to read the diagrams, and how to use the companion repository.
- **Seven parts.** Each opens with a user-visible problem, explains the previous design assumption that changed, and ends with a verified milestone and review questions.
- **Back matter.** Glossary, bibliography, decision index, version matrix, local setup and cleanup, troubleshooting, and the benchmark reproduction guide.

The [annotated contents](CONTENTS.md) define each chapter's teaching question, diagram and exercise. The [delivery roadmap](../ROADMAP.md) records implementation status. Target roughly 2,500–4,500 words for a substantial concept chapter and 1,500–2,500 for a short lab. Adjust length to the decisions and code the reader needs to understand.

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

## Manuscript status

The introduction and all 32 chapters are available as first drafts. The existing lab supports chapters 1, 2 and 26. Proposed exercises in the remaining chapters define implementation and verification work. Technical and publication review are still pending.

## First manuscript delivery

1. Use the [eligibility lab](../guide/01-onboarding-eligibility.md) as the verified exercise for chapter 2. The first draft connects the running story to the implemented scope.
2. Review the [chapter 8 draft](chapters/08-approval-revisions.md) before implementing the request lifecycle. Its revision and race tests define the acceptance criteria.
3. Review the [chapter 10 draft](chapters/10-approve-during-broker-outage.md) before adding the relay. The test is approval during a broker outage followed by recovery without another approval.
