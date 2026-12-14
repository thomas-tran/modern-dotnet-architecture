# Diagram and example conventions

## Read a figure

A figure number identifies its chapter and position. Figure 14.2 is the second figure in Chapter 14. Read the caption first to see which question the figure answers.

| View | How to read it |
| --- | --- |
| Context | Follow the information exchanged between people, the application and outside systems. |
| Code references | Follow references from one piece of code to another. |
| Runtime collaboration | Follow the requests and facts that participants exchange while the system runs. |
| Sequence | Read top to bottom. Each column represents a participant. An arrow back to the same column describes local work. A note marks a condition such as an interruption. |
| State | Read the label on each arrow as the condition or input that moves a record to the next state. |
| Data | Follow the relationships between saved records and their identifiers. |
| Deployment | Look for the processes and infrastructure that run the work. Several application responsibilities can share one host. |

When a sequence skips transport details to show who does the work, use [Chapter 14](chapters/14-reliable-messaging-with-the-transactional-outbox.md) to follow an approval from storage through delivery.

## Look up a recurring identifier

| Label | What it identifies |
| --- | --- |
| R42 | Maya's database case within the wider onboarding request. |
| P12 | Maya's separately reviewed onboarding plan, which can reference R42 under current reuse policy. |
| P84 | Daniel's separate contractor onboarding plan. |
| R84 | Daniel's separate contractor case. |
| Input version | The text and context that an analysis attempt used. |
| Review revision | The complete terms shown to Priya. |
| D4 | The decision Priya made on revision 2. |
| M9 | The outgoing instruction to allocate the database. |
| E9 | The outgoing fact that Priya approved the request. |
| O7 | The intended allocation, including repeat attempts to carry it out. |
| Ref7 | The database the provider created for O7. |
| K7 | The instruction to release Ref7. |
| O8 | A separately authorised replacement allocation for Maya. |
| O84, Ref84, O85 | Daniel’s original operation, its provider reference and the replacement operation. |

R42 stays the same when Maya edits her ticket. The input version identifies which text a suggestion interpreted. The review revision identifies which terms Priya accepted. An attempt to recover O7 keeps its identifier so Fulfilment can look for the original database.
