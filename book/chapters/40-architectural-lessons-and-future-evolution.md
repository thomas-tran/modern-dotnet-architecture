# Chapter 40. Architectural lessons and future evolution

When Maya opens ServiceMind again, she can see that Priya approved the current terms and that the database is ready. Alex can trace the resource back to the original allocation even if an earlier attempt lost its reply. Daniel's case has a similarly useful history. It shows which training evidence supported the decision without storing his examination score.

Suppose the Inventory team now asks which access can be removed when Maya cancels the onboarding plan. Repository access may predate P12 and another team may still require it. Which parts of the design carry over, and which rules need a new decision? Start by tracing the evidence each person relied on in the first two journeys.

## Reconstruct Maya's request

Maya asks for a development database for seven days and claims that her manager approved. Analysis may propose the catalogue terms. Requests validates them and records a reviewable revision. Priya's separate authorised action creates the decision.

Approval and outgoing obligations commit together. A relay delivers the directed allocation instruction and the approval fact. Fulfilment records one intended operation. Notifications and Timeline react independently. The employee's view distinguishes a recorded decision from an available database.

If the broker is unavailable, pending work remains discoverable. If a delivery repeats, a consumer's inbox and operation guards protect its local effect. If the provider outcome is uncertain, reconciliation follows the original operation. If cancellation wins before a late success, targeted compensation preserves the cancelled intent.

```mermaid
sequenceDiagram
    participant M as Maya
    participant R as Requests
    participant P as Priya
    participant F as Fulfilment
    participant V as Provider
    M->>R: Request resource
    R-->>M: Terms established for review
    P->>R: Approve current revision
    R->>R: Commit decision and obligations
    R-->>F: Execute original operation
    F->>V: Allocate or reconcile
    V-->>F: Identifiable outcome
    F-->>R: Report operation result
    R-->>M: Current, truthful status
```

*Figure 40.1. The complete target journey preserves a different kind of evidence at each boundary. The user-visible result follows reconciled business state.*

## Reconstruct Daniel's evidence

Daniel follows the same request and review path. He also needs an external training assertion. A trusted issuer creates a credential with selectively disclosable values. Daniel selects the necessary claims and presents them with the required proof.

The verifier checks protocol integrity, expected challenge and audience, holder binding and account association. Requests records the minimum evidence result for the intended revision. Training evidence can establish eligibility while approval remains pending.

A delay can make evidence expire before allocation. The worker and case owner enforce the chosen execution policy. A blocked case preserves its decision history and follows the documented renewal path. A valid old credential cannot silently authorise a replacement operation.

## Connect the architectural ideas

| Idea | Responsibility it serves |
| --- | --- |
| Vertical slices | Locate one operation's input, behaviour, failure paths and result. |
| Clean Architecture principles | Keep important policy independent of outer frameworks and mechanisms. |
| Modular monolith | Preserve capability ownership within a manageable initial deployment. |
| Commands and events | Separate directed obligations from independently observed facts. |
| Outbox and inbox | Preserve relationships between local commits and delivery attempts. |
| Saga and compensation | Track a multi-step process and unresolved counter-actions. |
| Local AI | Propose an interpretation that the application validates. |
| SD-JWT | Present selected issuer-attested facts under an explicit trust policy. |
| Azure mapping | Operate the same responsibilities under real cloud identities and services. |
| Native AOT and benchmarks | Qualify and measure a bounded runtime choice. |

Start with the problem you can observe. Before adding event delivery to a simple query, identify work that must continue after the response. Before introducing a model, identify an interpretation problem the application can evaluate and correct.

## Put the boundaries together in one failure exercise

Use independent runs of the same design scenario. Maya submits the original database request as R42, then edits it to three days before Priya revisits the case. The agreed three-day terms are review revision 2. D4 records approval, M9 carries the allocation instruction and E9 carries the approval fact.

| Change one condition | Look for this evidence | Expected result |
| --- | --- | --- |
| Priya approves the older revision. | Revision 2 remains current. There is no D4 or M9 from the rejected attempt. | Priya refreshes and decides on the updated terms. |
| The broker is unavailable immediately after D4 commits. | D4, M9 and E9 remain in the owning store. | Maya can see approval while fulfilment waits. |
| The relay repeats M9 after recovery. | Fulfilment records the inbox entry and one intended O7. | The repeated delivery does not start a second allocation. |
| The provider creates Ref7 but Maya cancels before its reply. | Cancellation remains current, the late reply still identifies Ref7 and cleanup is owed. | The original resource is released without reviving the case. |

