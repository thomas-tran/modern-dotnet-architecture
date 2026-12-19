# Chapter 37. Applying the architecture to another business domain

A buyer uploads a supplier quote for ten equipment units. An assistant extracts the supplier, quantity and price. A manager approves the purchase, but Finance has not yet reserved the budget. Should the ordering worker send the quote to the supplier?

In ServiceMind, Notifications could observe an approval independently of allocation. Here, budget acceptance is a prerequisite for placing the order. Reusing the same fan-out without changing that relationship would create a commercial commitment before the application knew whether funds were available.

This chapter transfers the architectural method to a fictional procurement workflow. The workflow is a design walkthrough with its own sample policies; the companion does not implement it. The money, supplier and recovery rules would need their own domain review in an actual purchasing system.

## Establish the new terms

A **quote** records proposed supplier terms. An approval, in this domain, is an authorised decision about a particular quote revision. A **budget reservation** allocates available spending capacity to the intended purchase. A **purchase order** is the instruction sent to the supplier under the accepted terms.

A reservation is not a supplier order. An order is not proof of shipment, delivery or payment. Model those as separate facts when the application needs them.

Use independent identities in this domain. Q51 is the quote, B51 its intended budget reservation, and OP51 the intended supplier-order operation. PO51 is the supplier's order reference if it accepts the order. Treat these as new records for the purchasing example. Most of them play the part of a record from Maya's history:

| Purchasing record | ServiceMind counterpart | What carries over |
| --- | --- | --- |
| Q51 revision 1 | R42's review revision 2 | The exact terms a human decision approves |
| OP51 | O7 | The original operation identity, kept for every retry and lookup |
| PO51 | Ref7 | The outside system's own reference for the effect |
| B51 | None in Maya's history | A prerequisite owned elsewhere that must be accepted before the outside effect starts |

B51 is the instructive difference. Its closest relative is the current training verdict that Daniel's allocation needs in Chapter 24.

For this example, the quote is ten identical units at AUD 100.00 each, with a total of AUD 1,000.00. Assume no tax, delivery fee or currency conversion in the synthetic quote. Store amounts in integer cents, so the unit amount is 10,000 and the total is 100,000. This convention is part of this example's single-currency contract; do not assume every currency uses two decimal places.

## Choose what the manager approves

There are several possible purchasing policies. An approval might authorise exact items and quantities, a spending ceiling, a supplier, or a combination. Select one before writing a generic Approve command.

Here, the manager approves the exact supplier, item, quantity, currency and total in Q51 revision 1. Any change to those terms requires a new quote revision and another review. That is deliberately stricter than approving a ceiling.

The expected revision (Chapter 9) protects the recorded terms from a concurrent edit. Current role and budget authority remain separate checks. A manager allowed to review a quote is not automatically allowed to change Finance's available balance.

AI supplies candidate extracted fields. The buyer compares them with the quote and establishes the reviewable terms. A generated total may be a useful cross-check, but the application still calculates and validates the agreed amount under its explicit rules.

## Draw the prerequisite before the observers

Figure 37.1 puts the budget reservation on the path to the supplier and the activity history beside it.

```mermaid
flowchart TB
    accTitle: Figure 37.1
    accDescr: Approval of a confirmed quote starts budget reservation B51. A refusal blocks without a supplier call. Acceptance permits order OP51, whose supplier outcome must be reconciled. Activity history updates separately.
    Q[Confirmed quote revision] --> A[Manager approves Q51 revision 1]
    A --> B[Request budget reservation B51]
    B --> D{Finance accepts}
    D -->|Yes| O[Place order under OP51]
    D -->|No| X[Blocked without supplier call]
    O --> R[Reconcile supplier outcome]
    A --> H[(Independent activity history)]
    class A person
    class X refused
    class H store
```

*Figure 37.1. Budget reservation is on the path to the supplier effect. Activity history can lag without changing that prerequisite.*

Finance owns whether sufficient unreserved budget exists. A reporting dashboard may show yesterday's balance and remain useful for history. It cannot authorise a new reservation.

To accept B51, Finance needs a transaction that checks available capacity and records the reservation without allowing concurrent purchases to overspend the same capacity. It must also make the reservation outcome discoverable after a lost reply. The exact locking or concurrency method belongs to Finance's persistence design.

The approval owner retains the obligation to request B51. The ordering owner starts OP51 only after the accepted reservation for the expected quote terms is known. The relationship is explicit even if all three owners begin in one modular monolith.

## Implement the accepted path

Figure 37.2 follows the accepted path through the four owners.

