# Chapter 40. Architectural lessons and future evolution

Maya cancels her Inventory onboarding plan (P12) while some tasks are still pending. Her screen changes to Cancelled. A few minutes later she can still open the repository.

That might be a defect. It might also be the correct result. Maya already held repository access before P12, and another team still needs it. A plan's status cannot answer who owns each grant or which access the organisation intends to remove.

This final case asks you to extend ServiceMind without losing the distinctions developed through the book. The worked answer introduces a concrete cancellation policy, follows the original effects and explains what Maya should see.

## Start with the evidence, then choose the rule

For this exercise, start from the approved five-task plan. Its database task uses the database that was already allocated for Maya’s separate database case (R42). Priya approved that reuse when reviewing the plan. The original allocation is O7. The provider calls the resulting database Ref7. If cancellation requires release, K7 identifies the release instruction.

The repository catalogue item has become more precise. It requests access to two repositories. Inventory access already exists. A new sandbox grant is created for this plan. Another team's grant is independent.

| Record | History before cancellation | What the record establishes |
| --- | --- | --- |
| G1 | Maya's Inventory contributor grant predates P12 | P12 did not create this grant |
| G2 | Sandbox contributor grant created by operation OR12 for P12 | This plan has an attributable provider effect |
| G3 | Separate team grant managed outside P12 | Another owner still requires access |
| O7 and Ref7 | Database allocated for R42 and explicitly reused by P12 | One original allocation exists, with no other active use in this branch |
| Workspace task | A workspace has been assigned | The workspace owner checks its state and applies its own cancellation policy |
| Tools task | No provider call has started | There is no completed outside effect to reverse |
| Training task | The course has been assigned | Course completion still needs its own evidence |

The table intentionally distinguishes a grant from effective access. A provider may combine direct grants, group membership and inherited permissions. Removing G2 may still leave access through G1 or G3.

Choose the sample policy before implementing CancelPlan. P12 may undo effects it created, and may release the original database explicitly brought under its cancellation scope when reuse was reviewed. It must preserve unrelated grants and resources still required by another active owner. Organisation-wide offboarding is a different authority and workflow.

If the original review never established that scope for O7, cancellation cannot silently invent it. That would require an authorised decision or a different policy.

## Define attribution and the remaining obligation

**Attribution** connects an external effect to the operation that created it. For G2, retain OR12 and the provider's grant identifier. Recording only “Maya has contributor access” is insufficient to identify what P12 may remove.

**Desired state** is the state the current business decision requires. **Observed state** is what the application last established about the external system. After cancellation, desired state says the attributable sandbox grant should be removed. Observed state can still say removal is pending.

**Cleanup** is an outstanding action needed to reconcile those states. It is separate from whether the plan is cancelled. If a provider cannot distinguish an attributable grant from a pre-existing grant, automation may need to stop and ask an authorised operator to resolve the ambiguity.

These concepts prevent a tempting but unsafe implementation that removes all of Maya's repository roles when P12 changes status.

## Draw the counter-actions before writing the handler

```mermaid
sequenceDiagram
    accTitle: Figure 40.1
    accDescr: The plan owner commits cancellation and issues scoped tasks. Owners preserve G1 and G3, remove only G2 by its grant reference and attempt Ref7 release under K7. History can explain the preserved access and any release still outstanding.
    participant M as Maya
    participant P as Plan owner
    participant R as Resource owners
    participant V as Providers
    participant H as History view
    M->>P: Cancel current P12
    P->>P: Commit cancellation and retained obligations
    P-->>R: Cancel tasks under accepted scope
    R->>R: Preserve G1 and G3
    R->>V: Remove attributable G2 using original grant reference
    R->>V: Release Ref7 using original operation and K7
    V-->>R: Grant removal confirmed
    V-->>R: Database release result or uncertainty
    R-->>P: Report each cleanup outcome
    P-->>H: Project cancellation with remaining obligations
    H-->>M: Explain preserved access and cleanup status
```

*Figure 40.1. Cancellation changes intent first. Each owner resolves the effects within its authority, while preserved access and unfinished cleanup remain visible.*

The plan records which tasks require cancellation. The repository module removes only the sandbox grant (G2). Requests checks whether the database case may be cancelled, and Fulfilment uses the provider’s database reference to carry out the release.

A duplicate cancellation must converge on those same counter-actions. It must not create a broad grant removal or a fresh database-release target. A delayed allocation reply still belongs to its original operation.

Before running the walkthrough, try the counterfactual that makes G2 difficult. Suppose another active plan now depends on that very same sandbox grant. OR12 still proves who created it. Would removing G2 still be correct? Under the accepted policy the dependency keeps the grant in use. Record that P12 no longer requires it and leave the grant in place for the remaining owner. Return to the stated branch for the walkthrough below, where no other active use needs G2. Changing this one fact changes the cleanup decision while Maya’s cancellation stays accepted.

## Implement the contested cancellation

