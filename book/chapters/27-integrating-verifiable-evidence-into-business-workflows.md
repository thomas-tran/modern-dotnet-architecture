# Chapter 27. Integrating verifiable evidence into business workflows

**Evidence validity** describes whether an attestation meets its time and verification conditions. **Eligibility** applies business policy to the evidence and requested terms. **Approval** records an authorised decision. **Execution authority** determines whether the application may perform the external effect now.

These concepts can change at different times. Daniel's training can be valid when presented, current when Priya reviews, and expired when the worker finally runs. ServiceMind therefore preserves history while checking the prerequisites required at execution.

The reference exercise requires current evidence before initiating allocation and before exposing its result. Use the expiry walkthrough to decide which saved records and provider actions to inspect when the clock passes the validity boundary.

## Define the timeline precisely

Store verification time, evidence expiry, the revision it supports and the decision that relied on it. Use a trusted, controllable clock in tests. Treat evidence as expired at the chosen boundary when current time reaches its expiry instant.

At 09:00 Daniel presents evidence valid until 10:00. At 09:50 Priya approves revision 2. At 10:01 Fulfilment claims the job. The historical decision remains real. The execution prerequisite fails.

```mermaid
sequenceDiagram
    participant D as Daniel
    participant R as Requests
    participant P as Priya
    participant F as Fulfilment
    D->>R: Evidence accepted at 09:00, expires 10:00
    P->>R: Approve revision 2 at 09:50
    R-->>F: Durable instruction O7
    Note over R,F: Delivery or worker delay
    F->>R: Check current prerequisites at 10:01
    R-->>F: Evidence expired
    F->>F: Record blocked operation without provider call
    F-->>R: Report actionable block
```

*Figure 27.1. Time can invalidate an execution prerequisite after an approval. Blocking the allocation preserves the earlier evidence and decision history.*

## Keep ownership intact

Requests owns the decision about current case eligibility. Fulfilment owns the job and provider attempts. A worker should obtain a narrow current verdict through the owner rather than modify the evidence row directly.

The verdict should identify the case, approved revision and operation it concerns. A cached allow result has a freshness policy. If Requests is unavailable, an old verdict must not silently stand in for a stronger current-validity requirement.

The rule can be made less strict in another domain, such as requiring evidence only at initiation. State that policy explicitly and test its boundary. ServiceMind's stricter example checks again before readiness because the resource is access-bearing.

## Handle expiry during the external call

At 09:59 the worker verifies current evidence and calls the provider. At 10:01 Ref7 returns, after expiry. A second check cannot retroactively prevent the provider from allocating. It can prevent readiness and arrange targeted release.

Record Ref7 rather than hiding the fact that a resource exists. Mark the case or operation as needing evidence renewal and cleanup according to policy. Release only the resource associated with O7. Repeating the outcome should reuse the same cleanup identity.

This is another instance of the late-success pattern from Chapter 17. Evidence adds a reason a result is no longer wanted; it does not change the need to reconcile external effects.

## Choose the renewal policy

For the first reference workflow, close the blocked case and start a linked replacement with fresh evidence and a new human review. Allocate a new operation identity. Preserve the earlier case, decision and release progress.

This conservative policy avoids adding multiple approval rounds to one revision while the book is introducing evidence. It adds user effort. A production workflow may justify reviewed renewal on the same case, but it must define whether accepted terms, risk or cost can change and which earlier effects may be reused.

A fresh credential alone must not reactivate an old instruction. The old O7 may already be cancelled, compensated or uncertain. Resumption is a business operation with its own state guards.

## Walk the clock-boundary exercise

1. **Create a short-lived synthetic receipt.** Accept it at minute 0 with expiry at minute 60.
2. **Approve at minute 50.** Inspect the exact revision and evidence reference in the decision.
3. **Claim at minute 61.** Expect a blocked job and zero provider calls.
4. **Reset and claim at minute 59.** Permit initiation, then move the clock beyond expiry before returning success.
5. **Inspect the second check.** Record Ref7, withhold readiness and stage its release.
6. **Present fresh evidence.** Follow the linked replacement policy and require a new human decision.
7. **Replay the old outcome.** Confirm it cannot activate or release the replacement operation.

Use independent identities for replacement work. Counting only the total number of ready resources can hide that the wrong operation was activated.

## Keep records proportionate

The decision needs enough context to explain why evidence was accepted. That may include issuer identity, course semantics, verified account association, validity and policy version. It does not automatically require retaining the raw credential or every undisclosed claim.

The same minimisation applies to events. A generic approval fact can refer to accepted evidence without broadcasting training details to Timeline and Notifications. A consumer needing current eligibility uses an authorised narrow boundary.

