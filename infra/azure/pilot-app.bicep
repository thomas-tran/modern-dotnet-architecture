targetScope = 'resourceGroup'

@description('Workload profiles environment in this resource group with a shared key-ring volume.')
param environmentName string
param location string = resourceGroup().location
param webName string = 'servicemind-pilot'
@description('Immutable registry image reference including @sha256 digest.')
param image string
param registryServer string
param webIdentityId string
param migrationIdentityId string
@description('Azure Files storage name registered in the environment. Use a dedicated key-ring share.')
param keyRingStorageName string
param tenantId string
param browserClientId string
param apiAudience string = browserClientId
@description('Comma-separated client IDs, besides the browser client, whose delegated tokens act as the signed-in person. Tokens from any other client are refused.')
param userClientIds string = ''
@description('Test reviewer object ID used by the equipment workflow.')
param reviewerObjectId string
param browserSecretUri string
param webDatabaseSecretUri string
param migrationDatabaseSecretUri string
@minValue(1)
@maxValue(2)
param minimumReplicas int = 1
@description('Optional fixed HTTPS remediation service origin; leave empty until the provider is qualified.')
param remediationBaseUrl string = ''
@description('Managed identity token scope of the qualified remediation provider, ending in /.default.')
param remediationScope string = ''
@description('Client ID of the user-assigned web identity authorised by the remediation provider.')
param webManagedIdentityClientId string = ''
@description('Comma-separated CMDB identifiers permitted for the VPN recipe.')
param remediationVpnTargets string = ''
@description('Comma-separated CMDB identifiers permitted for the payroll recipe.')
param remediationPayrollTargets string = ''
@description('Explicit CMDB targets qualified for refresh-vpn-session-cache-v1.')
param vpnSessionCacheTargets string = ''
@description('Explicit CMDB targets qualified for reload-vpn-trust-cache-v1.')
param vpnTrustCacheTargets string = ''
@description('Explicit CMDB targets qualified for refresh-payroll-status-cache-v1.')
param payrollStatusCacheTargets string = ''
@description('Explicit CMDB targets qualified for recycle-payroll-status-worker-v1.')
param payrollStatusWorkerTargets string = ''
@description('Enable learned model promotion only after representative pilot calibration and security review.')
param permitLearnedAutomation bool = false
@description('Optional Key Vault secret URI for the Network On-call PagerDuty routing key.')
param networkPagingKeySecretUri string = ''
@description('Optional Key Vault secret URI for the Payroll On-call PagerDuty routing key.')
param payrollPagingKeySecretUri string = ''

resource environment 'Microsoft.App/managedEnvironments@2024-03-01' existing = {
  name: environmentName
}

var publicOrigin = 'https://${webName}.${environment.properties.defaultDomain}'
var sharedEnvironment = [
  { name: 'ServiceMind__Profile', value: 'production' }
  { name: 'ServiceMind__DeskOnly', value: 'true' }
  { name: 'ConnectionStrings__ServiceMind', secretRef: 'database' }
]
var containerResources = {
  cpu: json('0.5')
  memory: '1Gi'
}

resource migration 'Microsoft.App/jobs@2024-03-01' = {
  name: '${webName}-migrate'
  location: location
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${migrationIdentityId}': {} }
  }
  properties: {
    environmentId: environment.id
    workloadProfileName: 'Consumption'
    configuration: {
      triggerType: 'Manual'
      replicaTimeout: 300
      replicaRetryLimit: 0
      manualTriggerConfig: { parallelism: 1, replicaCompletionCount: 1 }
      registries: [{ server: registryServer, identity: migrationIdentityId }]
      secrets: [{ name: 'database', keyVaultUrl: migrationDatabaseSecretUri, identity: migrationIdentityId }]
    }
    template: {
      containers: [{
        name: 'migration'
        image: image
        resources: containerResources
        env: concat(sharedEnvironment, [{ name: 'ServiceMind__Role', value: 'migrate' }])
      }]
    }
  }
}

