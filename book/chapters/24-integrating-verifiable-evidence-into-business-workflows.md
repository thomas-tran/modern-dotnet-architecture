# Chapter 24. Integrating verifiable evidence into business workflows

At 09:00 UTC, ServiceMind accepts Daniel’s training evidence for his database case (R84). It remains valid until 10:00. Priya approves revision 2 of R84, Daniel's confirmed terms, at 09:50. The allocation instruction waits while the provider is unavailable.

At 10:01 the worker is ready to start Daniel’s original database allocation (O84). The credential was genuine and the approval really happened. The required evidence is no longer current. The application needs to preserve those historical facts while refusing an effect that its current policy does not allow.

**Evidence validity** concerns the assertion and its time or status conditions. Eligibility, as Chapter 1 described it, applies business policy to that evidence and the requested resource. Approval records the human decision. **Execution authority** determines whether the external effect may proceed now. This chapter places those decisions on a timeline.

## Choose the time at which the rule must hold

A team can check a course assertion at review only, again at initiation, again before readiness, or continuously after activation. Those choices provide different guarantees and operating costs.

For the reference design, require current accepted evidence before starting a provider call and again before making its result available. Keep earlier approval intact when a later prerequisite fails. Continuous entitlement after readiness is a separate policy.

| Policy | What it establishes | Consequence of later expiry |
| --- | --- | --- |
| Check only at approval | Evidence was accepted when the human decided. | Later execution may proceed on a historical assertion. |
| Check before initiation | Evidence is current at the adopted start boundary. | An in-flight allocation can still outlast validity. |
| Check before readiness too | Requests does not knowingly expose a result whose required evidence is expired at acceptance. | A created but unusable resource may need release. |
| Monitor after readiness | A continuing process investigates entitlement changes. | Needs its own detection, authority and recovery design. |

The stricter pre-readiness rule is appropriate to demonstrate an access-bearing resource. It is an authored ServiceMind policy. Another domain may choose a different acceptance point and should explain why.

A validity boundary is an instant. If expiry is 10:00, evidence is no longer current at 10:00. Displaying a local calendar date must not change that rule. **Clock skew** is disagreement between clocks. Any protocol tolerance and business expiry policy need explicit, separate meanings.

## Preserve the receipt without treating it as permanent permission

After verifying the credential, Requests records an evidence receipt (EV84). The receipt names Daniel’s case and required course, when ServiceMind checked the evidence, and when it expires.

```json
{
  "evidenceId": "EV84",
  "tenant": "Inventory",
  "requestId": "R84",
  "reviewRevision": 2,
  "accountId": "Daniel",
  "issuer": "https://training.example",
  "course": "inventory-safe-development",
  "verifiedAt": "2026-12-14T09:00:00Z",
  "validUntil": "2026-12-14T10:00:00Z",
  "policyVersion": "training-policy-1"
}
```

These synthetic UTC instants make the worked history unambiguous. `validUntil` is the credential's own expiry, copied after verification. The receipt states what was accepted and for which purpose. It contains no score, private key or raw presentation.

Requests keeps the evidence receipt with Daniel’s case. Fulfilment records the database allocation, its attempts and the provider reference. Before calling the provider, the worker asks Requests whether the evidence for this case and revision is still valid.

A result such as PermittedToStart should identify tenant, case, revision, operation and the validity of that verdict. As Chapter 22 showed for grants, an old cached allow cannot stand in for a current check. If the owner or a required issuer-status source is unavailable, follow the stated pending or blocked policy.

## Block before creating an external effect

At 10:01 the evidence interval is over. No provider call should occur. Figure 24.1 follows the 10:01 attempt.

