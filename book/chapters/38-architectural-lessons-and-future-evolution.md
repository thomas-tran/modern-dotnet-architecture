# Chapter 38. Architectural lessons and future evolution

Maya cancels her Inventory onboarding plan (P12) while some tasks are still pending. Her screen changes to Cancelled. A few minutes later she can still open the repository.

That might be a defect. It might also be the correct result. Maya already held repository access before P12, and another team still needs her to have it. A plan's status cannot answer who owns each grant or which access the organisation intends to remove.

This final case asks you to extend ServiceMind without losing the distinctions developed through the book. The worked answer is a design walkthrough. It introduces a concrete cancellation policy, follows the original effects and explains what Maya should see.

## Start with the evidence, then choose the rule

For this exercise, start from Maya's approved five-task plan, P12. Its database task uses the database that was already allocated for Maya’s separate database case (R42). Priya approved that reuse when reviewing the plan. The original allocation is O7. The provider calls the resulting database Ref7. If cancellation requires release, K7 identifies the release instruction.

The repository catalogue item has become more precise. It requests access to two repositories. Maya already holds an Inventory contributor grant from before P12 (G1). A new sandbox grant is created for this plan (G2). Maya also has Inventory access through a grant that another team manages for its own work (G3). That grant is independent of P12.

| Record | History before cancellation | What the record establishes |
| --- | --- | --- |
| G1 | Maya's Inventory contributor grant predates P12 | P12 did not create this grant |
| G2 | Sandbox contributor grant created by grant operation OR12 for P12 | This plan has an attributable provider effect |
| G3 | Maya's Inventory access through another team's grant, managed outside P12 | Another owner still requires that access |
| O7 and Ref7 | Database allocated for R42 and explicitly reused by P12 | One original allocation exists, with no other active use in this branch |
| Workspace task | A workspace has been assigned | The workspace owner checks its state and applies its own cancellation policy |
| Tools task | No provider call has started | There is no completed outside effect to reverse |
| Training task | The course has been assigned | Course completion still needs its own evidence |

The table intentionally distinguishes a grant from effective access. A provider may combine direct grants, group membership and inherited permissions. Removing G2 may still leave access through G1 or G3.

Choose the sample policy before implementing CancelPlan. P12 may undo effects it created, and may release the original database explicitly brought under its cancellation scope when reuse was reviewed. It must preserve unrelated grants and resources still required by another active owner. Organisation-wide offboarding is a different authority and workflow.

If the original review never established that scope for O7, cancellation cannot silently invent it. That would require an authorised decision or a different policy.

The companion implements a narrower rule. When a plan is cancelled, Fulfilment's `TaskRules.OnCancel` cancels tasks that have not started. It preserves a ready resource that the plan's own operation did not create, such as Maya's existing repository access or a reused database. Only a resource the plan created is released, under its original operation. This chapter's policy goes further: a reviewed reuse can bring R42's database into P12's cancellation scope, and each repository grant carries its own attribution.

## Define attribution and the remaining obligation

**Attribution** connects an external effect to the operation that created it. For G2, retain the grant operation OR12 and the provider's grant identifier. Recording only “Maya has contributor access” is insufficient to identify what P12 may remove.

**Desired state** is the state the current business decision requires. **Observed state** is what the application last established about the external system. After cancellation, desired state says the attributable sandbox grant should be removed. Observed state can still say removal is pending.

Cleanup, as Chapter 15 defined it, is the outstanding action that reconciles those states, such as the release of Ref7 under K7. It is separate from whether the plan is cancelled. If a provider cannot distinguish an attributable grant from a pre-existing grant, automation may need to stop and ask an authorised operator to resolve the ambiguity.

These concepts prevent a tempting but unsafe implementation that removes all of Maya's repository roles when P12 changes status.

## Draw the counter-actions before writing the handler

Figure 38.1 follows the cancellation from the plan owner to each provider and back to Maya.

```mermaid
sequenceDiagram
    accTitle: Figure 38.1
    accDescr: The plan owner commits cancellation and issues scoped tasks. Owners preserve G1 and G3 and remove only G2 by its grant reference. Release of Ref7 follows the ownership check: after accepting R42's cancellation and confirming no other active use, owners attempt Ref7 release under K7. History can explain the preserved access and any release still outstanding.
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
    R->>R: Accept R42 cancellation and confirm no other active use
    R->>V: Release Ref7 using original operation and K7
    V-->>R: Grant removal confirmed
    V-->>R: Database release result or uncertainty
    R-->>P: Report each cleanup outcome
    P-->>H: Project cancellation with remaining obligations
    H-->>M: Explain preserved access and cleanup status
```

