# Chapter 3. Name the capability that owns the decision

**Manuscript draft · Proposed design and exercise**

The assistant suggests seven days. A manager later accepts three. A provider reports that a seven-day database exists. Which team can correct the decision? If each component can update the same status column, the last writer can make the other two records look consistent while hiding the actual disagreement.

## The design

A capability is business work with a vocabulary and an owner. Requests owns the requested service, its revisions and the approval decision. Analysis owns suggestions and their evidence. Fulfilment owns provider operations and results. Notifications owns delivery attempts. A provider reply can be evidence of an external effect even while Requests records that the case is cancelled.

A module boundary expresses those ownership rules in code. Start with explicit write paths and schemas or tables whose owners are clear. Sharing a server is compatible with keeping write ownership separate. The test is whether one module can change another module's record through a shortcut.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Employee
    participant B as Requests
    participant C as Analysis
    participant D as Fulfilment
    A->>B: Submit ticket R42
    B->>C: Request a suggestion
    C-->>B: Propose database for seven days
    B->>B: Record terms and approval for revision 1
    B->>D: Request operation O7 for revision 1
    D-->>B: Report outcome for O7
```

*Figure 3.1. Requests owns business intent and authority. Analysis proposes terms. Fulfilment owns what the provider did.*

## Walk through the steps

1. **Assign the ticket.** Requests creates R42 and records the original text. Analysis may receive the text or a permitted projection for its work, with no write path to approval.

2. **Separate suggested and accepted terms.** Analysis records its candidate and evidence. Requests validates it against the catalogue and decides whether to open a revision. A fresh suggestion cannot silently replace a reviewed revision.

3. **Assign the decision.** Requests accepts a human decision only for the currently reviewable revision. Record who acted and which version they accepted in the request history.

4. **Assign the effect.** Fulfilment maps O7 to an external provider reference and reports its outcome. Requests decides whether an active request may now display availability. Preserve the operation history if the request has since been cancelled.

5. **Assign secondary reactions.** Send a notification from a recorded state change. If delivery fails, investigate the notification attempt. Keep the request's decision intact.

### An ownership decision in practice

The catalogue changes its maximum duration from seven days to five. Analysis has already produced a seven-day proposal and saved its evidence. Keep that proposal as history and let Requests evaluate the revision against the new catalogue rule according to the agreed review policy. A catalogue change cannot silently rewrite the model's output. A model rerun cannot silently revise the request after review. The operator can compare the original ticket, the proposal, the applied catalogue version and the decision. Keeping these facts together in a view is useful. Giving every producer a shared write path to that view loses the distinction when something changes.

## Exercise and expected evidence

Draw a table with columns for fact, owner and who may observe it. Include “requested seven days”, “model suggested three days”, “manager approved revision 2” and “provider returned a resource reference”. Then try to move the provider reference into the approval record as its sole copy. Explain where you would locate it after cancellation and what would become hard to repair.

## Trade-offs and limits

A module is useful when ownership changes with the behaviour. A single feature can call plain local code in the first release. Introduce an explicit provider boundary because external effects and uncertain replies need different tests and recovery. Additional modules should pay for themselves in rules, independent change or operational ownership.

## Carry the decision forward

Chapter 4 places those boundaries inside a modular monolith and shows what changes if a module leaves the process.

[Previous chapter](02-run-servicemind-on-a-laptop.md) · [Book contents](../CONTENTS.md) · [Next chapter](04-modular-monolith.md)