```mermaid
sequenceDiagram
    accTitle: Figure 24.1
    accDescr: Daniel's evidence is accepted at 09:00 and Priya approves at 09:50. Fulfilment starts its check at 10:01 after evidence expired. The worker records a block and reports it to Requests without contacting the provider.
    participant D as Daniel
    participant R as Requests
    participant P as Priya
    participant F as Fulfilment
    participant V as Provider
    D->>R: Present training evidence at 09:00
    R->>R: Record EV84 for R84 revision 2
    P->>R: Approve revision 2 at 09:50
    R-->>F: Retain instruction for O84
    Note over R,F: Work waits past 10:00 expiry
    F->>R: Ask current start verdict at 10:01
    R-->>F: Evidence expired for this operation
    F->>F: Commit blocked result and outgoing outcome
    Note over F,V: No allocation call is made
    F-->>R: Report prerequisite block
```

*Figure 24.1. The worker reports a current prerequisite failure without erasing the earlier decision. The absence of an external call is part of the expected result.*

Implement the start boundary as a short, explicit operation.

1. **Locate the original allocation, O84.** Check the tenant, case and approved revision. Preserve its operation identity on every attempt.
2. **Obtain current prerequisite facts.** Resolve accepted evidence for that exact purpose and current case state.
3. **Evaluate the adopted clock boundary.** Use a trusted application clock. A test controls it rather than waiting an hour.
4. **Record a refusal to start.** If evidence is expired, retain a classified block and its outgoing result locally.
5. **Leave provider attempts untouched.** There should be no new allocation attempt after this refusal.
6. **Explain the next action.** Give Daniel the renewal path and show the operator that no resource was created.

Use `TimeProvider` or an equivalent injected clock in .NET so the expiry boundary is a controllable input. The database adapter must preserve its own current-state guard and inspect time after relevant waits. A check made before waiting on a grant or case lock can become stale while blocked.

## Handle expiry after the provider starts

Return to 09:59 with the same evidence. This time the evidence is still valid when the worker starts the allocation. At 10:01 the provider returns Ref84, its reference to Daniel’s new database.

Draw a vertical line at 10:00 between the provider’s two observations. On the left, Daniel was eligible when his original allocation, O84, started. On the right, Ref84 exists and the evidence has expired. If the worker discards the reply, it loses the name of the resource it must account for. If it exposes Ref84, it breaks the readiness rule. Save the reference, keep access blocked and record the cleanup owed under the adopted policy. Priya’s 09:50 approval still describes a real historical decision.

Two further cases require reconciliation beyond the timed comparison.

| Observation | Receipt and decision | Fulfilment record | Required continuation |
| --- | --- | --- | --- |
| Reply lost after acceptance | Evidence may now be expired. | O84 outcome uncertain. | Reconcile the original attempt before selecting cleanup. |
| Old success arrives after replacement | The old evidence receipt, EV84, still belongs to Daniel's case, R84. | Old reference remains attributable to O84. | Resolve old cleanup without changing the replacement allocation, O85, described in the next section. |

Follow the late-success transition from Chapter 15. Match O84 and Ref84, retain the outcome and stage one release under its stable identity. Save state and outgoing work together. A repeat must not create another independent release.

Requests also guards its acceptance of readiness. Receiving ResourceProvisioned is evidence of an external result. It is not a command to set Ready regardless of current eligibility.

The remaining window is real. An outside provider can act between a local check and its next message. Stronger atomic enforcement needs participation by that provider or another explicit protocol. A local lock cannot freeze an external issuer or resource system.

## Renew through an explicit new decision

In this design, Requests closes R84 as blocked and opens a linked replacement case that needs fresh evidence and a new review. Its allocation, O85, is a new allocation intention. The original allocation, O84, and any release stay with R84's history.

That policy costs another review. It keeps the initial model clear while avoiding an unexplained amendment that reactivates an uncertain or compensated operation. A later same-case renewal can be designed, but it must specify what changes, which outcomes can be reused and which decision authorises them.

Daniel’s wider onboarding plan (P84) can still show useful progress. Team tools and training assignment may already be complete while resource access is blocked. A receipt for Daniel's case, R84, does not automatically authorise unrelated plan tasks. Each owner checks the required evidence scope and current policy.