*Figure 38.1. Cancellation changes intent first. Each owner resolves the effects within its authority, while preserved access and unfinished cleanup remain visible.*

The plan records which tasks require cancellation. The repository module removes only the sandbox grant (G2). Requests checks whether the database case may be cancelled, and Fulfilment uses the provider’s database reference to carry out the release.

A duplicate cancellation must converge on those same counter-actions. It must not create a broad grant removal or a fresh database-release target. A delayed allocation reply still belongs to its original operation.

Before running the walkthrough, try the counterfactual that makes G2 difficult. Suppose another active plan now depends on that very same sandbox grant. OR12 still proves who created it. Would removing G2 still be correct? Under the accepted policy the dependency keeps the grant in use. Record that P12 no longer requires it and leave the grant in place for the remaining owner. Return to the stated branch for the walkthrough below, where no other active use needs G2. Changing this one fact changes the cleanup decision while Maya’s cancellation stays accepted.

## Implement the contested cancellation

1. **Load current scope and authority.** Resolve the caller's tenant and plan permission. Check the current plan version and its accepted task relationships.
2. **Record the cancelled intent.** Commit the transition and outgoing obligations together. Preserve the prior approval and terms as history.
3. **Classify each task.** Separate work never started, attributable completed effects, uncertain calls and effects that predate the plan.
4. **Check current dependants.** Before releasing a shared resource, establish whether another active owner requires it. Use the authoritative ownership record rather than a delayed activity view.
5. **Retain targeted counter-actions.** Requests first accepts R42's cancellation under the caller's authority and P12's reviewed reuse scope. Only after the ownership guard permits release does K7 target Ref7. Name G2 for removal; preserve G1 and G3.
6. **Reconcile uncertain effects.** If OR12's reply was lost, look up its original result. Do not infer that the grant was absent.
7. **Apply outcomes idempotently.** Repeated grant-removal or release results update the same obligations without reviving the plan.
8. **Explain the result.** Show which effects were removed, which remain required, and which still need recovery.

For this branch, assume the provider can identify and remove G2 independently. If it can only replace a user's complete role set, concurrent changes by other owners make that operation more demanding. Define a safe conditional update or retain a manual recovery path before enabling automation.

Likewise, the active-dependant check needs a consistency rule. A check followed by an unrelated release can race with a new reuse decision. Choose an ownership transaction or reservation protocol that prevents reuse from being accepted while release is being initiated. A history projection cannot supply that guard.

Figure 38.2 sets out the three gates each effect must pass before cleanup.

```mermaid
flowchart TB
    accTitle: Figure 38.2
    accDescr: Test whether the effect is within accepted cancellation scope, then whether another owner still needs it. Preserve effects outside scope or still in use. For the remaining effects, require a verified target to retain cleanup, or reconcile the target before acting.
    Task[Cancelled task under current authority] --> Own{Effect within accepted cancellation scope?}
    Own -->|No| Preserve[Preserve and explain]
    Own -->|Yes| Needed{Another active owner still needs it?}
    Needed -->|Yes| Preserve
    Needed -->|No| Target{Exact attributable effect known?}
    Target -->|No| Review[Reconcile or request authorised review]
    Target -->|Yes| Remove[Retain targeted cleanup and reconcile outcome]
```

*Figure 38.2. Cancellation scope, current dependants and effect attribution are separate gates. Cleanup follows only after all required gates permit that exact action.*

The listing below is a standalone mechanism lesson. Save the complete listing as ContestedCancellation.cs outside another project. With .NET 10, run `dotnet run --file ContestedCancellation.cs`.

The first four cases are effects from the evidence table, with the three gates of Figure 38.2 as their inputs. `Action` holds the exact counter-action and the record that targets it, or `null` when the attributable effect is not yet known. The last three cases change one fact each, as the counterfactual above did.

