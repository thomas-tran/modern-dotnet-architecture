# Chapter 39. Applying the architecture to another business domain

A buyer uploads a supplier quote for ten equipment units. An assistant extracts the supplier, quantity and price. A manager approves the purchase, but Finance has not yet reserved the budget. Should the ordering worker send the quote to the supplier?

In ServiceMind, Notifications could observe an approval independently of allocation. Here, budget acceptance is a prerequisite for placing the order. Reusing the same fan-out without changing that relationship would create a commercial commitment before the application knew whether funds were available.

This chapter transfers the architectural method to a fictional procurement workflow. It defines new sample policies for the exercise. The money, supplier and recovery rules would need their own domain review in an actual purchasing system.

## Establish the new terms

A **quote** records proposed supplier terms. An **approval** is an authorised decision about a particular quote revision. A **budget reservation** allocates available spending capacity to the intended purchase. A **purchase order** is the instruction sent to the supplier under the accepted terms.

A reservation is not a supplier order. An order is not proof of shipment, delivery or payment. Model those as separate facts when the application needs them.

Use independent identities in this domain. Q51 is the quote, B51 its intended budget reservation, and OP51 the intended supplier-order operation. PO51 is the supplier's order reference if it accepts the order. Treat these as new records for the purchasing example.

For this example, the quote is ten identical units at AUD 100.00 each, with a total of AUD 1,000.00. Assume no tax, delivery fee or currency conversion in the synthetic quote. Store amounts in integer cents, so the unit amount is 10,000 and the total is 100,000. This convention is part of this example's single-currency contract; do not assume every currency uses two decimal places.

## Choose what the manager approves

There are several possible purchasing policies. An approval might authorise exact items and quantities, a spending ceiling, a supplier, or a combination. Select one before writing a generic Approve command.

Here, the manager approves the exact supplier, item, quantity, currency and total in Q51 revision 1. Any change to those terms requires a new quote revision and another review. That is deliberately stricter than approving a ceiling.

The expected revision protects the recorded terms from a concurrent edit. Current role and budget authority remain separate checks. A manager allowed to review a quote is not automatically allowed to change Finance's available balance.

AI supplies candidate extracted fields. The buyer compares them with the quote and establishes the reviewable terms. A generated total may be a useful cross-check, but the application still calculates and validates the agreed amount under its explicit rules.

## Draw the prerequisite before the observers

```mermaid
flowchart TB
    accTitle: Figure 39.1
    accDescr: Approval of a confirmed quote starts budget reservation B51. A refusal blocks without a supplier call. Acceptance permits order OP51, whose supplier outcome must be reconciled. Activity history updates separately.
    Q[Confirmed quote revision] --> A[Manager approval]
    A --> B[Request budget reservation B51]
    B --> D{Finance accepts}
    D -->|Yes| O[Place order under OP51]
    D -->|No| X[Blocked without supplier call]
    O --> R[Reconcile supplier outcome]
    A --> H[Independent activity history]
```

*Figure 39.1. Budget reservation is on the path to the supplier effect. Activity history can lag without changing that prerequisite.*

Finance owns whether sufficient unreserved budget exists. A reporting dashboard may show yesterday's balance and remain useful for history. It cannot authorise a new reservation.

To accept B51, Finance needs a transaction that checks available capacity and records the reservation without allowing concurrent purchases to overspend the same capacity. It must also make the reservation outcome discoverable after a lost reply. The exact locking or concurrency method belongs to Finance's persistence design.

The approval owner retains the obligation to request B51. The ordering owner starts OP51 only after the accepted reservation for the expected quote terms is known. The relationship is explicit even if all three owners begin in one modular monolith.

## Implement the accepted path

```mermaid
sequenceDiagram
    accTitle: Figure 39.2
    accDescr: The quote owner commits the approved revision and reservation obligation. Finance guards and commits B51. Ordering saves original OP51 and supplier terms, places the order under that identity and records the returned PO51.
    participant M as Manager
    participant Q as Quote owner
    participant F as Finance
    participant O as Ordering
    participant S as Supplier
    M->>Q: Approve Q51 revision one
    Q->>Q: Commit decision and reservation obligation
    Q-->>F: Reserve B51 for accepted terms
    F->>F: Guard capacity and commit B51
    F-->>O: Reservation accepted for Q51
    O->>O: Retain OP51 and supplier terms
    O->>S: Place order with stable OP51
    S-->>O: Accepted as PO51
    O->>O: Record original supplier reference
```

