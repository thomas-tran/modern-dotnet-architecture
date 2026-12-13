# Chapter 39. Applying the architecture to another business domain

**Transfer of architecture** means applying the reasoning behind a design to another domain while re-establishing its business rules. A **domain invariant** describes what must remain true for that business. Similar endpoints or message names do not guarantee identical invariants.

This chapter adapts ServiceMind's ideas to procurement. A buyer submits a supplier quote, a manager reviews it, Finance reserves funds and an ordering system places the order. We will follow one price change and one late outcome to distinguish reusable structure from policy that must be decided again.

## Define the procurement terms

A **quote** contains supplier, items, quantities, currency and price. A **quote revision** identifies the terms shown to the reviewer. A **reservation** sets aside a budget amount. A **purchase order** requests fulfilment from the supplier.

Use stable identities for the case, approved revision, reservation and supplier order. A retry of the same reservation should retain its operation identity. A replacement quote can require a new review and new intention.

| ServiceMind responsibility | Procurement counterpart |
| --- | --- |
| Requests owns resource terms and approval | Purchasing owns quote terms and spending decision |
| Fulfilment owns provider operations | Ordering owns supplier submission and acknowledgement |
| Evidence establishes training eligibility | Supplier or budget evidence supports purchasing policy |
| Coordinator accounts for onboarding tasks | Coordinator tracks reservation and order progress |
| Timeline projects recorded facts | Spend history projects approved and ordered activity |

The mapping identifies candidates. It does not decide whether a manager may approve their own purchase or whether a reduced price preserves an earlier decision.

## Revisit the approval invariant

ServiceMind requires exact current terms. Procurement might allow a price reduction within an approved ceiling while prohibiting quantity, currency or supplier changes. That policy needs an explicit model.

If approval authorizes a ceiling, record that ceiling, currency and scope. A later order must fit all required conditions. Reusing a single expected revision equality without discussing the ceiling could reject legitimate work. Omitting revision checks entirely could authorize a different supplier or larger quantity.

Write examples for both acceptable and unacceptable changes before implementing the rule. The persistence boundary must guard the facts the chosen policy relies on.

## Draw the business dependency

```mermaid
flowchart TB
    Q[Submitted quote] --> V[Validate terms]
    V --> A[Manager review]
    A --> F[Reserve funds]
    F -->|Accepted| O[Place supplier order]
    F -->|Refused| B[Blocked for buyer action]
    O --> C[Confirm order outcome]
    C --> T[Update spend projection]
```

*Figure 39.1. Funds reservation is a prerequisite in this example. Publishing an approval fact to two independent subscribers would not by itself enforce that ordering.*

A different organisation might treat managerial approval as provisional until funds exist. Another may permit placing an order before reservation. Those policies change visible states and failure consequences. Agree the promise before selecting commands and events.

## Walk a concurrent quote change

```mermaid
sequenceDiagram
    participant M as Manager
    participant P as Purchasing
    participant B as Buyer
    participant D as Database
    M->>P: Open quote revision 1
    P-->>M: Display price and supplier
    B->>P: Change supplier and price
    P->>D: Commit revision 2
    M->>P: Approve expected revision 1
    P->>D: Conditional decision attempt
    D-->>P: Conflict
    P-->>M: Reopen current quote
```

*Figure 39.2. An approval tied to old terms cannot silently become permission for a changed supplier. The revision guard preserves the decision's meaning.*

1. **Capture the terms.** Preserve the supplier's submitted quote and its version.
2. **Validate the resource-specific rule.** Check amounts, currency and required supplier evidence.
3. **Present complete terms.** Identify what the manager's approval covers.
4. **Guard the decision.** Protect current terms and authority at commit.
5. **Stage the reservation.** Preserve the obligation with the decision under the chosen workflow.
6. **Order only after accepted prerequisites.** Use stable order identity and reconcile uncertain acknowledgement.
7. **Project history independently.** A reporting delay must not authorize another order.

## Reconcile late outcomes

Finance accepts a reservation but its response is lost. The coordinator cannot assume refusal and create a new reservation with a fresh identity. Query or reconcile the original reservation first.

The supplier accepts an order after the buyer cancels. A cancellation command may be possible, but shipment could already have begun. Compensation now has contractual and operational consequences beyond releasing a development database.

Preserve the order reference, cancellation intent and current fulfilment state. Escalate where the supplier cannot reverse an effect. A saga can track these facts; it cannot guarantee physical reversibility.

## Keep the architecture useful

Vertical slices make SubmitQuote, ReviewQuote and ApproveQuote understandable operations. Selective dependency inversion keeps the spending rule testable without HTTP. The outbox preserves accepted reservation work. The inbox protects local repeated deliveries. Provider operation identities support reconciliation.

AI can interpret free-text purchasing requests or suggest catalogue items. It should not invent a supplier commitment, budget approval or accepted currency conversion. External credentials may support supplier qualification only if the verifier accepts the issuer and claim meaning.

The same boundaries remain useful because each has a clear decision to protect. The concrete policy, data and failure cost need fresh analysis.

## Revisit evidence semantics

Supplier qualification evidence may assert insurance, certification or account ownership. Accepting such an assertion requires issuer trust and claim meaning appropriate to the purchasing decision.

The training-credential example supplies a pattern for selected evidence and binding. It does not establish that an arbitrary supplier credential is sufficient for payment. The business must identify the fact required, its freshness and the account relationship.

AI can help classify the submitted documents or propose fields, but the application should preserve the verified source and accepted terms. A generated summary is useful for review and still needs a traceable relationship to the evidence.

## Choose compensation according to the domain

Releasing a reserved budget can be straightforward while cancelling an accepted physical order may incur fees or be impossible after shipment. Write the acceptable next action for each state.

A compensation command should identify the original reservation or order. A generic cancel-by-name call risks affecting a replacement transaction. Preserve original identities and expose unresolved obligations to the buyer and operator.

This exercise is the test of architectural transfer. The mechanisms carry over only where their promises fit the new business effects.

## Exercise and worked reasoning

A supplier reduces the unit price but increases quantity. Is the new total still permitted by the old approval? Define whether the decision authorizes exact items, a ceiling or both. Include currency and supplier identity.

Then let the spend dashboard lag during a second order request. The current budget authority must decide whether funds remain available. A stale projection can explain history but cannot stand in for that reservation decision.

Write the four records an operator needs after a lost supplier reply: approved terms, reservation, intended order identity and known supplier acknowledgement. If any is absent, the architecture has a recovery gap to address.

[Book contents](../CONTENTS.md) · [Previous chapter](38-when-to-introduce-microservices.md) · [Next chapter](40-architectural-lessons-and-future-evolution.md)
