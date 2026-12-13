# Chapter 40. Architectural lessons and future evolution

An **architecture decision** connects a requirement to a chosen structure and its consequences. **Evidence** records what an experiment or deployment actually established. **Evolution** revisits those decisions when conditions change.

This final chapter returns to Maya and Daniel and traces the responsibilities developed across the book. It also identifies the remaining implementation and publication work. The manuscript describes a reference design with selected executable lessons; completing every chapter's integration evidence remains part of the roadmap.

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

A delay can make evidence expire before allocation. The worker and case owner enforce the chosen execution policy. A blocked case preserves its decision history and follows the documented renewal path. A valid old credential cannot silently authorize a replacement operation.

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

Each idea solves a named problem and creates costs. The book's lasting value depends on keeping that relationship visible. A new component should earn its place through a requirement and a verifiable result.

## Recognise the limits of the evidence

The existing eligibility app demonstrates public query behaviour and parity on its tested Windows x64 builds. The C# policy lesson demonstrates decisions from explicit facts. SQLite lessons demonstrate selected transaction and deduplication relationships. A digest exercise demonstrates one SD-JWT construction step.

Those results do not establish the full PostgreSQL, broker, model, wallet or cloud workflow. The roadmap records the integration milestones and publication reviews needed. Preserve this distinction in every adapted article and presentation so a reader can tell what is runnable, measured or proposed.

A future edition should replace predicted outcomes with observed evidence when the corresponding integration is implemented. It should retain the conditions and failures that explain the result.

## Review a future change

1. **State the user promise.** Identify the operation and evidence the user needs.
2. **Locate the owner.** Name the module that may change the authoritative fact.
3. **Choose the consistency boundary.** Decide what must commit together and what can progress later.
4. **Inspect authority.** Establish caller, resource scope and current prerequisites.
5. **Predict interruption.** Move failure across each acknowledgement and external effect.
6. **Verify the outcome.** Use normal entry points and inspect durable business records.
7. **Record the trade-off.** Include cost, operating ownership and a condition for reconsideration.

This procedure can evaluate a new agent tool, provider, task or host without assuming that the existing diagram remains correct.

## Plan future evolution from evidence

Potential extensions include another cloud mapping, additional resource types, more complete wallet interoperability, alternative inference runtimes and independently deployed capabilities. Each requires compatibility and behaviour evidence for its own conditions.

A second cloud provider can test whether the application boundary genuinely isolates cloud mechanisms. A second business domain can test whether abstractions reflect reusable responsibility or merely ServiceMind vocabulary. A new model can test whether the evaluation rubric catches regressions that a polished demo misses.

Prioritise the extension that answers a real reader or workload question. Keep the first edition coherent rather than treating every possible integration as a prerequisite for understanding the existing design.

## Use the book as a design review

Select one journey and ask a colleague to identify its inputs, authority, accepted terms, local commit and external outcome. They should be able to follow the chapter without guessing which framework API supplies an unstated guarantee.

If the colleague cannot explain a diagram's arrows or the reason for a state, revise the explanation before adding another technology. A runnable lesson supports the text, while the text must explain what that lesson establishes.

For adoption, repeat the acceptance case in the actual environment. A reference design can guide the decision without substituting for workload-specific evidence.

## Maintain an honest edition boundary

The release should identify its source tag, runtime and package matrix, verified exercises, proposed integrations and known limitations. An article derived from a chapter should retain the same evidence scope.

When later implementation completes a proposed path, add the observed results and recovery evidence. If it changes a design decision, update the chapter and decision record together. This makes the publication a reference that can be checked and revised as the ecosystem evolves.

## Revisit the architecture through six questions

The book's approaches fit together when each answers a different question. Vertical slices answer where an operation's code belongs. Clean Architecture asks which source dependencies should point towards stable policy. Modules identify business ownership. Event-driven collaboration coordinates independent reactions across time. AI supplies bounded proposals and explanations. Digital evidence contributes verified assertions under a trust policy.

Their boundaries can still be applied badly. A universal abstraction hierarchy can obscure a slice. Unrestricted table access can dissolve module ownership. Publishing a fact without retaining its obligation can lose work. Trusting generated identity can bypass authority. Treating a signed claim as permanent permission can ignore expiry.

For each extension, ask what the application now promises, who owns the decision, which facts support it, what commits together, what remains uncertain and how an operator resolves that uncertainty. Those questions connect the mechanisms into a coherent architecture.

## Walk the final design review

1. **Start with the user's intention.** Maya wants a usable database. Daniel wants to demonstrate accepted training with less unnecessary disclosure.
2. **Identify candidate information.** Text interpretation and selected assertions contribute different kinds of input.
3. **Find the authoritative acceptance.** Requests establishes complete current terms and applies its evidence and eligibility policy.
4. **Find the human decision.** Priya's action refers to the exact accepted revision and current authority.
5. **Find the durable consequence.** The decision and outgoing obligations survive together.
6. **Follow the external effect.** Fulfilment retains the original operation, reconciles uncertainty and reports an identifiable result.
7. **Challenge the current result.** Cancellation, expiry or a replacement must not be defeated by a late success.

A complete explanation names the records and guards at each step. A diagram with all the expected technology logos but no acceptance boundaries cannot supply that explanation.

## Decide what evidence would change the design

The modular monolith is a starting decision supported by the example's ownership and deployment needs. A measured resource conflict may justify another host. Independent operating responsibility may justify a service. A provider constraint may require a different reconciliation protocol.

A local model can be rejected if it adds clarification work without improving useful interpretations. SD-JWT can be unnecessary where a trusted first-party directory already supplies the assertion. Native AOT can be unsuitable for a composition whose dependencies cannot be qualified economically.

These are valid architectural outcomes. The reference remains useful when it helps a reader make an explicit choice, including choosing a simpler mechanism. Its purpose is to develop judgement through a connected set of examples.

## Keep the publication's claims inspectable

The runnable eligibility slice, printed standalone lessons, durable workflow design and Azure qualification plan provide different evidence. The reader should be able to tell which statement comes from an executed example and which specifies an acceptance case still to be implemented.

The next edition can strengthen those claims by adding the durable hosts, simulator fault drills, selected model evaluation and real cloud identity tests. Each addition should preserve the exact source revision and publish the observations that support it. Independent technical review and rendered-page review remain separate publication checks.

This evidence boundary matters to reuse. A team can adopt the decision model and acceptance tests today while qualifying its own implementation. It should not inherit an unmeasured capacity claim or assume that a local synthetic caller is a production identity design.

The lasting reference is the chain from requirement to decision, from decision to guarded state, and from state to recoverable effect. The following exercise asks the reader to build that chain in a domain whose policies they can explain.

## Final transfer exercise

Design an application in your own domain with one human decision and one delayed external effect. Define the terms reviewed, the authority needed and the outcome the external system can establish.

Draw the local commit and the next obligation. Interrupt the process after each step. Explain how an operator discovers unfinished work and avoids repeating a completed effect. If AI or portable credentials contribute, state precisely which facts they may supply.

A reviewable answer contains the business invariants, message or call meanings, ownership, failure behaviour and evidence needed for adoption. The technology choices can differ. The responsibility to make those decisions explicit remains.

[Book contents](../CONTENTS.md) · [Previous chapter](39-applying-the-architecture-to-another-business-domain.md)