```csharp
// Which effects may cancelling Maya's onboarding plan, P12, clean up?
var cases = new (string Name, Effect Effect, string Expected)[]
{
    ("G1, held before P12", new(InScope: false, NeededElsewhere: false, Action: null),
        "preserve: outside P12's cancellation scope"),
    ("G3, another team's grant", new(false, true, null),
        "preserve: outside P12's cancellation scope"),
    ("G2, created by OR12 for P12", new(true, false, "remove using OR12's grant reference"),
        "remove using OR12's grant reference"),
    ("Ref7, reuse reviewed into P12", new(true, false, "release Ref7 under K7"),
        "release Ref7 under K7"),
    ("G2 while another plan needs it", new(true, true, "remove using OR12's grant reference"),
        "preserve: another active owner needs it"),
    ("G2 after OR12's reply was lost", new(true, false, null),
        "reconcile or request authorised review"),
    ("Ref7 without reviewed reuse", new(false, false, "release Ref7 under K7"),
        "preserve: outside P12's cancellation scope"),
};

foreach (var (name, effect, expected) in cases)
{
    var actual = Cancellation.Decide(effect);
    Console.WriteLine($"{name} -> {actual}");
    if (actual != expected)
        throw new InvalidOperationException(name);
}

// Action is the exact attributable counter-action, or null when it is not yet known.
record Effect(bool InScope, bool NeededElsewhere, string? Action);

static class Cancellation
{
    public static string Decide(Effect effect)
    {
        if (!effect.InScope) return "preserve: outside P12's cancellation scope";
        if (effect.NeededElsewhere) return "preserve: another active owner needs it";
        return effect.Action ?? "reconcile or request authorised review";
    }
}
```

## Test the distinctions that matter

The following cases form a focused acceptance specification for the combined implementation.

| Interruption or change | Required observation |
| --- | --- |
| Repeat the cancellation request | One current cancelled intent and the same targeted obligations |
| Lose the original response to OR12 | Lookup follows OR12; G1 is preserved |
| Add another legitimate dependant before database release | Release waits or is refused under the ownership guard |
| Lose the removal response for G2 | Reconciliation targets G2; it does not remove all contributor access |
| Deliver a late success for O7 | Ref7 is retained for cleanup and the plan remains cancelled |
| Delay the activity projection | Current action guards remain authoritative |
| Remove the provider's selective-grant capability | Ambiguous cleanup becomes an explicit recovery case |

The executable producer and receiver lessons in [Chapter 12](12-reliable-messaging-with-the-transactional-outbox.md) and [Chapter 13](13-idempotency-inboxes-and-duplicate-delivery.md) exercise local commitment and repeated delivery. They do not by themselves establish these provider and ownership behaviours. The acceptance script that Chapters 14 and 15 run cancels P12 and checks two related observations under the companion's narrower rule: Maya's existing repository access is preserved, and the database release targets the database P12 created, by its original operation. It also cancels a second plan while its database result is uncertain and requires the late success to be released once. The remaining cases need a simulator that models separate grants. Implement them against that simulator, then qualify the actual adapter contract.

For Daniel’s separate onboarding plan (P84), evidence expiry adds another reason work cannot start or become ready. It does not authorise removing unrelated access. The verifier lesson in [Chapter 23](23-accepting-verifiable-evidence-from-outside-your-boundary.md) and the expiry rule in [Chapter 24](24-integrating-verifiable-evidence-into-business-workflows.md) supply protocol and time checks, while the resource owner still decides which current effect is allowed.

## Trace the lessons by part

Cancelling P12 used something from every part of the book. The table maps each part, with its chapters, to the lesson it taught and to the place where this case relies on it.

| Part | Lesson | Where the cancellation case uses it |
| --- | --- | --- |
| I. Foundations of modern application architecture, Chapters 1–3 | Keep eligibility, the human decision and the outside effect as separate records. Start with one deployment and change it only for a recorded trigger. | Cancelling P12 is a new decision. Priya's approval stays in history, and no outside effect disappears because a status changed. |
| II. Designing around business capabilities, Chapters 4–9 | Give each operation its own slice and keep its policy apart from infrastructure. Give each fact one owner, and guard each decision with the revision it was made against. | CancelPlan is its own slice. It checks the current plan version, and only Requests accepts R42's cancellation. |
| III. Designing event-driven applications, Chapters 10–15 | Commands direct work and events report facts. The outbox, the inbox, projections and compensating actions keep delayed work recoverable without repeating it. | K7 is retained with the cancellation, and a repeated request converges on the same obligations. The activity view may lag without changing the decision. |
| IV. Building intelligent applications, Chapters 16–20 | A model proposes and the application decides. Evaluate the model against a baseline, validate its output, scope its sources, guard every tool on the server and account for every task in a plan. | An assistant may explain the result from scoped, current sources. It cannot decide that G3 is no longer needed. |
| V. Identity, privacy and digital trust, Chapters 21–24 | Verified identity, delegated authority and current evidence decide who may act, for whom and when. | Only a caller with permission on P12 may cancel it. Daniel's expired evidence blocks a start; it does not authorise a removal. |
| VI. From development to production, Chapters 25–30 | Reproduce the environment, match each promise to a test, map hosts and identities, release compatible versions, diagnose by stage, and restore before reconciling the outside world. | The acceptance table above becomes tests. A restored database must still account for K7 and G2 before work resumes. |
| VII. Performance engineering, Chapters 31–34 | Time the work the promise requires, and find the stage that actually limits it. | A faster cancellation that skips the ownership guard is a different operation, not an improvement. |
| VIII. Applying the architecture, Chapters 35–38 | Change structure for a stated pressure, move ownership with its outstanding obligations, and carry the method rather than the rules into a new domain. | Cancellation scope is a policy decision made when reuse is reviewed, not something read from a status. |

