# Chapter 7. Isolate the approval policy

**Manuscript draft · Proposed design and exercise**

Priya belongs to the Inventory tenant and can review its requests. She also needs her own database. If her application role says “reviewer”, can she approve herself? This policy should be visible in one place and testable without launching a web server.

## The design

Authorization begins with the caller kind and named policy at the dispatch boundary. That answers whether the caller may enter this operation. The request owner then evaluates the resource and business constraints. Is the caller the requester? Is the reviewer assigned to this team? Is the state pending? These facts depend on the resource and must remain true at the point of decision.

A plain rule can accept a small facts object and return a reasoned verdict. The persistence adapter loads facts from the right tenant and writes with a concurrency condition. The use case has an inward dependency toward policy. The outer adapters supply authentication and storage. A simple incoming read can still use a direct projection.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Manager
    participant B as Sinew pipeline
    participant C as ApproveRequest slice
    participant D as Approval policy
    participant E as Owned store
    A->>B: Request approval for R42
    B->>B: Check caller kind and route policy
    B->>C: Invoke handler with verified caller
    C->>E: Load scoped resource and revision
    E-->>C: Request and owner facts
    C->>D: Evaluate reviewer and business state
    D-->>C: Verdict and reason
    C->>E: Commit guarded transition when allowed
```

*Figure 7.1. The outer pipeline handles route access, the use case evaluates resource facts and the store protects the transition.*

## Walk through the steps

1. **Define route access.** Allow an authorised human reviewer to reach approval. An agent acting for that reviewer retains its agent caller kind. Keep the rule visible for route manifest review.

2. **Load trusted facts.** Read tenant, owner, revision and review scope from application state and verified identity. An input field asserting membership is still just a claim from outside the boundary.

3. **Decide in plain C#.** Use explicit inputs to check conflicts such as self-approval. Return a decision reason the use case can map to the public contract. Unit tests can supply edge cases without infrastructure.

4. **Write conditionally.** Check the relevant revision and state at the write. Define how changing reviewer entitlements affects the decision window. Keep access checks and invariant checks distinct so a later caller cannot skip either by interpreting a result incorrectly.

5. **Review the change.** Try widening the route declaration to include agents. Compare a route manifest against its accepted baseline where the tool is wired. A matching declaration cannot prove the behaviour of an arbitrary policy implementation, so keep policy tests.

### Agree the rule before designing the handler

Consider a current manager with the right tenant and a different requester. The operation is still pending. The decision can proceed to a conditional write if the manager's responsibility covers that resource. Change one fact at a time. The caller acts for a different team, owns the request, loses permission or supplies a stale revision. Each change should have an expected rejection reason and no approval record. The test explains the rule more reliably than a generic “authorised reviewer” fixture.

## Exercise and expected evidence

Write cases for manager approving a colleague, manager approving their own request, employee approving a colleague, another tenant's manager and an agent acting for the same authorised reviewer. Assert that all denials leave the persisted decision history intact. The existing eligibility lab covers a narrower caller-kind and policy example.

## Trade-offs and limits

A general-purpose policy engine would add configuration, interpretation and deployment effort. The first slice can express a few readable, testable decisions directly. Consider a shared engine later when independently maintained policies and governance justify the cost.

## Carry the decision forward

Chapter 8 examines the race between what the manager saw and what the request contains at commit time.

[Previous chapter](06-tenant-safe-reads.md) · [Book contents](../CONTENTS.md) · [Next chapter](08-approval-revisions.md)