Retention, status checking and continuous access monitoring after readiness are operating decisions. Document them separately from the initial presentation and allocation checks.

## Observe a blocked case from both owners

Requests can display why current eligibility failed, while Fulfilment records whether the provider was never called, is uncertain or returned a resource needing release. Combine those facts in a protected operator view without merging their write authority.

A renewal screen should show the required next action. If the reference policy requires a linked replacement, give the contractor a way to carry forward permitted terms while still creating fresh evidence and review. Do not force the user to infer the workflow from a generic error.

An old blocked instruction can still arrive after replacement. The worker checks the original case and operation, finds that it remains blocked or cancelled, and avoids treating the fresh evidence on another case as permission for O7.

## Consider the availability trade-off

Current validity checks can depend on an issuer status service or local authoritative record. Requiring that dependency at initiation may block allocation during an outage. Caching can improve availability while weakening freshness.

State which promise the example chooses and which residual window exists. A requirement for continuous entitlement after readiness needs a separate monitoring and revocation process. A single successful verification cannot establish that continuing property.

This discussion keeps security and operational cost connected. The goal is an explainable policy with tested boundaries rather than a claim that a cryptographic token removes all future uncertainty.

## Read evidence as a time-bounded input

A credential can be genuine and no longer acceptable. An evidence receipt records what the verifier established at a particular time under a particular policy. Approval records what Priya decided about a revision. Neither guarantees that an execution prerequisite remains current indefinitely.

For the reference rule, the valid interval ends when the current instant reaches expiry. A receipt expiring at 10:00 is no longer current at 10:00. Use an explicit instant representation and a controllable clock in the test. A local calendar display should not change the acceptance boundary.

**Clock skew** is disagreement between clocks. If the verifier allows a tolerance under its protocol profile, document which checks it affects. Do not let an undocumented tolerance turn an expired training assertion into open-ended authority. The business validity rule and protocol timestamp policy both need a defined meaning.

## Walk the expiry-during-allocation case

1. **Accept current evidence.** At 09:50 the receipt supports revision 2 and remains valid until 10:00.
2. **Record approval.** Priya's decision is accepted under the review policy and creates O7.
3. **Check before initiation.** At 09:59 Fulfilment obtains the required current prerequisite verdict.
4. **Start the external call.** The provider works independently of the local database.
5. **Receive success after expiry.** At 10:01 Ref7 proves the provider created a resource. It does not establish permission to expose it now.
6. **Reject readiness under the example rule.** Requests keeps the case blocked or closing and records the reason.
7. **Arrange targeted release.** Preserve Ref7 and O7 so compensation affects the original allocation only.

The outcome contains both a real resource creation and a correct refusal to make it available. Dropping the late success would leave the external effect unmanaged. Marking Ready merely because the provider succeeded would ignore the current prerequisite.

## Make renewal an explicit new decision

The first reference policy closes the blocked attempt and creates a linked replacement when new evidence and terms are ready. This avoids silently attaching a later credential to an already authorised operation whose review context has changed.

A different product can introduce an amendment workflow. It must define which changes need renewed approval, which completed tasks can be retained and how evidence attaches to the amended revision. A fresh credential cannot automatically authorise every old operation with the same employee name.

The linked replacement keeps the original decision explainable. O7 and any cleanup remain associated with the old case. O8 represents new intended work. The release of Ref7 must never use a generic resource name that could identify O8's replacement.

## State the residual race honestly

A prerequisite check occurs at a boundary. The provider call occurs later and outside the local transaction. Evidence can change between those moments. Rechecking before readiness narrows the accepted exposure under this example, while targeted compensation handles an unusable late allocation.

If the business requires stronger atomic enforcement at the provider, the provider must participate in an appropriate authorisation protocol or enforce its own current entitlement. A local database lock cannot freeze an external issuer's status service or a provider's world.

The reference architecture therefore makes a scoped promise. It checks current evidence before initiation and before readiness, retains uncertain outcomes, and compensates known effects that cannot be accepted. It does not claim continuous entitlement after readiness. That extension needs its own monitored revocation workflow and acceptance evidence.

## Exercise and worked reasoning

A course is revoked while a resource is already ready. Does this chapter's pre-readiness check remove access immediately? It does not establish such a continuing policy. If continuous entitlement is required, design a new event or polling path, revocation authority and release workflow.

Write that extension using the existing operation identity and preserve the original approval. The exercise demonstrates why a verified claim, a business decision and continuing access are distinct responsibilities.

[Book contents](../CONTENTS.md) · [Previous chapter](26-verifying-contractor-credentials.md) · [Next chapter](28-building-a-reproducible-local-development-environment.md)
