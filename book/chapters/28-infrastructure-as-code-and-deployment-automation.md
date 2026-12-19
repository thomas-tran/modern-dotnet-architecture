# Chapter 28. Infrastructure as code and deployment automation

The topology in Chapter 27 assigns Timeline its own subscription and receive identity. Alex creates the subscription manually, deploys a worker and sees the process start. It still cannot read messages because its role assignment was omitted.

A repeatable release must describe that relationship as carefully as the container image. **Infrastructure as code** records desired resources and configuration in versioned source. **Bicep** is Azure's declarative resource language. A **deployment** applies resource configuration. A migration, as Chapter 5 introduced it, changes application data structures. They belong to one release but do not form one atomic transaction.

This chapter supplies a concrete messaging foundation and follows a compatible application rollout around it. The template can be compiled locally. Applying it creates Azure resources and is a separate sandbox exercise.

## Define the release inputs and its first boundary

The companion file `infra/azure/messaging.bicep` creates a Service Bus namespace, directed fulfilment queue, approval subscriptions, outcome subscription and five user-assigned identities. It grants explicit send and receive scopes.

It does not create Container Apps, PostgreSQL, authentication-provider configuration or the provider simulator. Those hosts and data stores must be deployed and configured before the end-to-end walkthrough can run. This separation makes the first declaration small enough to inspect completely.

For a sandbox in public Azure, the template deliberately keeps the namespace's public endpoint enabled. It also disables shared-key authentication. A production private-network design needs its own configuration and tests.

```bicep
targetScope = 'resourceGroup'

param location string = resourceGroup().location
param namespaceName string = 'sm-${uniqueString(resourceGroup().id)}'

var senderRole = subscriptionResourceId(
  'Microsoft.Authorization/roleDefinitions', '69a216fc-b8fb-44d8-bc22-1f3c2cd27a39')
var receiverRole = subscriptionResourceId(
  'Microsoft.Authorization/roleDefinitions', '4f6d3b9b-027b-4f4c-9142-0e5a2a2247e0')

resource identities 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = [
  for name in ['web', 'relay', 'fulfilment', 'notifications', 'timeline']: {
    name: '${namespaceName}-${name}'
    location: location
  }
]

resource messaging 'Microsoft.ServiceBus/namespaces@2024-01-01' = {
  name: namespaceName
  location: location
  sku: { name: 'Standard', tier: 'Standard' }
  properties: {
    disableLocalAuth: true
    minimumTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
  }
}

resource allocation 'Microsoft.ServiceBus/namespaces/queues@2024-01-01' = {
  parent: messaging
  name: 'fulfilment'
  properties: {
    lockDuration: 'PT1M'
    maxDeliveryCount: 5
  }
}

resource approvals 'Microsoft.ServiceBus/namespaces/topics@2024-01-01' = {
  parent: messaging
  name: 'approvals'
  properties: {}
}

resource outcomes 'Microsoft.ServiceBus/namespaces/topics@2024-01-01' = {
  parent: messaging
  name: 'resource-outcomes'
  properties: {}
}

resource requestsOutcomes 'Microsoft.ServiceBus/namespaces/topics/subscriptions@2024-01-01' = {
  parent: outcomes
  name: 'requests'
  properties: {
    lockDuration: 'PT1M'
    maxDeliveryCount: 5
  }
}

resource observers 'Microsoft.ServiceBus/namespaces/topics/subscriptions@2024-01-01' = [
  for name in ['notifications', 'timeline']: {
    parent: approvals
    name: name
    properties: {
      lockDuration: 'PT1M'
      maxDeliveryCount: 5
    }
  }
]

resource relaySendQueue 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(allocation.id, identities[1].id, senderRole)
  scope: allocation
  properties: {
    principalId: identities[1].properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: senderRole
  }
}

resource relaySendTopic 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(approvals.id, identities[1].id, senderRole)
  scope: approvals
  properties: {
    principalId: identities[1].properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: senderRole
  }
}

resource relaySendOutcomes 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(outcomes.id, identities[1].id, senderRole)
  scope: outcomes
  properties: {
    principalId: identities[1].properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: senderRole
  }
}

resource requestsReceive 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(requestsOutcomes.id, identities[0].id, receiverRole)
  scope: requestsOutcomes
  properties: {
    principalId: identities[0].properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: receiverRole
  }
}

resource allocationReceive 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(allocation.id, identities[2].id, receiverRole)
  scope: allocation
  properties: {
    principalId: identities[2].properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: receiverRole
  }
}

resource observerReceive 'Microsoft.Authorization/roleAssignments@2022-04-01' = [
  for (name, index) in ['notifications', 'timeline']: {
    name: guid(observers[index].id, identities[index + 3].id, receiverRole)
    scope: observers[index]
    properties: {
      principalId: identities[index + 3].properties.principalId
      principalType: 'ServicePrincipal'
      roleDefinitionId: receiverRole
    }
  }
]

output namespaceId string = messaging.id
output namespaceHost string = '${messaging.name}.servicebus.windows.net'
output identityIds array = [for (name, index) in ['web', 'relay', 'fulfilment', 'notifications', 'timeline']: {
  name: name
  resourceId: identities[index].id
  clientId: identities[index].properties.clientId
}]
```