## Let the architecture earn its place

No single row settles the case. A correct slice could still remove every grant Maya holds. A reliable outbox could still deliver K7 for a database that another owner needs. The answer comes from asking each part's question of the same effect: who owns it, which operation created it and which current decision applies.

Each technique also has a limit that the case exposes. A signed credential can establish an accepted fact about Daniel; it cannot substitute for the cancellation policy. Native AOT can reduce a qualified host's startup time; it cannot resolve ambiguous grant ownership.

## Evolve the design from evidence

ServiceMind will keep changing after this book ends, and each likely change already has a chapter that shows how to test it. Another cloud mapping tests the infrastructure boundaries of Chapters 27 and 28: the same recipients, identities and recovery paths must exist on the new platform. Another model tests the evaluation method of Chapters 16 and 17: compare it with the same baseline on the same labelled cases, mistakes included, before it replaces anything. A new .NET or Sinew release repeats the qualification of Chapter 32. Another service tests the release and operating ownership of Chapter 36, and another business domain tests the transfer of Chapter 37.

Write the acceptance case before making the change, as this chapter did for cancellation. Name the pressure, the owner of each affected record and the observation that would show the change worked. The same case should also be able to show that the change was unnecessary.

### Complete the journey

Write the message Maya should receive while the database release is uncertain. Compare yours with the message support could send from the recorded facts.

> Your Inventory onboarding plan is cancelled. We removed the sandbox repository access created for this plan. You can still open the Inventory repository using the access you had before onboarding. We’ve requested release of your development database and are waiting for confirmation.

Then draw your own domain's equivalent case. Identify a human decision, one delayed effect, one pre-existing entitlement and one competing legitimate owner. Define what cancellation means before selecting the mechanism that implements it.

## Run, expect, break

**Run.** Save the listing from "Implement the contested cancellation" as ContestedCancellation.cs in an empty folder outside another project, then run it from that folder.

```powershell
dotnet run --file ContestedCancellation.cs
```

**Expect.** Seven decisions, one per case. Only G2 and Ref7 receive counter-actions in the stated branch:

```text
G1, held before P12 -> preserve: outside P12's cancellation scope
G3, another team's grant -> preserve: outside P12's cancellation scope
G2, created by OR12 for P12 -> remove using OR12's grant reference
Ref7, reuse reviewed into P12 -> release Ref7 under K7
G2 while another plan needs it -> preserve: another active owner needs it
G2 after OR12's reply was lost -> reconcile or request authorised review
Ref7 without reviewed reuse -> preserve: outside P12's cancellation scope
```

**Break.** Delete the line in `Cancellation.Decide` that checks `NeededElsewhere`. The fifth case fails:

```text
G2 while another plan needs it -> remove using OR12's grant reference
Unhandled exception. System.InvalidOperationException: G2 while another plan needs it
```

Attribution alone is not permission. OR12 still proves who created the grant, but removing it would take access that another active plan needs. That is the counterfactual in "Draw the counter-actions before writing the handler", now as a failing check.

On the first page, Maya could already open the Inventory repository. On the last page, she still can. The difference is that Alex can now point to the grant that explains why, the sandbox grant ServiceMind removed and the database release Fulfilment still owes her.

[Book contents](../CONTENTS.md) · [Previous chapter](37-applying-the-architecture-to-another-business-domain.md) · [Glossary](../GLOSSARY.md) · [Reference architecture](../REFERENCE-ARCHITECTURE.md) · [Companion labs](../COMPANION-LABS.md)
