# Chapter 2. Understanding the forces that shape software architecture

**Manuscript draft · Proposed design and exercise**

The assistant suggests seven days. A manager later accepts three. A provider reports that a seven-day database exists. Which team can correct the decision? If each component can update the same status column, the last writer can make the other two records look consistent while hiding the actual disagreement.

## Turn architectural forces into observable scenarios

At a design review someone asks for a system that is secure, scalable and easy to change. Everyone agrees. Nobody yet knows what the application should do at 09:12 when a manager approves a case while the broker is down. Turn each broad ambition into a situation a team can actually rehearse. Describe who acts, what has changed, what the application owes and which observation would settle a disagreement.

| Force | Situation | Observable criterion for ServiceMind |
| --- | --- | --- |
| Changeability | The catalogue team changes the duration limit. | The acceptance rule has one owner. A historical decision still shows the terms its reviewer saw. |
| Availability | The broker is unreachable while the Requests database is writable. | An authorised current approval can commit. The pending obligation remains discoverable after restart. |
| Confidentiality | Two tenants use the same service code. | A caller in one tenant cannot retrieve the other tenant’s ticket by guessing its identifier. |
| Operability | A provider times out after accepting O7. | An operator can find the case, operation and reconciliation state without reading private ticket text. |
| Local developer experience | A contributor clones the repository on a laptop. | The first decision exercise runs without a cloud account or a model download. |

These criteria compete. For example, a synchronous call from approval to a notification service gives Priya immediate feedback that an email was sent. It also makes the availability of that service part of the approval path. Decide whether sending email is a prerequisite for approval. In ServiceMind the manager’s decision is valid even if email is delayed. Recording the decision with its outgoing obligation and letting Notifications retry preserves that business meaning. If this were an emergency paging service, confirmation of delivery might itself be a required outcome. Copying the mechanism without asking the question would be a design error.

## Decide which capability owns each fact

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
    B->>B: Record terms for revision 1
    participant M as Priya
    M->>B: Approve the displayed revision as assigned reviewer
    B->>D: Request operation O7 for revision 1
    D-->>B: Report outcome for O7
```

*Figure 2.1. Requests owns business intent and authority. Analysis proposes terms. Fulfilment owns what the provider did.*

## Walk through the steps

1. **Assign the ticket.** Requests creates R42 and records the original text. Analysis may receive the text or a permitted projection for its work, with no write path to approval.

2. **Separate suggested and accepted terms.** Analysis records its candidate and evidence. Requests validates it against the catalogue and decides whether to open a revision. A fresh suggestion cannot silently replace a reviewed revision.

3. **Assign the decision.** Requests accepts a human decision only for the currently reviewable revision. Record who acted and which version they accepted in the request history.

4. **Assign the effect.** Fulfilment maps O7 to an external provider reference and reports its outcome. Requests decides whether an active request may now display availability. Preserve the operation history if the request has since been cancelled.

5. **Assign secondary reactions.** Send a notification from a recorded state change. If delivery fails, investigate the notification attempt. Keep the request's decision intact.

### An ownership decision in practice

The catalogue changes its maximum duration from seven days to five. Analysis has already produced a seven-day proposal and saved its evidence. Keep that proposal as history and let Requests evaluate the revision against the new catalogue rule according to the agreed review policy. A catalogue change cannot silently rewrite the model's output. A model rerun cannot silently revise the request after review. The operator can compare the original ticket, the proposal, the applied catalogue version and the decision. Keeping these facts together in a view is useful. Giving every producer a shared write path to that view loses the distinction when something changes.

### Draw the write boundary

```mermaid
flowchart LR
    A[Analysis] -->|Candidate for input version| R[Requests]
    R -->|Approved operation| F[Fulfilment]
    F -->|Provider outcome| R
    R -->|Approval fact| N[Notifications]
    R -->|Approval fact| T[Timeline]
```

*Figure 2.2. Each arrow names information crossing an ownership boundary. Analysis may revise a suggestion. Requests owns the terms and decision. Fulfilment can report a real allocation even after the request is cancelled.*

An ownership boundary becomes useful when two pieces of information disagree. Suppose Analysis still suggests seven days, Requests records a three-day approval and Fulfilment reports seven days from the provider. Overwriting one shared duration field would destroy the evidence needed to repair the allocation. Preserve the candidate, approved revision and provider result. Investigate the mapping between approved terms and the operation. The remedy may be to release an incorrect allocation and issue a new operation. Changing the wording of the model output would leave the external resource intact.

### Practise the trade-off with a new feature

The support team asks for a screen showing every approved case that still lacks a ready database. Start with a deliberately narrow question. Does the support operator need a live permission decision, a report of historical delays, or a queue of work they may retry? Each screen uses similar words and requires different guarantees.

1. **Choose an action.** For a list used only to investigate delays, an eventually updated projection is reasonable. Show its last-update time.
2. **Locate the facts.** Requests supplies approval identity and revision. Fulfilment supplies the operation state. The reporting view owns its copy.
3. **Separate reading from acting.** If the operator requests a retry, send the command through the owning module. Recheck current authority and operation state. A stale report can remain helpful for investigation while being unsuitable as permission to provision.
4. **Predict a failure.** Pause the projection consumer and complete an allocation. The support list may still show a delay. A repeat attempt must consult the current operation and avoid allocating again.

This is a useful measure of coupling. A cosmetic change to the support list should be local to its read path. A change to the meaning of approved terms deserves a conversation with its consumers. The architecture gives the team a way to tell those changes apart before opening a pull request.

## Exercise and expected evidence

Draw a table with columns for fact, owner and who may observe it. Include “requested seven days”, “model suggested three days”, “manager approved revision 2” and “provider returned a resource reference”. Then try to move the provider reference into the approval record as its sole copy. Explain where you would locate it after cancellation and what would become hard to repair.

## Trade-offs and limits

A module is useful when ownership changes with the behaviour. A single feature can call plain local code in the first release. Introduce an explicit provider boundary because external effects and uncertain replies need different tests and recovery. Additional modules should pay for themselves in rules, independent change or operational ownership.

## Carry the decision forward

In Chapter 3, run the same ticket through ServiceMind as three callers. Observe which parts of the authority model you can test before adding persistence or a broker.

[Book contents](../CONTENTS.md) · [Previous · 1. The architecture behind a simple request](01-the-architecture-behind-a-simple-request.md) · [Next · 3. Introducing ServiceMind, our reference application](03-introducing-servicemind-our-reference-application.md)