resource web 'Microsoft.App/containerApps@2024-03-01' = {
  name: webName
  location: location
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${webIdentityId}': {} }
  }
  properties: {
    managedEnvironmentId: environment.id
    workloadProfileName: 'Consumption'
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        targetPort: 8080
        allowInsecure: false
        transport: 'auto'
      }
      registries: [{ server: registryServer, identity: webIdentityId }]
      secrets: concat([
        { name: 'database', keyVaultUrl: webDatabaseSecretUri, identity: webIdentityId }
        { name: 'entra-secret', keyVaultUrl: browserSecretUri, identity: webIdentityId }
      ], empty(networkPagingKeySecretUri) ? [] : [
        { name: 'network-paging-key', keyVaultUrl: networkPagingKeySecretUri, identity: webIdentityId }
      ], empty(payrollPagingKeySecretUri) ? [] : [
        { name: 'payroll-paging-key', keyVaultUrl: payrollPagingKeySecretUri, identity: webIdentityId }
      ])
    }
    template: {
      scale: { minReplicas: minimumReplicas, maxReplicas: 3 }
      volumes: [{
        name: 'key-ring'
        storageType: 'AzureFile'
        storageName: keyRingStorageName
        mountOptions: 'uid=1654,gid=1654,dir_mode=0700,file_mode=0600'
      }]
      containers: [{
        name: 'web'
        image: image
        resources: containerResources
        volumeMounts: [{ volumeName: 'key-ring', mountPath: '/data/keys' }]
        env: concat(sharedEnvironment, [
          { name: 'ServiceMind__Role', value: 'web' }
          { name: 'Identity__TenantId', value: tenantId }
          { name: 'Identity__Audience', value: apiAudience }
          { name: 'Identity__ReviewerObjectId', value: reviewerObjectId }
          { name: 'Identity__BrowserClientId', value: browserClientId }
          { name: 'Identity__UserClientIds', value: userClientIds }
          { name: 'Identity__BrowserClientSecret', secretRef: 'entra-secret' }
          { name: 'Identity__PublicOrigin', value: publicOrigin }
          { name: 'Identity__KeyDirectory', value: '/data/keys' }
          { name: 'Automation__PermitLearnedModel', value: string(permitLearnedAutomation) }
          { name: 'Pilot__DeploymentId', value: uniqueString(resourceGroup().id, webName) }
          { name: 'Pilot__ReleaseDigest', value: last(split(image, '@')) }
        ], empty(remediationBaseUrl) ? [] : [
          { name: 'Remediation__BaseUrl', value: remediationBaseUrl }
          { name: 'Remediation__Scope', value: remediationScope }
          { name: 'ServiceMind__ManagedIdentityClientId', value: webManagedIdentityClientId }
          { name: 'Remediation__AllowedTargets__vpn', value: remediationVpnTargets }
          { name: 'Remediation__AllowedTargets__payroll', value: remediationPayrollTargets }
          { name: 'Remediation__RecipeTargets__refresh-vpn-session-cache-v1', value: vpnSessionCacheTargets }
          { name: 'Remediation__RecipeTargets__reload-vpn-trust-cache-v1', value: vpnTrustCacheTargets }
          { name: 'Remediation__RecipeTargets__refresh-payroll-status-cache-v1', value: payrollStatusCacheTargets }
          { name: 'Remediation__RecipeTargets__recycle-payroll-status-worker-v1', value: payrollStatusWorkerTargets }
        ], empty(networkPagingKeySecretUri) && empty(payrollPagingKeySecretUri) ? [] : [
          { name: 'Paging__Mode', value: 'pagerduty' }
        ], empty(networkPagingKeySecretUri) ? [] : [
          { name: 'Paging__RoutingKeys__network-on-call', secretRef: 'network-paging-key' }
        ], empty(payrollPagingKeySecretUri) ? [] : [
          { name: 'Paging__RoutingKeys__payroll-on-call', secretRef: 'payroll-paging-key' }
        ])
        probes: [
          { type: 'Startup', httpGet: { path: '/health', port: 8080 }, periodSeconds: 3, failureThreshold: 20 }
          { type: 'Liveness', httpGet: { path: '/health', port: 8080 }, periodSeconds: 10, failureThreshold: 3 }
          { type: 'Readiness', httpGet: { path: '/health/ready', port: 8080 }, periodSeconds: 5, failureThreshold: 3 }
        ]
      }]
    }
  }
}

output webUrl string = publicOrigin
output signInCallback string = '${publicOrigin}/signin-oidc'
output jobName string = migration.name
