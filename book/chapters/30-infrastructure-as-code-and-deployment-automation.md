# Chapter 30. Infrastructure as code and deployment automation

Alex deploys a new worker. The cloud platform reports that it started successfully, but every allocation still waits. The running worker cannot read its queue with the identity it was given. A repeatable deployment needs to capture that permission and test whether the worker can use it.

**Infrastructure as code** describes environment resources in versioned source. **Bicep** is Azure's declarative resource language. A **deployment** applies a desired configuration, while a **migration** changes application data structures. They have related ordering requirements but different effects.

ServiceMind needs repeatable infrastructure so a reader can connect an application revision to the environment where its behaviour was tested. The walkthrough shows how to order resource creation, schema changes and application checks for a deployment you manage.

## Define the deployment inputs

Inputs include subscription, region, environment name, application image revision, resource sizing and identity assignments. Outputs should identify resources and safe connection endpoints. Keep secrets and tokens out of ordinary outputs and logs.

Use immutable image references for evidence where possible. A mutable tag can point to a different application after the experiment. The same principle applies to infrastructure modules and parameter files.

Bicep declares resources and their relationships through Azure Resource Manager. A validated template can still contain inappropriate permissions or sizing, so review the desired result as well as syntax. [Bicep overview](https://learn.microsoft.com/en-us/azure/azure-resource-manager/bicep/overview)

## Separate deployment stages

```mermaid
flowchart LR
    Source[Versioned source and parameters] --> Validate[Validate and review proposed changes]
    Validate --> Infra[Provision resources and identity grants]
    Infra --> Schema[Apply controlled migrations]
    Schema --> Hosts[Start compatible host revisions]
    Hosts --> Verify[Run positive and denied operations]
    Verify --> Record[Save evidence and cleanup inventory]
```

*Figure 30.1. Infrastructure, schema and runtime verification have distinct evidence. A successful resource deployment is only one stage.*

Provisioning a database server does not prove schema readiness. Starting a container does not prove its identity can receive from the intended queue. The verification stage must exercise the operations under the actual workload identities.

## Preview changes before application

A what-if operation previews proposed resource changes for the selected scope. It helps reviewers see additions, modifications and deletions. It does not establish application behaviour or guarantee that every provider effect is fully predicted.

To preview a deployment in your own environment, substitute your Azure resource group, Bicep template and parameter file. Run this command before applying changes.

```shell
az deployment group what-if --resource-group RESOURCE_GROUP --template-file MAIN_FILE --parameters PARAMETERS_FILE
```

Record the reviewed template revision and scope. Apply deployment only in an authorised sandbox with the intended cost boundary. [Bicep what-if](https://learn.microsoft.com/en-us/azure/azure-resource-manager/bicep/deploy-what-if)

## Plan schema compatibility

A release may overlap old and new instances. An additive schema change can allow both versions to run. Removing a column used by the old worker can strand existing jobs during rollout.

Use an expand-and-contract approach when needed: introduce compatible structures, deploy readers/writers that tolerate the transition, migrate data, then retire the old shape after no active version relies on it. The exact migration depends on the schema and stored work.

Sagas and queued messages can outlive several releases. Keep compatible readers for outstanding contract versions and a strategy for process-state upgrades. Successful HTTP smoke tests do not establish compatibility with yesterday's pending operation.

## Walk a first sandbox deployment

```mermaid
sequenceDiagram
    participant O as Operator
    participant D as Deployment pipeline
    participant A as Azure resources
    participant M as Migration step
    participant H as Hosts
    O->>D: Supply reviewed revision and parameters
    D->>A: Provision infrastructure and scoped grants
    D->>M: Apply compatible schema
    M-->>D: Report schema version
    D->>H: Start application revisions
    H->>A: Exercise connections as workload identities
    D-->>O: Functional and denial evidence
```

*Figure 30.2. Each stage records its own success or failure. A host identity must demonstrate its intended operations after provisioning.*

1. **Inventory artifacts.** Require the host images, migration command, infrastructure modules and parameter schema.
2. **Validate inputs.** Check scope, naming, expected SKU assumptions and intended external dependencies.
3. **Preview the resource plan.** Investigate unexpected deletion or broad role assignments.
4. **Provision dependencies.** Record resource identities and safe outputs.
5. **Migrate once under control.** Keep routine runtime privileges narrower than deployment privileges.
6. **Start hosts and verify access.** Run required operations and at least one denied operation per relevant identity.
7. **Run recovery acceptance.** Repeat broker unavailability and subscriber pause scenarios.
8. **Export evidence and clean up.** Inspect resources that remain, including data and telemetry retention.

## Treat rollback as a data question

Reverting the application image does not necessarily undo a schema change or a provider allocation. A rollback plan needs compatible application versions, migration consequences and reconciliation of work already accepted.

If an upgrade introduces a new contract, the old image may reject it after rollback. An old coordinator may also fail to read new persisted state. Plan compatibility before release rather than assuming an image switch reverses the environment.

For a failed migration, preserve diagnostic evidence and identify whether it committed partially or transactionally. Use the migration tool's documented semantics. Avoid an automatic reset of durable business data to make a demo appear healthy.

## Keep deployment evidence reproducible

Save the reviewed parameter set without secrets, template revision, image references, schema version and integration outputs. Those records connect a working environment to the code that created it.

A successful deployment report without application revision can become ambiguous after a mutable image tag changes. A screenshot of a resource page proves less than a reproducible inventory plus workload tests under the intended identities.

Record cleanup too. Resource deletion can leave retained logs, storage, registry artifacts or separately created dependencies. The teardown owner needs an inventory of what was created and what intentionally remains.

## Treat failed rollout as an operating scenario

Suppose infrastructure provisioning succeeds, migration succeeds and one worker revision fails to start. The application may already accept approvals that create work the missing worker must eventually handle.

The deployment policy must decide whether to leave intake available, roll back compatible code or repair forward. The choice depends on durability, backlog objectives and contract compatibility. A pipeline's red status is the beginning of that decision, not a complete application state.

Rehearse the failure with synthetic work. Confirm that restoring a compatible worker discovers existing obligations and does not require manually approving the same cases again.

## Explain declarative deployment and its limits

A declarative template describes the desired resources and configuration. The platform determines the operations needed to reconcile that declaration with the selected environment. The template is therefore a reviewable record of intended infrastructure.

Declarative deployment is often described as idempotent when repeating the same desired state does not intentionally create unrelated resources. That property does not make the entire release a transaction. One resource can be created before a later operation fails. A data migration can commit changes that an image rollback cannot undo.

A **parameter** supplies an environment-specific input. A **module** groups a reusable infrastructure declaration. An **output** exposes a resulting value to another stage. Keep each one's purpose narrow. A parameter for an image revision is appropriate. A secret copied into ordinary output is an avoidable disclosure.

## Design a release manifest

A **release manifest** associates the artifacts that must be understood together. For this application, it should identify the web and worker images, database schema, supported message contracts, infrastructure revision and configuration shape.

The manifest helps answer an important rollback question. Can the previous worker understand the work the current web host has already accepted? An image tag alone cannot answer it. Compatibility applies to retained messages and process state as well as live endpoints.

Do not embed private keys or connection secrets in the manifest. Record secret references and the workload identities expected to resolve them. Evidence should be shareable enough to diagnose a synthetic deployment without granting access to its resources.

## Work an expand-and-contract migration

Assume a new consumer needs a classified failure reason on allocation jobs. An **expand-and-contract migration** first introduces a compatible shape, then moves readers and writers, and finally removes the obsolete representation when it is safe.

1. **Expand the schema.** Add the new field with a documented representation for existing records.
2. **Deploy tolerant readers.** They handle old jobs without inventing a reason that was never recorded.
3. **Deploy the new writer.** It populates the field for new attempts while compatible old readers can continue.
4. **Backfill only supported facts.** Derive reasons from trustworthy retained evidence or mark them unknown.
5. **Drain or migrate old work.** Verify which application revisions and job formats remain active.
6. **Contract the schema later.** Remove obsolete fields only after no supported process relies on them.

A blanket default such as ProviderRefused would change the meaning of old uncertain jobs. Unknown historical data should remain unknown unless evidence establishes it.

## Stop safely after a partial release

Suppose provisioning and migration succeed, but Fulfilment cannot receive messages under its new identity. The release has created real state. Reverting the web image can be safe only if that image understands the current schema and retained contracts.

The operator can pause intake when the backlog or compatibility risk requires it, repair the narrow grant, or restore a compatible worker. The decision should follow a rehearsed policy. Resetting the database to make the deployment green would discard accepted obligations.

A useful deployment report therefore contains the stage reached, created resources, schema version, running revisions and accepted work during the failure. The report also identifies the next owner. A failed pipeline is a signal to investigate those records.

A preview tells you what Azure expects to change. Use the release manifest to identify what actually ran, then verify permitted operations, deliberate denials and recovery under the deployed workload identities.

## Exercise and worked reasoning

A parameter change accidentally gives the web identity permission to provision resources. Functional tests still pass. Which check finds the regression? A denied-operation test performed as the web identity establishes the intended privilege boundary.

Then simulate an application rollback with outstanding version-2 messages. Require either compatible handlers or a controlled drain/translation plan. Write the acceptance case before calling the deployment repeatable. The next chapter gives operators the evidence needed when one stage fails.

[Book contents](../CONTENTS.md) · [Previous chapter](29-mapping-the-reference-architecture-to-azure.md) · [Next chapter](31-observability-diagnostics-and-operational-recovery.md)
