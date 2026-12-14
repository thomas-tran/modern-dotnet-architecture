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