The [companion template](../../infra/azure/messaging.bicep) contains the same source. It uses Azure's built-in sender and receiver role definitions at entity scopes. Those roles do not authorise application review or provider administration. [Service Bus data roles](https://learn.microsoft.com/azure/role-based-access-control/built-in-roles/integration)

Sinew 1.0.0's Service Bus transport checks every entity at start-up by default, and that check needs the Azure Service Bus Data Owner role. The companion worker sets `Topology = ServiceBusTopologyMode.ExistingUnchecked`, so the sender and receiver roles are enough. A missing entity then shows at the first send or receive.

## Read the declaration as an ownership decision

Work through the file from resources to grants.

1. **Choose scope and location.** The deployment targets one resource group. Its namespace name is deterministic for that group.
2. **Create the runtime identities.** Web, relay, Fulfilment, Notifications and Timeline have separately addressable identities. Attaching them to hosts is a later host-deployment step.
3. **Create the directed and observed paths.** The fulfilment queue distributes work. The approvals topic has separate observer subscriptions. Resource outcomes return to Requests.
4. **Grant the relay send access.** It can publish the outgoing paths assigned to it. It does not receive subscriber work.
5. **Grant each receiver its destination.** Fulfilment receives the queue. Each observer receives its own subscription. The web identity, which serves Requests, receives resource outcomes.
6. **Return safe configuration.** Resource IDs, client IDs and endpoint names are configuration facts. No connection secret is emitted.

The one-minute lock and five-delivery settings are teaching configuration. They are not a workload recovery objective. A rejected or exhausted delivery needs the consumer and dead-letter/quarantine policy developed in Chapter 29. Configure retention against the actual supported recovery window.

The web identity has no Service Bus sender role in this template. Requests creates outgoing work in its database transaction and the relay publishes it. Testing a direct send denial under the web identity can reveal an accidental broad grant.

## Compile locally, then preview a selected sandbox

Use **Azure CLI**, the command-line tool invoked as `az`, with Bicep installed. Check `az version` and `az bicep version` before the exercise. From the repository root, create the output directory and compile in PowerShell without creating cloud resources.

```powershell
New-Item -ItemType Directory -Force artifacts | Out-Null
az bicep build --file infra/azure/messaging.bicep --outfile artifacts/messaging.json
```

The listing compiles with Bicep 0.43.8. Successful compilation establishes syntax and resource-type interpretation for that tool. It does not establish region availability, the deployment identity's permissions or runtime access.

For the cloud exercise, sign in with a deployment identity authorised for the selected resource group and its role assignments. Use a dedicated sandbox and inspect the active subscription before applying resources.

```powershell
$resourceGroup = Read-Host 'Existing sandbox resource group'
az account show --query '{subscription:id,tenant:tenantId}' --output json
az group show --name $resourceGroup --query '{name:name,location:location}'
az deployment group what-if --resource-group $resourceGroup --template-file infra/azure/messaging.bicep
```

The selected resource group must already exist in the intended subscription and location. Stop after the preview and inspect its resource and permission changes. If the selected scope and changes are correct for your sandbox, the following separate command applies them and can incur charges.

```powershell
az deployment group create --resource-group $resourceGroup --template-file infra/azure/messaging.bicep
```