Use the revision-race listing in [Chapter 10](10-modelling-business-rules-approvals-and-concurrency.md) and the connected producer and receiver listings in [Chapter 14](14-reliable-messaging-with-the-transactional-outbox.md) and [Chapter 15](15-idempotency-inboxes-and-duplicate-delivery.md) to observe the first two local storage guarantees. For the combined workflow, follow the table as a design exercise or use it as a test specification for a deployed companion. Record the conditions and actual effects once you can exercise the provider and transport together.

## Plan future evolution from evidence

Potential extensions include another cloud mapping, additional resource types, more complete wallet interoperability, alternative inference runtimes and independently deployed capabilities. Each requires compatibility and behaviour evidence for its own conditions.

A second cloud provider can test whether the application boundary genuinely isolates cloud mechanisms. A second business domain can test whether abstractions reflect reusable responsibility or merely ServiceMind vocabulary. A new model can test whether the evaluation rubric catches regressions that a polished demo misses.

For repository access, begin with the provider contract. Find out whether it can distinguish a role the user already held from a role this request granted. That distinction determines whether cancellation can safely remove access.

## Keep ownership visible as the design grows

Vertical slices answer where an operation's code belongs. Clean Architecture asks which source dependencies should point towards stable policy. Modules identify business ownership. Event-driven collaboration coordinates independent reactions across time. AI supplies bounded proposals and explanations. Digital evidence contributes verified assertions under a trust policy.

Their boundaries can still be applied badly. A universal abstraction hierarchy can obscure a slice. Unrestricted table access can dissolve module ownership. Publishing a fact without retaining its obligation can lose work. Trusting generated identity can bypass authority. Treating a signed claim as permanent permission can ignore expiry.

For each extension, ask what the application now promises, who owns the decision, which facts support it, what commits together, what remains uncertain and how an operator resolves that uncertainty. Those questions connect the mechanisms into a coherent architecture.

## Run the checks in order

1. **Confirm the approved revision.** Run the stale-review case in Chapter 10. Verify that accepting the three-day revision requires a separate decision.
2. **Interrupt delivery.** Run the producer lesson in Chapter 14, then the consumer lesson in Chapter 15. At its marked pause point, inspect the saved decision, the allocation job and the missing activity entry before resuming the consumer.
3. **Account for repeated work.** Repeat the delivery after the consumer commits. Verify the same intended allocation remains in the local records.
4. **Check the outside effect.** In a workflow with a test provider, let the allocation succeed after cancellation. Look for one release instruction that identifies Ref7. Keep the result as a design expectation when working only with the local listings.

Trace the same identifiers across the steps. If an investigation can find a delivery identifier but cannot connect it to the original allocation, add that relationship before introducing another processing path.

## What changes when Daniel makes the request?

Run the same exercise for Daniel’s separate case R84. The workflow still records reviewed terms, a human decision and an allocation instruction. It also needs evidence that Daniel completed the course. Keep the minimal accepted training record with the decision. The examination score has no role in allocation or in the approval event.

Now introduce enough delay to make the evidence expire. If O84 has not started, Fulfilment reports the block without asking the provider to act. If the call has already created a resource, record the original reference and arrange its release without offering it for use. The difference between those failures is an actual external effect, not the status wording.

Before choosing a library or another component, ask which trusted fact is missing from the design and where it must hold. That answer tells you whether to add a source of evidence, a guard on an existing operation, a durable instruction or a recovery path.

## Decide what evidence would change the design

The modular monolith is a starting decision supported by the example's ownership and deployment needs. A measured resource conflict may justify another host. Independent operating responsibility may justify a service. A provider constraint may require a different reconciliation protocol.

A local model can be rejected if it adds clarification work without improving useful interpretations. SD-JWT can be unnecessary where a trusted first-party directory already supplies the assertion. Native AOT can be unsuitable for a composition whose dependencies cannot be qualified economically.

These are valid architectural outcomes. The reference remains useful when it helps a reader make an explicit choice, including choosing a simpler mechanism. Its purpose is to develop judgement through a connected set of examples.

## Final transfer exercise

Design an application in your own domain with one human decision and one delayed external effect. Define the terms reviewed, the authority needed and the outcome the external system can establish.

Draw the local commit and the next obligation. Interrupt the process after each step. Explain how an operator discovers unfinished work and avoids repeating a completed effect. If AI or portable credentials contribute, state precisely which facts they may supply.

A reviewable answer contains the business invariants, message or call meanings, ownership, failure behaviour and evidence needed for adoption. The technology choices can differ. The responsibility to make those decisions explicit remains.

[Book contents](../CONTENTS.md) · [Previous chapter](39-applying-the-architecture-to-another-business-domain.md)