*Figure 39.2. Each owner retains its next obligation. Supplier acceptance follows budget acceptance and remains associated with the original order operation.*

1. **Confirm the quote.** Validate supplier identity, item, quantity, currency and total. Keep extracted candidates separate.
2. **Review the same revision.** Present the terms the guarded command will identify. Reject a decision made against an older revision.
3. **Commit approval and the next obligation.** Retain the instruction to request B51 in the approval transaction.
4. **Accept or refuse B51.** Finance checks current capacity, deduplicates the intended reservation and retains its outcome.
5. **Establish ordering prerequisites.** Match the reservation to Q51's accepted revision and amount. A generic reservation for the buyer is insufficient.
6. **Retain OP51 before the call.** Save the original operation and exact supplier terms under the ordering owner.
7. **Reconcile the reply.** Associate PO51 with OP51. If the reply is lost, look up or otherwise resolve that original operation before repeating an effect.
8. **Project the history.** Show approval, reservation and supplier state separately so the buyer can understand the delay.

Reuse the outbox and inbox mechanisms where their local guarantees apply. They do not make Finance's transaction and the supplier's acceptance one atomic commit.

## Recover according to the actual outside effect

The supplier adapter needs to state whether it supports an idempotency key, lookup by client reference, definitive refusal and cancellation. A simulated supplier can make those behaviours explicit for the lab. An actual supplier may provide fewer guarantees.

| Known state | Safe next reasoning under the sample policy |
| --- | --- |
| Finance definitively refuses B51 | Keep the quote blocked and make no supplier call |
| Finance's response is lost | Reconcile original B51 before requesting another reservation |
| Supplier definitively refuses OP51 | Retain refusal and release the original B51 under Finance's rules |
| Supplier response is lost | Keep OP51 uncertain and retain B51 while investigating |
| Supplier accepts after buyer cancellation | Preserve PO51 and follow the supplier's cancellation or return process |

Releasing B51 while OP51 may already have succeeded can free spending capacity that is still committed. Retrying with a new supplier-operation identity can place another order. Neither action is justified by a timeout alone.

**Compensation** records a domain-appropriate counter-action. Releasing an unused budget reservation differs from cancelling an accepted physical order. Shipment may require a return. A fee may require another review. The coordinator should keep unresolved obligations visible rather than mark the purchase undone because it sent a cancellation request.

Target every counter-action at the original reservation or supplier reference. A broad cancel-by-buyer call risks affecting another legitimate purchase.

## Reconsider credentials and AI

Supplier qualification could involve an issuer-attested certificate. Before adopting the SD-JWT pattern, name the required claim, accepted issuer, supplier-account association, freshness and status policy. A valid training credential from ServiceMind says nothing about a supplier's qualification.

Selective disclosure is useful only when it reduces unnecessary disclosure while providing sufficient evidence. A first-party supplier registry may already answer the question more simply.

AI extraction is similarly bounded. Evaluate candidate fields against labelled quotes, including ambiguous units, missing currency and inconsistent totals. Ask for clarification rather than inventing absent terms. Keep the accepted commercial terms under the application and human decision path.

These choices preserve the method from the earlier chapters while changing the domain-specific authority.

### Exercise the decision

The supplier offers a lower unit price but increases the quantity from ten to twelve. The total remains below AUD 1,000.00. May the old approval be reused?

The manager agreed to ten units on the reviewed quote. Twelve changes what will arrive at the loading dock, even if the supplier holds the total below AUD 1,000.00. Under the exact-terms policy, the buyer saves Q51 revision 2 and obtains a new review. A spending ceiling would support a different decision only if the original policy also said which quantities, goods and substitutions were authorised.

Now lose the supplier reply for revision 1 before the buyer accepts the new terms. Keep OP51 and B51 unresolved until the original commitment is known. A newly reviewed quote cannot erase an earlier uncertain purchase.

The final chapter returns to ServiceMind with the same test of judgement. Cancellation must account for the effects this plan actually owns, including access that another plan still needs.

[Book contents](../CONTENTS.md) · [Previous chapter](38-when-to-introduce-microservices.md) · [Next chapter](40-architectural-lessons-and-future-evolution.md)
