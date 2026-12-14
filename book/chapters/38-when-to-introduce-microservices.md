# Chapter 38. When to introduce microservices

Sarah wants to restrict database creation to a worker that uses its own credentials. Alex can do that by separating the running processes. The team then has a further choice about whether the worker needs a separate release cycle, a service contract and its own data store.

A **microservice** is a separately deployed application responsible for a bounded capability and its data. A **service boundary** is both an ownership and a communication boundary. A **distributed monolith** is a commonly used description for separately running components that still require tightly coordinated changes and shared assumptions.

ServiceMind should introduce a separate service when a concrete requirement benefits from independent deployment, privileges, scaling or ownership enough to justify the additional operating cost. This chapter evaluates Fulfilment as a candidate and describes the acceptance path.

## Require a reason that survives review

| Pressure | Potential benefit of extraction | New responsibility |
| --- | --- | --- |
| Provider administration must be isolated | Separate runtime identity and network reachability | Grant and denied-operation verification |
| Workload scales differently | Independent capacity and concurrency limits | Backlog-based scaling and overload control |
| Separate team owns provisioning | Independent release and support ownership | Versioned contracts and compatibility |
| Provider failures destabilise web work | Process and resource isolation | Remote diagnosis and recovery |

Code size alone is weak evidence. A large module with stable local ownership can remain manageable. A small privileged worker may deserve a process boundary early.

Clarify whether the requirement needs a separate host or a fully independent service. A worker deployment can use shared release tooling initially while retaining an explicit path toward independent ownership.

## Prepare the boundary before moving it

The target Fulfilment interface consumes a directed instruction with case, revision, O7 and accepted resource terms. It reports a provider outcome associated with O7. Requests remains responsible for approval and visible readiness.

Remove direct cross-module writes before extraction. A service cannot safely own its schema while another deployment updates its job status through a convenient shared connection.

Also identify synchronous reads required at execution. If Fulfilment must obtain a current eligibility verdict, that dependency and its unavailable behaviour become part of the service contract.

```mermaid
flowchart LR
    R[Requests service or module] -->|Committed FulfilRequest| B[Broker]
    B --> F[Fulfilment service]
    F --> FD[(Owned operation store)]
    F --> P[Provider]
    F -->|Committed outcome| B
    B --> R
    F -. current prerequisite query .-> R
```

*Figure 38.1. The extracted service owns operations and external effects. The prerequisite query is an explicit availability dependency rather than a hidden shared-table read.*

## Plan the cutover and rollback

A migration must account for in-flight jobs, inbox state and uncertain provider effects. Choose who owns each O7 at every point. Two active owners can both attempt the same provider effect unless the operation boundary protects them.

A controlled pause can simplify the first extraction. Stop intake to the old worker, drain or explicitly transfer outstanding jobs, verify a snapshot, start the new worker and reconcile counts. A continuously available migration needs more coordination and evidence.

Rollback may require more than restarting the old image. The old worker must understand messages and state created by the new version. If it cannot, the rollback plan needs a compatible bridge or a deliberate forward repair.

## Walk the extraction acceptance test

```mermaid
sequenceDiagram
    participant O as Operator
    participant R as Requests
    participant F as New Fulfilment service
    participant P as Provider
    O->>F: Stop new worker
    R->>R: Accept approval and retain obligation
    O->>F: Start worker under restricted identity
    F->>P: Reconcile or execute original O7
    P-->>F: Ref7
    F-->>R: Outcome for O7
    O->>R: Attempt forbidden direct provider administration
    R-->>O: Denied by runtime privilege boundary
```

*Figure 38.2. Correct progress and the intended isolation both need evidence. Functional success alone does not establish the reason for extraction.*

1. **Preserve the contract.** Record accepted payload versions and operation identity.
2. **Transfer ownership.** Include pending and uncertain jobs, not only completed history.
3. **Test unavailability.** Requests should retain the approved obligation while the service is stopped.
4. **Test redelivery.** Repeated instructions must converge on the same logical O7.
5. **Test authority.** The web identity lacks provider privileges while the worker has only its required scope.
6. **Test rollback compatibility.** Demonstrate what the fallback version can read and execute.
7. **Rehearse support.** Diagnose a fault across the new boundary from the intended telemetry.

## Avoid distributing accidental coupling

A request that synchronously calls four services, each of which calls back into the others, can have poor availability and difficult diagnosis. Splitting classes does not automatically create independent capabilities.