Do not rerun the entire plan with new identities because one task needs renewal. Link the replacement where the plan policy permits it and retain the original accepted task history. Explain the changed authority to the reviewer.

Figure 24.2 sets the two branches side by side: the start refused at 10:01 and the start accepted at 09:59.

```mermaid
flowchart TB
    accTitle: Figure 24.2
    accDescr: With EV84 expiring at 10:00 UTC, a 10:01 start is blocked before allocation. With a 09:59 start, the provider can accept O84 before expiry and return Ref84 at 10:01. Requests withholds readiness and the exact Ref84 allocation must be released.
    E[EV84 valid until 10:00 UTC] --> A[Branch A: attempt start at 10:01]
    E --> B[Branch B: start at 09:59]
    A --> Block[Evidence expired: no provider call]
    B --> Accept[Provider accepts original O84]
    Accept --> Expire[Evidence expires at 10:00]
    Expire --> Result[Ref84 returned at 10:01]
    Result --> Cleanup[Withhold readiness and release Ref84]
    class Block refused
    class Accept external
```

*Figure 24.2. The same expiry instant produces different obligations. Before initiation there is no resource; after provider acceptance there may be an exact resource to release.*

## Rehearse the boundary with a controlled clock

Follow this rehearsal as a design walkthrough: it specifies the test that a controlled clock makes possible. Use the same synthetic case and reset only the selected scenario.

1. **Set the clock before expiry.** Accept the evidence receipt, EV84, and record approval. Verify the receipt's case and revision.
2. **Move to exactly 10:00 before start.** Require a block and zero provider calls.
3. **Reset and start at 09:59.** Let the simulator record acceptance of the original allocation, O84.
4. **Move to 10:01 before success acceptance.** Return the provider reference, Ref84, and require no readiness.
5. **Inspect cleanup.** Require the retained original reference and one targeted release.
6. **Create the linked replacement.** Provide fresh evidence and the required review for the replacement allocation, O85.
7. **Replay the old outcome.** Confirm the replacement remains unchanged.

The demo's production verification script covers part of this. It rejects expired and replayed evidence, and when the contractor's database reaches its own expiry, the worker releases only the recorded resource. The script uses no controlled clock, so it cannot test the 10:00 boundary itself. Chapter 23's lessons establish their narrower protocol and acceptance properties. The larger test must inspect provider state as well as the visible block.

If Daniel's course is revoked after readiness, this pre-readiness policy alone does not remove access. A continuing entitlement design needs a reliable change source or polling schedule, current revocation authority and a targeted action for each resource. Preserve the original approval while recording the later decision.

## Run, expect, break

**Run.** Re-run Chapter 23's acceptance lesson to see this chapter's clock rule in code. The rule says evidence that expires at 10:00 is no longer current at 10:00, and the lesson applies the same strict comparison to challenges for R84. Run it from the repository root.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- challenge
```

**Expect.** `One receipt. Wrong account, expiry, replay and stale revision rejected.` Its expiry case presents a challenge at the exact instant the challenge expires and requires a refusal.

**Break.** In `src/ServiceMind.Lessons/ChallengeLesson.cs`, change `expires>$now` to `expires>=$now`. Run `dotnet run -c Release --project src/ServiceMind.Lessons -- challenge`, which rebuilds the project. It prints `LessonFailure: Expired challenge accepted.` and exits with code 1. One character moved the boundary instant to the valid side, and only a test at exactly the expiry instant noticed. Step 2 of the rehearsal above needs that same test for evidence. Restore the line afterwards.

Suppose the team automates the rehearsal against the durable application. A colleague who reruns it needs the same clock, evidence and case revision, and needs to know whether yesterday’s provider attempt survived a restart. An empty database and a restored one can produce different outcomes from the same commands. That is Oliver’s first problem in Chapter 25, *Building a reproducible local development environment*.

[Book contents](../CONTENTS.md) · [Previous chapter](23-accepting-verifiable-evidence-from-outside-your-boundary.md) · [Next chapter](25-building-a-reproducible-local-development-environment.md)
