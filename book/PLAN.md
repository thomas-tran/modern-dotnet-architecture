# Publication plan

## Scope and authority

**Architecting Modern .NET Applications**

*Vertical Slices, Event-Driven Architecture and AI Agents*

The [revised proposal](PROPOSAL.md) retains eight parts and forty chapter titles and assigns distinct work to chapters that previously repeated each other. The [contents](CONTENTS.md) track manuscript status. Each chapter establishes the reader’s problem, explains unfamiliar concepts before they affect an example, and shows how to follow the outcome.

This plan governs how to deliver those chapters. The [reference architecture](REFERENCE-ARCHITECTURE.md) records the authored ServiceMind design. Its sample rules and selected technologies must be explained as choices with consequences and alternatives.

## Establish the reader’s starting point

The proposal addresses developers and architects. Their prior programming and architectural knowledge has not been specified. Writing proceeds without attributing architectural expertise to the reader. Each chapter teaches the specialist concepts it uses. It also identifies any programming or tooling skill required to execute its examples.

| Reader activity | What the chapter supplies |
| --- | --- |
| Read an architectural explanation | Definitions of terms, purpose, boundaries and a concrete small example |
| Interpret a figure | The question it answers, its notation, arrow meanings, boundaries and a prose walkthrough |
| Read C# | The role of each displayed type and method, the direction of data flow and the reason for framework-specific syntax |
| Run a command | Required tools, working directory, command, expected response and a diagnostic starting point |
| Inspect SQL | The relevant table meanings, statement purpose, parameters, transaction and expected affected rows |
| Evaluate an AI suggestion | Model task, input, output, validation, uncertainty and evaluation criteria |
| Understand a credential | Claim, issuer, holder, verifier, trust decision and minimum information required |
| Interpret a measurement | Workload, measurement interval, environment, result and limits of inference |

Chapters may link to introductory language or tool documentation when a full tutorial is outside their scope. They must state that dependency before an exercise. Avoid silently relying on a reader’s ability to understand a database race, generated registration or encoded token from an unexplained listing.

## Use the same teaching progression

1. **State the subject and purpose.** Define the chapter’s main concept in plain language. Explain the problem that makes it relevant.
2. **Introduce the vocabulary.** Define supporting terms before their first substantial use. Explain related concepts together and distinguish their roles with a small example.
3. **Build a mental model.** Show the participants, inputs, outputs, ownership and boundaries. Explain how to read the diagram before relying on it.
4. **Describe the choices.** Compare credible approaches against the same requirement. Explain why ServiceMind chooses one, what it costs and when to reconsider it.
5. **Walk through the design.** Follow the information and state changes in execution order. Identify the actor and evidence behind each decision.
6. **Explain implementation.** Present code in manageable increments. Explain new APIs, registrations and mappings before moving to the next increment.
7. **Investigate failure.** Change one condition deliberately. Predict the result, observe it and explain what changed and why.
8. **Transfer the learning.** Ask the reader to apply the concept to a second situation. Supply worked reasoning and identify which business policy needs a fresh decision.

The sections can use descriptive headings appropriate to the subject. The teaching progression should remain apparent without making every chapter a copy of the same template.

## Plan the conceptual dependencies across the edition

| Part and chapters | Concepts introduced before application | Reader outcome |
| --- | --- | --- |
| I · Foundations, 1–4 | Application, architecture, operation, state, responsibility, evidence, quality attribute, dependency, HTTP, .NET tools, module and deployment | Follow a simple request, run the local advisory example and understand the initial architecture choice |
| II · Business capabilities, 5–10 | Layers, contracts, slices, cohesion, coupling, domain policy, dependency inversion, module ownership, dispatch, invariants, transactions and concurrency | Explain the organisation of a feature and protect a human decision under competing writes |
| III · Events, 11–17 | Query, command, event, producer, consumer, broker, contract version, synchronous and asynchronous interaction, outbox, inbox, idempotency, eventual consistency, saga and compensation | Follow committed intent through delivery, retries, independent reactions and recovery |
| IV · AI, 18–23 | Inference, model, prompt, structured output, validation, evaluation set, retrieval, tool, agent, delegated authority and revocation | Evaluate an assistant’s proposals and bound its permitted actions |
| V · Digital trust, 24–27 | Authentication, authorisation, claim, signature, issuer, holder, verifier, disclosure, key binding, challenge, audience and evidence validity | Explain how selected external evidence can support an application decision |
| VI · Production, 28–32 | Process, container, configuration, identity, network, managed service, infrastructure as code, telemetry and recovery objectives | Reproduce an environment and diagnose its pending work |
| VII · Performance, 33–36 | Workload, baseline, source generation, JIT, Native AOT, latency distribution, throughput, allocation, warmup and saturation | Make scoped performance claims from reproducible measurements |
| VIII · Application, 37–40 | Migration, compatibility, extraction criteria, ownership changes and transfer of invariants | Reconsider an architecture and adapt the principles to another domain |

