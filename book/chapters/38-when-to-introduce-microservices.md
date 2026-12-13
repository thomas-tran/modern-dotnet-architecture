# Chapter 38. When to introduce microservices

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

## Exercise and worked reasoning

The platform team wants a separate service solely because microservices are its default template. Ask for the requirement, expected benefit and acceptance observation. If those remain absent, the current modular layout may already meet the needs.

Then introduce an independent team with a different release schedule and scoped provider authority. The rationale is now concrete. Write a decision record that states the new contracts, data owner, failure behaviour and condition that would reverse or refine the decision.

[Book contents](../CONTENTS.md) · [Previous chapter](37-evolving-the-modular-monolith.md) · [Next chapter](39-applying-the-architecture-to-another-business-domain.md)