1. **Load current scope and authority.** Resolve the caller's tenant and plan permission. Check the current plan version and its accepted task relationships.
2. **Record the cancelled intent.** Commit the transition and outgoing obligations together. Preserve the prior approval and terms as history.
3. **Classify each task.** Separate work never started, attributable completed effects, uncertain calls and effects that predate the plan.
4. **Check current dependants.** Before releasing a shared resource, establish whether another active owner requires it. Use the authoritative ownership record rather than a delayed activity view.
5. **Retain targeted counter-actions.** Requests first accepts R42 cancellation under the current caller authority and P12's agreed reuse scope. Only after the ownership guard permits release does K7 target Ref7. Name G2 for repository removal and preserve G1 and G3.
6. **Reconcile uncertain effects.** If OR12's reply was lost, look up its original result. Do not infer that the grant was absent.
7. **Apply outcomes idempotently.** Repeated grant-removal or release results update the same obligations without reviving the plan.
8. **Explain the result.** Show which effects were removed, which remain required, and which still need recovery.

For this branch, assume the provider can identify and remove G2 independently. If it can only replace a user's complete role set, concurrent changes by other owners make that operation more demanding. Define a safe conditional update or retain a manual recovery path before enabling automation.

Likewise, the active-dependant check needs a consistency rule. A check followed by an unrelated release can race with a new reuse decision. Choose an ownership transaction or reservation protocol that prevents reuse from being accepted while release is being initiated. A history projection cannot supply that guard.

```mermaid
flowchart TB
    accTitle: Figure 40.2
    accDescr: Test whether the effect is within accepted cancellation scope, then whether another owner still needs it. Preserve effects outside scope or still in use. For the remaining effects, require a verified target to retain cleanup, or reconcile the target before acting.
    Task[Cancelled task under current authority] --> Own{Effect within accepted cancellation scope?}
    Own -->|No| Preserve[Preserve and explain]
    Own -->|Yes| Needed{Another active owner still needs it?}
    Needed -->|Yes| Preserve
    Needed -->|No| Target{Exact attributable effect known?}
    Target -->|No| Review[Reconcile or request authorised review]
    Target -->|Yes| Remove[Retain targeted cleanup and reconcile outcome]
```

*Figure 40.2. Cancellation scope, current dependants and effect attribution are separate gates. Cleanup follows only after all required gates permit that exact action.*

## Test the distinctions that matter

The following cases form a focused acceptance specification for the combined implementation.

| Interruption or change | Required observation |
| --- | --- |
| Repeat the cancellation request | One current cancelled intent and the same targeted obligations |
| Lose OR12's original response | Lookup follows OR12; unrelated G1 is preserved |
| Add another legitimate dependant before database release | Release waits or is refused under the ownership guard |
| Lose the G2 removal response | Reconciliation targets G2; it does not remove all contributor access |
| Deliver a late success for cancelled O7 | Ref7 is retained for cleanup and the plan remains cancelled |
| Delay the activity projection | Current action guards remain authoritative |
| Remove the provider's selective-grant capability | Ambiguous cleanup becomes an explicit recovery case |

The executable producer and receiver lessons in [Chapter 14](14-reliable-messaging-with-the-transactional-outbox.md) and [Chapter 15](15-idempotency-inboxes-and-duplicate-delivery.md) exercise local commitment and repeated delivery. They do not by themselves establish these provider and ownership behaviours. Implement the cases against a simulator, then qualify the actual adapter contract.

For Daniel’s separate onboarding plan (P84), evidence expiry adds another reason work cannot start or become ready. It does not authorise removing unrelated access. The verifier lesson in [Chapter 26](26-verifying-contractor-credentials.md) supplies a protocol check, while the resource owner still decides which current effect is allowed.

## Let the architecture earn its place

The cancellation case makes the earlier choices useful together. A CancelPlan slice exposes one operation's contract and failure paths. Module ownership keeps repository grants and database resources under the right rules. Directed messages carry retained obligations. Independent history can explain progress without authorising removal.

AI can summarise the known state if its sources are scoped and current enough for the explanation. It cannot decide that G3 is no longer needed. A signed credential can establish an accepted fact about Maya or Daniel; it cannot substitute for the cancellation policy. Native AOT can reduce a qualified host's startup time; it cannot resolve ambiguous grant ownership.

Future changes should answer a similarly specific problem. Another cloud mapping tests infrastructure boundaries. Another model tests the evaluation method. Another service tests release and operating ownership. Each deserves an acceptance case that could also show the change was unnecessary.

### Complete the journey

Write the message Maya should receive while the database release is uncertain. Compare yours with the message support could send from the recorded facts.

> Your Inventory onboarding plan is cancelled. We removed the sandbox repository access created for this plan. You can still open the Inventory repository using the access you had before onboarding. We’ve requested release of your development database and are waiting for confirmation.

Then draw your own domain's equivalent case. Identify a human decision, one delayed effect, one pre-existing entitlement and one competing legitimate owner. Define what cancellation means before selecting the mechanism that implements it.

On the first page, Maya could already open the Inventory repository. On the last page, she still can. The difference is that Alex can now point to the grant that explains why, the sandbox grant he removed and the database release he still owes her.

[Book contents](../CONTENTS.md) · [Previous chapter](39-applying-the-architecture-to-another-business-domain.md)
