targetScope = 'resourceGroup'

param location string = 'australiaeast'
param prefix string = 'servicemind'
param highAvailability bool = false
param postgresSku string = highAvailability ? 'Standard_D2ds_v5' : 'Standard_B1ms'
@allowed(['Basic', 'Standard'])
param registrySku string = 'Standard'
param postgresAdmin string = 'pilotadmin'
@secure()
param postgresAdminPassword string

var suffix = uniqueString(subscription().id, resourceGroup().id)
var databaseName = 'servicemind'
var keyRingName = 'keyring'
var vnetName = '${prefix}-pilot-vnet'
var postgresName = '${prefix}-${suffix}'

resource network 'Microsoft.Network/virtualNetworks@2024-05-01' = {
  name: vnetName
  location: location
  properties: {
    addressSpace: { addressPrefixes: ['10.42.0.0/16'] }
    subnets: [
      {
        name: 'apps'
        properties: {
          addressPrefix: '10.42.0.0/24'
          delegations: [{ name: 'apps', properties: { serviceName: 'Microsoft.App/environments' } }]
          serviceEndpoints: [{ service: 'Microsoft.Storage' }]
        }
      }
      {
        name: 'postgres'
        properties: {
          addressPrefix: '10.42.1.0/27'
          delegations: [{ name: 'postgres', properties: { serviceName: 'Microsoft.DBforPostgreSQL/flexibleServers' } }]
        }
      }
    ]
  }
}

resource dns 'Microsoft.Network/privateDnsZones@2024-06-01' = {
  name: '${postgresName}.private.postgres.database.azure.com'
  location: 'global'
}

resource dnsLink 'Microsoft.Network/privateDnsZones/virtualNetworkLinks@2024-06-01' = {
  parent: dns
  name: 'pilot'
  location: 'global'
  properties: {
    registrationEnabled: false
    virtualNetwork: { id: network.id }
  }
}

resource postgres 'Microsoft.DBforPostgreSQL/flexibleServers@2024-08-01' = {
  name: postgresName
  location: location
  sku: { name: postgresSku, tier: highAvailability ? 'GeneralPurpose' : 'Burstable' }
  properties: {
    version: '17'
    administratorLogin: postgresAdmin
    administratorLoginPassword: postgresAdminPassword
    storage: { storageSizeGB: 32 }
    backup: { backupRetentionDays: 7, geoRedundantBackup: 'Disabled' }
    highAvailability: { mode: highAvailability ? 'ZoneRedundant' : 'Disabled' }
    network: {
      delegatedSubnetResourceId: network.properties.subnets[1].id
      privateDnsZoneArmResourceId: dns.id
      publicNetworkAccess: 'Disabled'
    }
  }
  dependsOn: [dnsLink]
}

resource database 'Microsoft.DBforPostgreSQL/flexibleServers/databases@2024-08-01' = {
  parent: postgres
  name: databaseName
  properties: { charset: 'UTF8', collation: 'en_US.utf8' }
}

resource environment 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: '${prefix}-pilot'
  location: location
  properties: {
    zoneRedundant: true
    vnetConfiguration: { infrastructureSubnetId: network.properties.subnets[0].id }
    workloadProfiles: [{ name: 'Consumption', workloadProfileType: 'Consumption' }]
  }
}

resource keyStorage 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: 'smkeys${suffix}'
  location: location
  kind: 'StorageV2'
  sku: { name: 'Standard_ZRS' }
  properties: {
    allowBlobPublicAccess: false
    allowSharedKeyAccess: true
    supportsHttpsTrafficOnly: true
    minimumTlsVersion: 'TLS1_2'
    networkAcls: {
      bypass: 'None'
      defaultAction: 'Deny'
      virtualNetworkRules: [{ action: 'Allow', id: network.properties.subnets[0].id }]
    }
  }
}

resource fileService 'Microsoft.Storage/storageAccounts/fileServices@2023-05-01' existing = {
  parent: keyStorage
  name: 'default'
}

resource keyShare 'Microsoft.Storage/storageAccounts/fileServices/shares@2023-05-01' = {
  parent: fileService
  name: keyRingName
}

resource keyRing 'Microsoft.App/managedEnvironments/storages@2024-03-01' = {
  parent: environment
  name: keyRingName
  properties: {
    azureFile: {
      accessMode: 'ReadWrite'
      accountName: keyStorage.name
      accountKey: keyStorage.listKeys().keys[0].value
      shareName: keyShare.name
    }
  }
}

resource registry 'Microsoft.ContainerRegistry/registries@2023-07-01' = {
  name: 'smpilot${suffix}'
  location: location
  sku: { name: registrySku }
  properties: { adminUserEnabled: false }
}

resource vault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: 'smvault${suffix}'
  location: location
  properties: {
    tenantId: tenant().tenantId
    sku: { family: 'A', name: 'standard' }
    enableRbacAuthorization: true
    enablePurgeProtection: true
    softDeleteRetentionInDays: 7
  }
}

resource webIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: '${prefix}-web'
  location: location
}

resource migrationIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: '${prefix}-migration'
  location: location
}

var imagePull = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '7f951dda-4ed3-4680-a7ca-43fe172d538d')
var secretReader = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '4633458b-17de-408a-b874-0445c86b69e6')
resource webRegistryRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(registry.id, webIdentity.id, imagePull)
  scope: registry
  properties: { principalId: webIdentity.properties.principalId, principalType: 'ServicePrincipal', roleDefinitionId: imagePull }
}

resource migrationRegistryRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(registry.id, migrationIdentity.id, imagePull)
  scope: registry
  properties: { principalId: migrationIdentity.properties.principalId, principalType: 'ServicePrincipal', roleDefinitionId: imagePull }
}

// Secret-scoped role assignments are applied after the secrets are created. No application gets vault-wide access.
output keyVaultSecretReaderRoleId string = secretReader
output registryName string = registry.name
output registryServer string = registry.properties.loginServer
output webIdentityId string = webIdentity.id
output webPrincipalId string = webIdentity.properties.principalId
output migrationIdentityId string = migrationIdentity.id
output migrationPrincipalId string = migrationIdentity.properties.principalId
output vaultName string = vault.name
output postgresServer string = postgres.name
output postgresFqdn string = postgres.properties.fullyQualifiedDomainName
output postgresDatabase string = database.name
output environmentName string = environment.name
output keyRingStorageName string = keyRing.name