When a later subject appears early, give the definition needed at that point and identify where the deeper treatment occurs. For example, Part II needs an event definition before discussing independent subscribers. The full delivery mechanism belongs in Part III.

## Revisit Part I as the foundation

| Chapter | Teaching order | Completion question |
| --- | --- | --- |
| 1 · The architecture behind a simple request | Define architecture and application responsibilities, establish the business terms, introduce the participants, explain the diagrams, then walk through the request | Can the reader explain which evidence supports interpretation, eligibility, approval and fulfilment? |
| 2 · Understanding the forces that shape software architecture | Define functional requirements and quality attributes, introduce coupling and cohesion, then use concrete interruption and access scenarios | Can the reader turn an adjective such as reliable into a situation and an observable result? |
| 3 · Introducing ServiceMind, our reference application | Explain what runs today, define SDK, host, endpoint, query, dispatcher, HTTP response and synthetic caller, then execute the lab | Can the reader explain the two denials and the unfavourable business result without confusing them with approval? |
| 4 · Choosing an architecture for a greenfield .NET application | Define the architectural choices and units, compare them against known example requirements, then explain the selected design and reconsideration conditions | Can the reader distinguish code organisation, ownership and deployment? |

The full workflow figures describe the target design. The executable eligibility feature supplies a smaller advisory query. State that relationship when each is introduced so the reader does not expect the lab to save or provision a case.

## Establish a reviewable chapter standard

A substantive chapter needs its main definition, supporting vocabulary, problem context, alternatives, design reasoning, diagrams, implementation explanation, numbered walkthrough, expected observations, failure analysis, limits, exercises, worked reasoning and primary references.

Use the proposal’s suggested word ranges as planning guidance. If a chapter is short because a concept is missing, add the explanation. If it repeats an earlier explanation, replace the repetition with a recap and an exact chapter reference.

Use the proposal’s recurring callouts where they add information. “Inside Sinew” explains a framework mechanism after the reader understands the application responsibility. “Common mistake” explains a specific failure and correction. “Try it yourself” provides an executable or reasoned activity with an expected outcome.

## Treat figures as explanations

Introduce context, component, dependency, sequence, state, data, topology, trust and deployment views when their questions arise. Each figure has a unique number, descriptive caption and adjacent prose that communicates its meaning without colour.

Before a first sequence diagram, explain that participants occupy columns and messages are read from top to bottom. Before a dependency view, state whether arrows represent code references or runtime calls. Identify the meaning of a state transition before introducing competing transitions.

A rendered figure passes a syntax and rendering check. Publication review also needs to assess whether labels, boundaries and surrounding explanation are understandable in the web and print layouts.

## Distinguish chapter and example status

| Status | Meaning |
| --- | --- |
| Outline | The chapter’s agreed place, subject and teaching work are identified. |
| Draft | Text exists and is ready for editorial or technical review. |
| Verified example | A specific listing, command or scenario passed in its recorded environment. This evidence attaches to that example. |
| Publication ready | The chapter has passed concept, readability, technical, figure, reference and publication review with identified issues resolved. |

A compiled listing can support a draft chapter. A successful HTTP query supports the tested operation. Record the exact scope and avoid promoting an entire chapter or phase from an isolated test result.

## Evidence and implementation

Draft the next design and its expected results before implementing its companion feature. Verify code against the pinned snapshot, exercise the normal entry path, preserve a failure case and record the environment. Update the manuscript when implementation changes the chosen design.

The existing application and lessons have local evidence for the advisory HTTP query, the plain C# approval table, SQLite conditional writes and a simplified outbox/inbox model. PostgreSQL races, real broker recovery, credential verification, model evaluation and cloud operations require their respective integration milestones.

## Open edition choices

Final readership and programming depth, edition package versions, model selection and hardware, cloud resource sizing, performance targets, manuscript rights and release schedule remain unresolved. The author should record recommendations and their reasons when these choices become relevant. No fabricated schedule, benchmark figure or implied user preference fills those gaps.

The review edition builds as offline HTML, tagged PDF and reflowable EPUB. Check navigation, accessible descriptions, figure size and code wrapping for each release. The build and review commands are in the [publication guide](../publishing/README.md). Publication examples and disclaimers must describe their actual tested scope. [Delivery status and next work](../ROADMAP.md)

## Current manuscript coverage

All forty chapters in the proposal now have draft text. The contents link the complete reading sequence. The new parts define their terminology, distinguish target integrations from executable lessons and use the same employee and contractor journeys. Further editorial depth, independent review, full companion implementation and final publication remain in the roadmap. The whole-book revision contains approximately 90,000 whitespace-delimited words across the forty chapters, including code and diagrams, within the proposal's planning range. The [editorial review](EDITORIAL-REVIEW.md) records the chapter-level revisions and remaining gates. Coverage and word count alone do not establish publication readiness.