```mermaid
sequenceDiagram
    accTitle: Figure 37.2
    accDescr: The quote owner commits the approved revision and reservation obligation. Finance guards and commits B51. Ordering saves original OP51 and supplier terms, places the order under that identity and records the returned PO51.
    participant M as Manager
    participant Q as Quote owner
    participant F as Finance
    participant O as Ordering
    participant S as Supplier
    M->>Q: Approve Q51 revision 1
    Q->>Q: Commit decision and reservation obligation
    Q-->>F: Reserve B51 for accepted terms
    F->>F: Guard capacity and commit B51
    F-->>O: Reservation accepted for Q51
    O->>O: Retain OP51 and supplier terms
    O->>S: Place order with stable OP51
    S-->>O: Accepted as PO51
    O->>O: Record original supplier reference
```

*Figure 37.2. Each owner retains its next obligation. Supplier acceptance follows budget acceptance and remains associated with the original order operation.*

1. **Confirm the quote.** Validate supplier identity, item, quantity, currency and total. Keep extracted candidates separate.
2. **Review the same revision.** Present the terms the guarded command will identify. Reject a decision made against an older revision.
3. **Commit approval and the next obligation.** Retain the instruction to request B51 in the approval transaction.
4. **Accept or refuse B51.** Finance checks current capacity, deduplicates the intended reservation and retains its outcome.
5. **Establish ordering prerequisites.** Match the reservation to Q51's accepted revision and amount. A generic reservation for the buyer is insufficient.
6. **Retain OP51 before the call.** Save the original operation and exact supplier terms under the ordering owner.
7. **Reconcile the reply.** Associate PO51 with OP51. If the reply is lost, look up or otherwise resolve that original operation before repeating an effect, as Chapter 13 did for O7.
8. **Project the history.** Show approval, reservation and supplier state separately so the buyer can understand the delay.

Reuse the outbox and inbox mechanisms of Chapters 12 and 13 where their local guarantees apply. They do not make Finance's transaction and the supplier's acceptance one atomic commit.

ServiceMind's approval and duplicate rules can be checked in this domain before any adapter exists. The listing below is a standalone mechanism lesson. Save the complete listing as PurchaseApproval.cs outside another project. With .NET 10, run `dotnet run --file PurchaseApproval.cs`.

Amounts are integer cents, as the single-currency contract requires. The cases cover the accepted path, Finance's prerequisite, a changed quote, a repeated instruction and a lost supplier reply. The order state is checked first, because an existing OP51 must be resolved before any newer decision can lead to another order.

```csharp
// ServiceMind's approval and duplicate rules applied to the Q51 purchase.
var q1 = new Quote(Revision: 1, Units: 10, TotalCents: 100_000);
var q2 = new Quote(Revision: 2, Units: 12, TotalCents: 96_000);
var b51 = new Reservation(QuoteRevision: 1, AmountCents: 100_000, Accepted: true);

var cases = new (string Name, Quote Quote, int Approved, Reservation? Budget, Order Order,
    string Expected)[]
{
    ("approved revision 1, B51 accepted", q1, 1, b51, Order.None, "place order OP51"),
    ("B51 not yet decided", q1, 1, null, Order.None, "wait for B51"),
    ("Finance refuses B51", q1, 1, b51 with { Accepted = false }, Order.None,
        "blocked: no supplier call"),
    ("B51 reserved for another amount", q1, 1, b51 with { AmountCents = 90_000 },
        Order.None, "blocked: B51 does not match Q51"),
    ("supplier now offers twelve units", q2, 1, b51, Order.None, "review Q51 revision 2"),
    ("order instruction delivered twice", q1, 1, b51, Order.Accepted,
        "keep PO51, no second order"),
    ("reply lost, then revision 2 saved", q2, 1, b51, Order.ReplyLost,
        "reconcile OP51, no new operation"),
};

foreach (var (name, quote, approved, budget, order, expected) in cases)
{
    var actual = Purchasing.Next(quote, approved, budget, order);
    Console.WriteLine($"{name} -> {actual}");
    if (actual != expected)
        throw new InvalidOperationException(name);
}

record Quote(int Revision, int Units, long TotalCents);
record Reservation(int QuoteRevision, long AmountCents, bool Accepted);
enum Order { None, Accepted, ReplyLost }

static class Purchasing
{
    public static string Next(Quote quote, int approved, Reservation? budget, Order order)
    {
        if (order == Order.ReplyLost) return "reconcile OP51, no new operation";
        if (order == Order.Accepted) return "keep PO51, no second order";
        if (approved != quote.Revision) return $"review Q51 revision {quote.Revision}";
        if (budget is null) return "wait for B51";
        if (!budget.Accepted) return "blocked: no supplier call";
        if (budget.QuoteRevision != quote.Revision || budget.AmountCents != quote.TotalCents)
            return "blocked: B51 does not match Q51";
        return "place order OP51";
    }
}
```

The listing never reads `Units`. Under the exact-terms policy, any change to the terms creates a new revision, and the rule compares revisions.

