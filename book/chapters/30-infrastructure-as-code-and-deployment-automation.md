# Chapter 30. Infrastructure as code and deployment automation

**Manuscript draft · Proposed design and exercise**

A successful local container run says little about whether an Azure worker has the right identity or whether a database is reachable from its network. A sandbox deployment should make those assumptions visible and repeatable.

## The design

Infrastructure as code defines the inputs and resources needed to establish an environment. For this book, Bicep should describe the resource group deployment, Container Apps, Azure Database for PostgreSQL, Service Bus and telemetry. Keep the provider simulator enabled in the first cloud exercise. Use distinct identities so the test can prove the web host cannot administer a provider.

Plan how migrations run, how services start and which settings are environmental. Avoid copying developer configuration into the container. Secrets live at the deployment boundary. Keep credentials out of deployment outputs and logs.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Operator
    participant B as Infrastructure deployment
    participant C as Identity service
    participant D as App and worker
    participant E as Azure resources
    A->>B: Deploy disposable sandbox
    B->>C: Assign resource-scoped identities
    B->>E: Provision database, broker and telemetry
    B->>D: Start images with environment settings
    D->>C: Obtain workload tokens
    D->>E: Exercise permitted operations
    A->>B: Tear down and verify removal
```

*Figure 30.1. The template establishes resources and access. Runtime identities exercise their specific permissions independently.*

## Walk through the steps

1. **Prepare the environment.** Choose approved subscription, region, test boundary, cost controls and teardown owner. Use a unique environment name. Review the estimated cost and what continues charging between runs.

2. **Preview the resource changes.** Inspect the deployment plan. Check networking, identity assignments, expected SKU assumptions and who can modify the configuration.

3. **Run migrations once.** Define an explicit, repeatable migration step with narrower permissions for routine application runtime. Record schema version and expected startup order.

4. **Verify access per component.** Confirm required connections under each workload identity. Remove a required grant and observe a clear failure. Assert unrelated operations remain denied.

5. **Preserve evidence and clean up.** Record resource types, application revision, integration results and cleanup outcome. Verify which resources and logs remain billable.

### Sketch permissions before writing Bicep

In the first sandbox, the API may write the request and assigned outbox rows. The relay may claim those rows and send to the intended broker destination. Fulfilment may receive from its command queue and write its own state. The simulator requires no provider administration access. Record the permissions as separate assertions. If the API can provision resources directly, the deployment has collapsed a meaningful boundary even when every functional test passes. Replace broad development roles with resource-scoped roles and verify them in the cloud exercise.

## Exercise and expected evidence

Write an inventory that assigns web, relay and worker the minimum roles for their intended action. In the future lab, repeat the local broker-recovery test against the real namespace and preserve the resulting timeline. Remove the environment and verify cleanup rather than assuming the deployment tool deleted all resources.

## Trade-offs and limits

Provisioning a sandbox establishes behaviour for the tested region, configuration and identities. Private access, backups, recovery objectives, quotas and operational permissions need workload-specific design. The book should pin the actual commands and versions only once the environment is implemented and tested.

## Carry the decision forward

Chapter 31 turns a provisioned environment into an operable system by tracing and recovering a single failed request.

[Book contents](../CONTENTS.md) · [Previous · 29. Mapping the reference architecture to Azure](29-mapping-the-reference-architecture-to-azure.md) · [Next · 31. Observability, diagnostics and operational recovery](31-observability-diagnostics-and-operational-recovery.md)