Similarly, a shared database schema with unrestricted writers can make service releases dependent on one another. Use owned writes, explicit contracts and migration planning. Shared infrastructure is possible, but ownership must remain clear.

A service also creates governance costs: deployment credentials, operational rotation, dashboards, alerts, patching and incident ownership. Include those in the decision rather than comparing only CPU costs.

## Distinguish deployment independence from release independence

Two services can run in separate containers but still require simultaneous releases because each assumes the other's exact schema or message version. That arrangement has gained network failure without much release freedom.

Establish compatible contract windows and migration sequencing. A reader deploying one service version should know which producer and consumer versions it can coexist with and what happens to queued work during rollback.

Data ownership also matters. If another service writes directly to Fulfilment's tables, its schema is effectively a shared API. Narrowing that access before extraction makes the service contract explicit.

## Evaluate the support burden

An extracted service needs logs, metrics, tracing, health policy, deployment credentials, patch ownership and a recovery runbook. A team should be able to explain who responds when the queue grows at night.

Those obligations can be justified by meaningful isolation or ownership. They remain real even when the platform makes container deployment convenient. Compare the benefit against both infrastructure cost and the team's ability to operate the new boundary.

## Separate extraction from merely adding a process

A worker in another process can still belong to the same application release and data owner. That host split may be enough for provider privilege or resource isolation. A separately owned service adds a stronger contract and operating boundary.

A **bounded context** defines the scope in which a model and its terms have a consistent meaning. It can guide a service boundary, but it is not automatically a container. Requests' meaning of approved terms and Fulfilment's meaning of a provider operation should already be explicit before extraction.

A service that still writes another service's private tables has retained data coupling. A release that changes both sides' contracts simultaneously has retained release coupling. These conditions can undermine the independent ownership the extraction was meant to obtain.

## Work the current-prerequisite dependency honestly

The proposed Fulfilment service may ask Requests whether current evidence permits initiation. That dependency is purposeful. It affects availability because Fulfilment cannot establish the required verdict when Requests is unavailable under a strict current-check policy.

A copied approval event can establish historical approval. It cannot automatically establish that training remains current now. If the team wants a portable execution grant, it must define scope, validity, revocation and the provider's enforcement boundary. Renaming an old event to a grant does not supply those properties.

This illustrates an important extraction trade-off. A clear module boundary can become a real network dependency. Measure its latency, failure and freshness consequences. Keep the synchronous query if it is justified, or design a different authority protocol with explicit residual risk.

## Walk the cutover with O7 already outstanding

1. **Inventory retained operations.** Identify pending, uncertain and cleanup work, including O7.
2. **Stop the old execution owner under control.** Allow or reconcile in-flight calls before another owner acts.
3. **Transfer required state.** Preserve operation keys, provider references, attempts and contract versions.
4. **Verify the new owner's data.** Compare the operation set and classified outcomes.
5. **Switch routing.** New deliveries target the intended logical recipient and its shared deduplication scope.
6. **Start the new owner.** It resumes or reconciles O7 instead of creating a replacement intention.
7. **Test rollback conditions.** Decide which retained state the previous version can still read and what must be reconciled before reverting.

A cutover that copies only pending jobs can lose late outcomes or cleanup records. Include every state that can still produce or reverse an external effect.

## Evaluate independent operation after extraction

Stop the new service and run a permitted approval. Requests should retain the obligation and expose pending fulfilment under the chosen availability policy. Restore the service and require progress without another approval.

Then attempt provider administration from the web identity. A denied result supports the new privilege boundary. Run the test through the actual identity and network path, rather than assuming a diagram establishes isolation.

Finally deploy a compatible new Fulfilment version while Requests remains unchanged. Process both current and retained contracts. That demonstrates the intended release independence more directly than showing two deployment pipelines.

The extraction earns its cost when it improves the named requirement while retaining the approval, evidence and recovery invariants. Otherwise the simpler host or module arrangement remains a credible outcome.

## Exercise and worked reasoning

The platform team wants a separate service solely because microservices are its default template. Ask for the requirement, expected benefit and acceptance observation. If those remain absent, the current modular layout may already meet the needs.

Then introduce an independent team with a different release schedule and scoped provider authority. The rationale is now concrete. Write a decision record that states the new contracts, data owner, failure behaviour and condition that would reverse or refine the decision.

[Book contents](../CONTENTS.md) · [Previous chapter](37-evolving-the-modular-monolith.md) · [Next chapter](39-applying-the-architecture-to-another-business-domain.md)
