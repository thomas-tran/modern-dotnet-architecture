# Architecture views for the book

## Use the view that answers the reader's question

A high-level map belongs before the implementation diagrams. It locates people, ServiceMind and external dependencies. The module view then assigns responsibility. Deployment views later show actual processes, identities and infrastructure. A single drawing should not imply that a module is an independent service.

| View | Reader question | Main teaching location | Authoring approach |
| --- | --- | --- | --- |
| System context | Who uses ServiceMind and what lies outside it? | Chapter 1 | Compact static figure with a prose walkthrough. |
| Logical architecture | Which responsibility owns a decision or an external effect? | Chapter 4 and reference appendix | Archify overview and a static layout sized for the page. |
| Module dependencies | Which source references are permitted? | Chapters 7–8 | Mermaid dependency diagram. |
| Interaction | What happens before and after a particular interruption? | Relevant implementation chapter | Mermaid sequence diagram. |
| State | Which transition is permitted for the current facts? | Chapters 10 and 17 | Mermaid state diagram and transition table. |
| Local deployment | Which processes and dependencies must run on the laptop? | Chapter 28 | Deployment map with explicit process boundaries. |
| Azure deployment | Which managed service, identity and network path implements each responsibility? | Chapter 29 | Archify deployment view with separate trust details where needed. |
| Credential trust | Which assertion does each participant establish? | Chapters 25–27 | Focused trust and verification views. |

## Why combine Archify and Mermaid

Archify provides an editable JSON specification, validated composition and an explorable standalone HTML viewer. It suits maps that readers may inspect from several responsibilities. Its interactive output can be a companion asset.

Mermaid is already part of the reproducible reader-edition build and keeps detailed execution diagrams close to their explanation. Its sequence and state notation remains useful for reviewing ordering and transitions.

Use one authoritative set of names, boundaries and relationships. An interactive and static version of the same view must communicate the same facts. Diagrams should advance the chapter's reasoning instead of adding a second representation of the same detail without a purpose.

Static SVG exports require their own print and EPUB proof. An interactive viewer's containment check does not establish legibility at book width. Export a page-appropriate view with adequate labels and contrast, then inspect it at its actual print size. Avoid relying on hover text, motion or colour to establish an essential fact.

## Current overview

The [ServiceMind onboarding overview](../book/figures/servicemind-overview.html) is a companion prototype of the reference design. Its [JSON specification](../book/figures/servicemind-overview.architecture.json) is the editable source. It shows primary paths. Outcomes return through owned messages, detailed in the chapter sequences.

The overview groups the relay and broker into a delivery responsibility and groups two independent observers for orientation. Those groups do not imply one transaction or one subscriber. Detailed delivery figures separate them. The executable companion covers eligibility and the persistent Requests workflow. The broader map describes the target integration.

The deterministic deliver command passed nine artifact checks with zero composition errors or warnings. Browser checks passed at 1440×900, 1600×1000, 1920×1080 and 2048×1320. Light and dark endpoint screenshots were inspected. The receipt records hashes and scope. The interactive prototype has not replaced the book's print figures.

## Source and maintenance

Keep the specification and accepted HTML together under book/figures. Revalidate and redeliver after a specification change. Preserve the artefact receipt and keep browser evidence under ignored build outputs. Update captions and related prose whenever a responsibility or edge changes.

The publication plan should identify which views change with each part. Add the SD-JWT trust path and Azure hosts in their own views after those concepts have been introduced. The early overview remains small enough to orient a reader.

## Print-legibility pass

The whole-book pass adds six focused visual explanations and removes three repeated early figures. Long horizontal chains and disconnected subgraphs were rearranged for the page. Module and contract views use shorter labels with detail in the accompanying text. Sequence diagrams use narrower actor boxes and gaps while retaining wrapped labels.

The SVG view box can identify figures likely to shrink excessively at A4 text width. Treat that estimate as a triage tool, not a measured typography guarantee. Proof the rendered PDF, including branch labels, edge crossings and captions. Recheck EPUB and narrow-screen layouts after changing renderer settings.

The reference appendix now separates resource-case readiness from plan completion. Its compact overview groups independent observers for space and states that grouping explicitly.

## Node styles and renderer settings

The build appends six shared classes to every flowchart and state diagram: `person`, `store`, `messaging`, `external`, `refused` and `focus`. Assign them with a `class` line at the end of the diagram, for example `class DB store`. The Reading Guide's figure key shows the first five. Each class changes the border as well as the fill, so the distinction survives greyscale print. Draw data stores as cylinders, `DB[(PostgreSQL)]`, to match the key.

Style only nodes that are clearly one of those kinds. A process step that mentions a database is still a step, and a decision tree usually needs only its refused outcome styled. `focus` is reserved for drawing attention to one node that the caption discusses.

Flowchart labels wrap at 150 pixels and sequence actors are 104 pixels wide. These settings keep a six-participant sequence and a three-way fan-out at or above about 9.5 point when scaled to the A4 text width. Every rendered figure has an opaque white backing, so dark e-reader themes do not swallow its lines. Recheck the smallest figures after changing either setting: render the edition, divide the A4 text width by each SVG's view-box width and look again at anything below 9.5 point.

Listings are highlighted at build time with Pygments. Unknown languages, `text` and `mermaid` blocks stay plain. Paragraphs that start with **Companion lab.**, **Alternatives.**, **Recommendation.** or **Worked decision.** are set as callouts, and each chapter's "Run, expect, break" section is boxed up to the end of its Break step.
