# Diagram and example conventions

## Read a figure

A figure number identifies its chapter and position. Figure 12.2 is the second figure in Chapter 12. Read the caption first to see which question the figure answers.

| View | How to read it |
| --- | --- |
| Context | Follow the information exchanged between people, the application and outside systems. |
| Code references | Follow references from one piece of code to another. |
| Runtime collaboration | Follow the requests and facts that participants exchange while the system runs. |
| Sequence | Read top to bottom. Each column represents a participant. An arrow back to the same column describes local work. A note marks a condition such as an interruption. |
| State | Read the label on each arrow as the condition or input that moves a record to the next state. |
| Data | Follow the relationships between saved records and their identifiers. |
| Deployment | Look for the processes and infrastructure that run the work. Several application responsibilities can share one host. |

Arrow meanings depend on the named view. A source-dependency arrow means one type references another; it does not show execution order. Sequence labels identify requests, replies and deferred deliveries. A dashed line alone does not establish that work is durable. Look for the stated commit and transport boundaries.

Flowcharts use five node styles so the kind of participant shows before you read the label. A plain box is an application responsibility, such as the Requests module. Each other style changes the border as well as the colour, so the difference survives greyscale printing.

```mermaid
flowchart TB
    accTitle: Figure key
    accDescr: A person or role sends work to an application responsibility, drawn as a plain box. That responsibility saves records in a data store, drawn as a green cylinder, and hands work to a message channel, drawn as a violet box. The channel reaches an outside system, drawn as a grey box with a dashed border. A refused path, drawn as a red box with a dotted border, shows work the design stops.
    Person[Person or role]:::person --> Module[Application responsibility]
    Module --> Store[(Saved data)]:::store
    Module --> Channel[Queue, topic or relay]:::messaging
    Channel --> Outside[Outside system]:::external
    Module --> Refused[Refused or stopped work]:::refused
```

*Figure key. The node styles used in flowcharts. Sequence and state diagrams keep the notation described in the table above.*

When a sequence skips transport details to show who does the work, use [Chapter 12](chapters/12-reliable-messaging-with-the-transactional-outbox.md) to follow an approval from storage through delivery.

## Read a walkthrough

A runnable lesson gives a source home, tools, command and expected observation. Examples use C#/.NET 10 and PowerShell 7. Classes in ServiceMind.Lessons are already present in the companion project; run its named command from the repository root. Standalone C# lessons explicitly ask you to save a file in a separate directory. Save only the listing's code, without its Markdown fence lines. Run terminal commands from the stated directory. A file created for the next chapter is an input to keep, not a temporary result to reset.

A design walkthrough instead follows stated records and decisions. It can specify the integration you would build without providing an endpoint you can call today. When a step asks you to inspect a target database or provider, use the supplied scenario records until that adapter exists.

In sequence frames, alt and else name alternatives. Follow the branch for the stated condition. In a flowchart, a diamond asks a question and its labelled arrows select the next action. A cylinder represents stored data. Groups show the boundary named on their border; they do not automatically mean another process.

The first data model in Chapter 9 explains cardinality marks. The state diagram there explains allowed transitions. Neither representation is a list of calls to execute in order.

## Meet the cast

| Person | Role in the story |
| --- | --- |
| Maya | An employee who asks for a development database and, later, the rest of her Inventory onboarding. |
| Priya | Maya's manager. She reviews the terms and records the decision. |
| Alex | Helps teams obtain development resources and follows the work after approval. |
| Oliver | Supports the service when something goes wrong and investigates stalled work. |
| Sarah | The security architect. She asks who may do what, and on whose behalf. |
| Daniel | An external contractor who proves he completed a training course. |

## Follow the main history

The short labels name records in the examples. They are not steps to run or production identifier formats. Read the table top to bottom. The first six rows are the main history; the later rows are branches and further cases the chapters return to.

| What happens | Label | First used |
| --- | --- | --- |
| Maya asks for a development database for seven days. ServiceMind keeps her request as a case. | R42 | [5](chapters/05-understanding-vertical-slice-architecture.md) |
| Maya corrects the duration to three days, and Priya approves that review revision 2. Her approval is a decision. | D4 | [7](chapters/07-designing-a-modular-monolith.md) |
| Saving D4 also saves an instruction for Fulfilment to allocate the database. | M9 | [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Saving D4 also saves the fact that Priya approved, for any module that needs it. | E9 | [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Fulfilment starts the allocation and keeps the same identity for every retry. | O7 | [7](chapters/07-designing-a-modular-monolith.md) |
| The provider creates the database and returns its own reference. | Ref7 | [7](chapters/07-designing-a-modular-monolith.md) |
| A repeated or changed instruction arrives for the same allocation. | M10, M11 | [13](chapters/13-idempotency-inboxes-and-duplicate-delivery.md) |
| Maya cancels after the provider created Ref7, so Fulfilment owes one release. | K7 | [15](chapters/15-sagas-compensation-and-long-running-processes.md) |
| Maya is later approved for a separate replacement database. | O8 | [13](chapters/13-idempotency-inboxes-and-duplicate-delivery.md) |
| Maya's full onboarding becomes a plan that can reuse R42's database. | P12 | [20](chapters/20-building-an-event-driven-ai-onboarding-agent.md) |
| Daniel's database request is a separate case inside his own plan. | R84, P84 | [21](chapters/21-designing-identity-and-authorisation-boundaries.md) |
| Daniel's verified training produces an evidence receipt. | EV84 | [24](chapters/24-integrating-verifiable-evidence-into-business-workflows.md) |
| Daniel's allocation, its provider reference and his later replacement. | O84, Ref84, O85 | [24](chapters/24-integrating-verifiable-evidence-into-business-workflows.md) |

Three version numbers recur alongside the labels. The **input version** identifies which ticket text an analysis read. The **review revision** identifies which complete terms Priya saw, so revision 2 holds the three-day terms. The **case-state version** orders accepted changes to the case. R42 keeps its label when Maya edits her ticket, and a retry of O7 keeps its label so Fulfilment can look for the original database.

## Follow an alternative history

The main history establishes seven-day terms, changes them to three days and records Priya's decision on revision 2. A cancellation, lost reply or changed intake starts from a named branch point. Short identities are reused to make that changed condition easy to compare; separate runs do not share real resources.

The ambiguous sprint-end ticket in Chapters 16–18 is an alternative intake. Chapter 20 explicitly returns to the main approved R42 before establishing P12. Its plan revision and R42's review revision belong to different objects.

A synthetic fixture supplies authored input. An observed result comes from the stated run. A design walkthrough specifies behaviour for an integration the small lesson does not implement. Keep those scopes distinct when reproducing an exercise.
