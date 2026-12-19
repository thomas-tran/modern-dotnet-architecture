# Azure messaging foundation

Chapter 28 explains this template and its deployment boundary. It provisions a Standard Service Bus namespace, the fulfilment queue, approval and resource-outcome topics, their subscriptions, five user-assigned managed identities and entity-scoped data roles.

The relay can send to the three destinations. Fulfilment receives the queue. Notifications and Timeline receive their own approval subscriptions. The web identity receives resource outcomes through the requests subscription. These assignments do not give the web identity provider-administration authority.

## Compile locally

From the repository root, use Azure CLI with Bicep installed.

```powershell
az bicep build --file infra/azure/messaging.bicep --outfile artifacts/messaging.json
```

Ensure the ignored artifacts directory exists first. Bicep 0.43.8 compiled the supplied template. Compilation checks template construction. It does not establish permission to deploy, runtime identity attachment or data-plane access.

## Review a sandbox deployment

Select a disposable resource group and verify the active subscription before previewing. The deploying identity needs permission to create the resources and assign the specified roles.

```powershell
az account show --query '{subscription:id,name:name,tenant:tenantId}'
az deployment group what-if --resource-group <sandbox-resource-group> --template-file infra/azure/messaging.bicep
```

The namespace uses a resource-group-derived name by default. Names must remain available within Azure's global naming scope. The template disables shared-key authentication and permits the public endpoint in public Azure. Network isolation and sovereign-cloud endpoint mapping require a separate configuration.

No cloud deployment or what-if result is claimed by the local compilation evidence. Review the actual preview before applying it. Service Bus, diagnostics and retained resources can incur charges.

## Complete the application boundary

The template does not create Container Apps, PostgreSQL, a model runner, application authentication, a provider simulator or network-isolation resources. Attach each identity to its intended host, configure its client identity and qualify its actual allowed and denied operations. Role creation can precede effective data-plane access.

The example `deploy.example.yml` is an inactive manual preview workflow. It uses GitHub's OIDC federation with Azure. Before adopting it, configure the federated identity, environment, repository variables and deployment permissions, then copy it to an appropriate workflow path after reviewing action versions and repository policy. It previews infrastructure and does not deploy the complete application.

## Verify after integration

Send M9 through the relay identity, receive it through Fulfilment and verify that Notifications and Timeline independently receive E9. Return a resource outcome to the web recipient. Attempt an unintended receive or send under each identity and require denial.

Keep the infrastructure revision, actual identity IDs and observed results with the release manifest. Follow Chapters 29–30 for diagnosis and recovery. Preserve resources until retained operations and cleanup are reconciled, then remove the disposable sandbox under its owner's teardown procedure.