The preview describes proposed resource changes. It does not exercise a worker or make the release an all-or-nothing transaction. [Bicep what-if](https://learn.microsoft.com/azure/azure-resource-manager/bicep/deploy-what-if)

After deployment, record outputs and attach the correct identities to the host roles. The companion's worker cannot take them as it stands, because one process runs the relay and every consumer, including the Requests consumer that the template grants to the web identity. Split it into the template's roles first. One identity holding every grant would remove the denials that Chapter 27's tests check. Allow for the actual permission propagation observed in the sandbox. Verify a send and receive under those identities and test a prohibited operation. Success under the deployment account does not prove runtime identity access. Compare the deployment output with those allowed and denied tests, and explain what each proves.

## Automate the preview with a federated identity

**Federation** lets the pipeline authenticate with a short-lived **OpenID Connect (OIDC)** token from an accepted identity relationship, instead of a stored long-lived client secret. The Azure identity must trust the intended repository and execution context. The pipeline's token permission alone does not grant Azure access. [Azure Login with OpenID Connect](https://learn.microsoft.com/azure/developer/github/connect-from-azure-openid-connect)

The companion `infra/azure/deploy.example.yml` is an example to adapt, rather than an automatically activated repository workflow. GitHub runs it only after you copy it into `.github/workflows/`. Configure its sandbox environment and identity variables before using it. A federated identity credential on the Azure deployment identity must accept the actual issuer, audience and subject claims for the intended repository and `servicemind-sandbox` environment. Use the subject claims generated by your repository's configured policy; repository and environment labels alone do not establish trust.

This deployment identity is separate from the five runtime identities in the template. Give it the resource and role-assignment permissions needed for the reviewed deployment scope, then test the runtime identities independently.

| Workflow variable | Value supplied by the sandbox owner |
| --- | --- |
| AZURE_CLIENT_ID | Client ID of the application or managed identity used for deployment |
| AZURE_TENANT_ID | Microsoft Entra directory tenant ID |
| AZURE_SUBSCRIPTION_ID | Subscription containing the selected sandbox |
| AZURE_RESOURCE_GROUP | Existing sandbox resource-group name |

Set these as GitHub environment variables for `servicemind-sandbox`. They are identifiers, not client secrets. `workflow_dispatch` makes the adapted workflow manually invocable; `id-token: write` permits requesting the OIDC token. Neither setting supplies Azure permissions by itself. [GitHub OIDC claims](https://docs.github.com/en/actions/reference/security/oidc)

```yaml
name: Preview ServiceMind messaging
on:
  workflow_dispatch:
permissions:
  contents: read
  id-token: write
jobs:
  preview:
    runs-on: ubuntu-latest
    environment: servicemind-sandbox
    steps:
      - uses: actions/checkout@v7
      - uses: azure/login@v3
        with:
          client-id: ${{ vars.AZURE_CLIENT_ID }}
          tenant-id: ${{ vars.AZURE_TENANT_ID }}
          subscription-id: ${{ vars.AZURE_SUBSCRIPTION_ID }}
      - name: Compile the template
        run: az bicep build --file infra/azure/messaging.bicep
      - name: Preview the selected resource group
        env:
          RESOURCE_GROUP: ${{ vars.AZURE_RESOURCE_GROUP }}
        run: >
          az deployment group what-if
          --resource-group "$RESOURCE_GROUP"
          --template-file infra/azure/messaging.bicep
```

The job compiles and previews. A later apply stage should use the reviewed source and intended scope, then retain deployment outputs and test results. Freeze the chosen action revisions and application artefacts for a release record.

Keep provisioning rights separate from routine runtime. Creating a role assignment is a deployment operation. Receiving an allocation command is a worker operation. A missing receive grant should not be repaired by giving every host resource-owner privileges.

## Roll out a schema change while work remains

Suppose a new worker records a classified failure reason on allocation jobs. Old jobs have no such reason. A deployment can overlap old and new application instances, so immediately requiring a non-null reason would break valid retained work.

An **expand-and-contract migration** introduces a compatible representation, moves readers and writers, then removes obsolete structure after it is no longer needed. Figure 28.1 orders those steps.

```mermaid
flowchart TB
    accTitle: Figure 28.1
    accDescr: Add the optional reason field first. Update readers to handle an unknown value, then deploy writers that supply a reason. Backfill only supported historical facts. Check the running versions and stored jobs before removing the old representation.
    Expand[Add optional classified reason] --> Readers[Deploy readers that understand unknown]
    Readers --> Writers[Deploy writers that record a reason]
    Writers --> Backfill[Backfill only supported historical facts]
    Backfill --> Inspect[Check active versions and retained jobs]
    Inspect --> Contract[Remove obsolete representation when compatible]
```

*Figure 28.1. Schema evolution preserves both running versions and stored work. Unknown historical reasons remain unknown.*

Do not backfill every old job as `ProviderRefused`. A timed-out attempt may have succeeded. Inventing a reason changes the meaning of history.

A **release manifest** associates web and worker image digests, infrastructure revision, schema version, supported message contracts and configuration shape. A digest identifies immutable image content. A mutable tag can point to something else later.

The manifest answers a rollback question that an image name cannot. Can the previous worker read the jobs and messages the current web host has already accepted?

## Recover from a partially applied release

The infrastructure and migration succeed. The new worker fails to receive because its host uses the wrong identity. Requests has already accepted more decisions. Figure 28.2 shows where the release stops.

```mermaid
sequenceDiagram
    accTitle: Figure 28.2
    accDescr: A release creates infrastructure and grants, expands the schema and starts a worker. The worker's real identity receives a denial. The operator keeps that evidence, corrects access or uses a compatible image, and resumes the retained operations.
    participant O as Operator
    participant P as Release pipeline
    participant I as Infrastructure
    participant D as Database migration
    participant W as Worker
    O->>P: Select manifest and sandbox
    P->>I: Apply entities and scoped grants
    P->>D: Apply compatible expansion
    P->>W: Start selected worker image
    W-->>P: Receive denied under actual identity
    P-->>O: Retain failed-stage evidence
    O->>W: Correct identity or select compatible prior worker
    W->>W: Resume original retained operations
```

*Figure 28.2. The release can stop after some stages commit. Recovery must preserve work already accepted under that deployed combination.*

1. **Locate the failed stage.** Record actual image, identity, schema and contract versions.
2. **Account for accepted obligations.** Confirm the decisions, receipts and original outgoing work that must survive.
3. **Choose a compatible recovery.** Correct the narrow identity configuration or run a prior worker that can read the retained shape.
4. **Avoid a destructive shortcut.** Reverting an image cannot undo a committed schema change or remove a provider resource.
5. **Prove continuation.** Observe the original operation identities through processing and reconciliation.
6. **Retest the intended denial.** The web identity should still lack unrelated provider and broker authority.
7. **Record what ran.** Preserve the selected manifest, failed stage, repair and observed outcomes.

If old code cannot read the new state, an image rollback is not a valid recovery. Keep the forward path compatible and repair it under the chosen operating policy. Pause intake where continuing accepted work would exceed the adopted service or retention limits.

### Exercise the rollback boundary

A previous worker reads only job format 1. The outgoing worker has already saved a format-2 job. On paper, roll back the image and leave the database exactly as it was. The old process can start, report healthy and still fail on the first owed job. Before reopening intake, identify a compatible reader or an explicit translation for that job. Preserve its operation identity through the repair so Oliver can reconcile it with any attempt already made.

## Run, expect, break

**Run.** From the repository root, compile the template to standard output and read three facts from it. Nothing is written to disk or sent to Azure.

```powershell
$template = az bicep build --file infra/azure/messaging.bicep --stdout | ConvertFrom-Json
$template.metadata._generator.version
$template.resources | Group-Object type -NoElement
$template.outputs.PSObject.Properties.Name
```

**Expect.** PowerShell prints the version of the Bicep compiler that generated the template, `0.43.8.12551` with Bicep 0.43.8, then a count per resource type that includes `6 Microsoft.Authorization/roleAssignments`. A loop counts once, so the five identities show as `1 Microsoft.ManagedIdentity/userAssignedIdentities`, and the six role-assignment declarations include one loop for the Notifications and Timeline grants. The outputs are `namespaceId`, `namespaceHost` and `identityIds`, so no key or connection string leaves the template.

**Break.** In a copy of the template, delete `roleDefinitionId: receiverRole` from the `observerReceive` block and build the copy the same way. Bicep prints `Warning BCP035` for a declaration `missing the following required properties: "roleDefinitionId"`, still writes the template and exits with code 0. Compilation flags a malformed grant only as a warning, and it says nothing about a grant that is missing: delete the whole `observerReceive` block and the build is silent. That is Alex's opening problem, and only the allowed and denied receive test can find it.

The template and the release manifest now record what a release changed. Chapter 29, *Observability, diagnostics and operational recovery*, starts from those records and asks Oliver to diagnose one stalled case.

[Book contents](../CONTENTS.md) · [Previous chapter](27-mapping-the-reference-architecture-to-azure.md) · [Next chapter](29-observability-diagnostics-and-operational-recovery.md)
