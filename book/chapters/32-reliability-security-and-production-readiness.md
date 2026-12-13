# Chapter 32. Reliability, security and production readiness

**Production readiness** is a workload-specific judgement that the design, implementation and operating arrangements can support agreed requirements. **Reliability** concerns intended behaviour under relevant conditions. **Recovery objectives** describe acceptable loss and interruption. **Security boundaries** restrict which actors and components may access information or perform effects.

A successful sandbox establishes only the behaviours exercised there. ServiceMind's reference design must explain what else an adopting team needs to decide and verify. This chapter organises those questions around the approval-to-ready journey.

## Start with service outcomes

An objective needs a measured operation, interval, workload and success definition. For an illustrative objective, suppose the team wants 95% of approved simulator cases to reach Ready within five minutes at a stated arrival rate. This number is a teaching example, not a measured ServiceMind promise.

Define whether blocked evidence, provider refusal and human intervention count as separate outcomes. Report them explicitly. A metric that drops failed cases from its denominator can make the service look healthier precisely when users need help.

Keep machine completion separate from time awaiting Priya's review. Both affect onboarding experience, but only one is measured by the allocation throughput experiment.

## Review failure domains

A **failure domain** groups components that can be lost together. A web and worker sharing one host can stop together. A database outage affects every operation relying on that database. Distinct modules in one process do not create infrastructure isolation.

```mermaid
flowchart TB
    Web[Web host] --> DB[(Database failure domain)]
    Relay[Relay] --> DB
    Worker[Worker] --> DB
    Relay --> Broker[Broker failure domain]
    Broker --> Worker
    Worker --> Provider[External provider domain]
    Web --> Identity[Identity dependency]
```

*Figure 32.1. Logical owners can share operational dependencies. Follow each loss to identify which promises remain available and which work becomes pending.*

A high-availability service configuration may reduce interruption risk, but the application still needs correct retry, uncertainty and reconciliation behaviour. Infrastructure redundancy cannot prevent a handler from allocating twice.

## Review recovery of data and effects

Backups protect stored data within their tested recovery point and restore process. They do not automatically restore the state of an external provider to the same instant.

After restoring a database, an allocation performed after the backup may still exist while its local completion record is missing. Stable operation identities and provider reconciliation help recover that divergence. Restoring inbox state also affects replay semantics.

Define recovery point and recovery time objectives only when requirements and environment are known. Test restoration into an isolated environment, then reconcile representative operations. A backup job reporting success is weaker evidence than a verified restore.

## Review least privilege and exposure

List the operations each runtime identity needs and one it must be unable to perform. Verify those assertions under the actual identity. Include migration and operator roles separately from normal runtime.

Review network reachability, secret distribution, trusted issuer configuration and administrative paths according to the deployment. A private endpoint does not replace resource authorization. A valid workload token does not establish ownership of every case.

Agent tools and credential verification add their own trust paths. Retain current resource checks, explicit preview qualifications and minimum data disclosure. Use the digital trust chapters as concrete requirements rather than adopting a generic “secure AI” label.

## Walk the readiness review

```mermaid
sequenceDiagram
    participant T as Team
    participant R as Requirements record
    participant E as Environment
    participant O as Operators
    T->>R: Agree outcomes and recovery expectations
    T->>E: Test faults, access and restore
    E-->>T: Observed results and unresolved cases
    T->>O: Rehearse diagnosis and recovery
    O-->>T: Runbook gaps and ownership issues
    T->>R: Record accepted risks and follow-up decisions
```

*Figure 32.2. Readiness follows requirements and evidence. A service diagram alone cannot settle the operating judgement.*

1. **State the workload.** Include ordinary traffic, burst arrivals and task mix.
2. **Agree outcomes.** Define success, actionable block, unresolved uncertainty and measurement intervals.
3. **Verify privileges.** Exercise allowed and denied operations under each identity.
4. **Interrupt dependencies.** Observe acceptance, backlog and reconciliation.
5. **Restore data.** Check consistency with external provider effects.
6. **Rehearse support.** Let an operator diagnose a synthetic incident from the intended evidence.
7. **Record residual limits.** Identify what the sandbox has yet to establish and who owns qualification.

## Connect cost to design

Cost drivers include database capacity, broker configuration, active replicas, model compute, backups and telemetry retention. Record region, date, rates and workload assumptions for any estimate. Keep the estimate separate from a measured bill.

An always-active relay may have an idle cost while avoiding a wake-up gap. More telemetry can improve diagnosis while increasing retention cost and disclosure. A worker split may improve privileges while adding operating overhead. Evaluate each option against the same requirements.

The book's local and Azure experiments should provide the inputs to that decision, not a universal sizing recommendation.

## Separate assurance from a reusable example

A reference application can demonstrate a sound pattern and still require substantial workload qualification. Its synthetic data, controlled simulator and small cohort intentionally simplify reality.

List the simplifications that affect adoption. A real identity provider, business retention policy, backup strategy and provider quota can each change the operating result. Keep those requirements attached to concrete journeys so the review remains actionable.

A disclaimer cannot substitute for correct example behaviour. The sample should still reject wrong-tenant requests, preserve current revisions and avoid known duplicate effects under the failures it claims to teach.

## Connect objectives to an owner

Every accepted service objective needs someone responsible for measurement and response. Oldest pending age is useful only when the team knows which stage it describes and what action follows a threshold crossing.

Likewise, an estimate of monthly cost needs workload assumptions and a person who can revisit it after measured usage appears. A configuration that meets one synthetic cohort can exceed its budget or quota under a different burst.

The readiness review should therefore end with specific decisions, evidence and unresolved work. A catalogue of product names or broad quality adjectives cannot replace that operating agreement.

## Exercise and worked reasoning

Restore a synthetic database snapshot from before O7 completed while keeping the simulator's resource intact. Explain which local records are missing and how an operator discovers the existing effect.

Then review the five-minute illustrative objective. If 94 cases become Ready, four are correctly blocked by evidence and two are unresolved, report all three groups. Decide whether the objective concerns readiness only or acceptable terminal/actionable outcomes. The denominator and labels must be agreed before results are interpreted.

[Book contents](../CONTENTS.md) · [Previous chapter](31-observability-diagnostics-and-operational-recovery.md) · [Next chapter](33-understanding-the-cost-of-application-architecture.md)