## Reconsider credentials and AI

Supplier qualification could involve an issuer-attested certificate. Before adopting the SD-JWT mechanism from Chapter 23, name the required claim, accepted issuer, supplier-account association, freshness and status policy. A valid training credential from ServiceMind says nothing about a supplier's qualification.

Selective disclosure is useful only when it reduces unnecessary disclosure while providing sufficient evidence. A first-party supplier registry may already answer the question more simply.

AI extraction is similarly bounded. As Chapters 16 and 17 did for ticket extraction, evaluate candidate fields against labelled quotes, including ambiguous units, missing currency and inconsistent totals. Ask for clarification rather than inventing absent terms. Keep the accepted commercial terms under the application and human decision path.

**Further practice.** The companion repository holds a larger application of the same architecture: an IT service desk sample with incidents, knowledge, change, major incidents, analytics, integrations, paging and governed automation. It is a separate solution in `samples/ServiceMind.ServiceDesk`, so nothing in the onboarding chapters depends on it. The companion labs page lists each lab under the chapters whose decisions it reuses. [Companion labs and pilot evidence](../COMPANION-LABS.md)

## Recover according to the actual outside effect

The supplier adapter needs to state whether it supports an idempotency key, lookup by client reference, definitive refusal and cancellation. A simulated supplier can make those behaviours explicit in tests. An actual supplier may provide fewer guarantees.

| Known state | Safe next reasoning under the sample policy |
| --- | --- |
| Finance definitively refuses B51 | Keep the quote blocked and make no supplier call |
| Finance's response is lost | Reconcile original B51 before requesting another reservation |
| Supplier definitively refuses OP51 | Retain refusal and release the original B51 under Finance's rules |
| Supplier response is lost | Keep OP51 uncertain and retain B51 while investigating |
| Supplier accepts after buyer cancellation | Preserve PO51 and follow the supplier's cancellation or return process |

Releasing B51 while OP51 may already have succeeded can free spending capacity that is still committed. Retrying with a new supplier-operation identity can place another order. Neither action is justified by a timeout alone.

A compensating action, as Chapter 15 defined it, must suit this domain. Releasing an unused budget reservation differs from cancelling an accepted physical order. Shipment may require a return. A fee may require another review. The coordinator should keep unresolved obligations visible rather than mark the purchase undone because it sent a cancellation request.

Target every counter-action at the original reservation or supplier reference. A broad cancel-by-buyer call risks affecting another legitimate purchase.

The method carries over: one owner for each decision, a guarded revision, retained obligations and the original identity of every outside effect. The authorities change: Finance owns the budget and the supplier owns the order.

### Exercise the decision

The supplier offers a lower unit price but increases the quantity from ten to twelve. The total remains below AUD 1,000.00. May the old approval be reused?

The manager agreed to ten units on the reviewed quote. Twelve changes what will arrive at the loading dock, even if the supplier holds the total below AUD 1,000.00. Under the exact-terms policy, the buyer saves Q51 revision 2 and obtains a new review. A spending ceiling would support a different decision only if the original policy also said which quantities, goods and substitutions were authorised.

Now lose the supplier reply for revision 1 before the buyer accepts the new terms. Keep OP51 and B51 unresolved until the original commitment is known. A newly reviewed quote cannot erase an earlier uncertain purchase.

## Run, expect, break

**Run.** Save the listing from "Implement the accepted path" as PurchaseApproval.cs in an empty folder outside another project, then run it from that folder.

```powershell
dotnet run --file PurchaseApproval.cs
```

**Expect.** Seven lines, one per case. The last two show the duplicate and lost-reply rules:

```text
approved revision 1, B51 accepted -> place order OP51
B51 not yet decided -> wait for B51
Finance refuses B51 -> blocked: no supplier call
B51 reserved for another amount -> blocked: B51 does not match Q51
supplier now offers twelve units -> review Q51 revision 2
order instruction delivered twice -> keep PO51, no second order
reply lost, then revision 2 saved -> reconcile OP51, no new operation
```

**Break.** Delete the line in `Purchasing.Next` that checks `Order.ReplyLost`. The last case fails:

```text
reply lost, then revision 2 saved -> review Q51 revision 2
Unhandled exception. System.InvalidOperationException: reply lost, then revision 2 saved
```

Without that check, a fresh review of revision 2 leads towards a second order while the original order operation, OP51, may already have succeeded. That is the second half of the exercise above, now as a failing check.

Chapter 38, *Architectural lessons and future evolution*, returns to ServiceMind with the same test of judgement. Cancelling Maya's onboarding plan, P12, must account for the effects that plan actually owns, including access another owner still needs.

[Book contents](../CONTENTS.md) · [Previous chapter](36-when-to-introduce-microservices.md) · [Next chapter](38-architectural-lessons-and-future-evolution.md)
