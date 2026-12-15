// Recursos base del piloto: registro de imágenes, base de datos, archivos, identidad y entorno.
// Criterio: mínimo costo (oferta gratuita de Azure SQL y réplicas en cero sin uso).
targetScope = 'resourceGroup'

param location string = resourceGroup().location

@description('Usuario administrador de Azure SQL. Solo lo usan las migraciones, nunca la API.')
param sqlAdminLogin string = 'proviemplea_admin'

@secure()
@minLength(16)
param sqlAdminPassword string

var sufijo = uniqueString(subscription().id, resourceGroup().id, location)
var etiquetas = { proyecto: 'proviemplea', entorno: 'piloto' }
var rolAcrPull = '7f951dda-4ed3-4680-a7ca-43fe172d538d'
var rolBlobColaborador = 'ba92f5b4-2d11-453d-a403-e96b0029c9fe'

resource identidad 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: 'id-proviemplea'
  location: location
  tags: etiquetas
}

resource registro 'Microsoft.ContainerRegistry/registries@2023-07-01' = {
  name: 'acrproviemplea${sufijo}'
  location: location
  tags: etiquetas
  sku: { name: 'Basic' }
  properties: { adminUserEnabled: false }
}

resource permisoImagenes 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(registro.id, identidad.id, rolAcrPull)
  scope: registro
  properties: {
    principalId: identidad.properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', rolAcrPull)
  }
}

// Comprobantes y logos: contenedor privado, sin claves de cuenta (solo identidad administrada).
resource almacenamiento 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: 'stprovi${sufijo}'
  location: location
  tags: etiquetas
  kind: 'StorageV2'
  sku: { name: 'Standard_LRS' }
  properties: {
    allowBlobPublicAccess: false
    allowSharedKeyAccess: false
    minimumTlsVersion: 'TLS1_2'
    supportsHttpsTrafficOnly: true
  }
}

resource blobs 'Microsoft.Storage/storageAccounts/blobServices@2023-05-01' = {
  parent: almacenamiento
  name: 'default'
  properties: {
    deleteRetentionPolicy: { enabled: true, days: 7 }
  }
}

resource comprobantes 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-05-01' = {
  parent: blobs
  name: 'comprobantes'
  properties: { publicAccess: 'None' }
}

resource permisoBlobs 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(comprobantes.id, identidad.id, rolBlobColaborador)
  scope: comprobantes
  properties: {
    principalId: identidad.properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', rolBlobColaborador)
  }
}

resource servidorSql 'Microsoft.Sql/servers@2023-08-01' = {
  name: 'sql-proviemplea-${sufijo}'
  location: location
  tags: etiquetas
  properties: {
    administratorLogin: sqlAdminLogin
    administratorLoginPassword: sqlAdminPassword
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
  }
}

// 0.0.0.0 = "servicios de Azure". Container Apps sin red propia no tiene IP de salida fija; una
// red privada tendría costo. Aún se exige usuario y contraseña. Revisar antes de usar datos reales.
resource accesoAzure 'Microsoft.Sql/servers/firewallRules@2023-08-01' = {
  parent: servidorSql
  name: 'ServiciosDeAzure'
  properties: { startIpAddress: '0.0.0.0', endIpAddress: '0.0.0.0' }
}

// Oferta gratuita: se pausa sin uso y, si agota la cuota del mes, queda en pausa sin cobrar.
resource baseDatos 'Microsoft.Sql/servers/databases@2023-08-01' = {
  parent: servidorSql
  name: 'ProviEmpleaDB'
  location: location
  tags: etiquetas
  sku: { name: 'GP_S_Gen5', tier: 'GeneralPurpose', family: 'Gen5', capacity: 2 }
  properties: {
    collation: 'SQL_Latin1_General_CP1_CI_AS'
    maxSizeBytes: 34359738368
    requestedBackupStorageRedundancy: 'Local'
    useFreeLimit: true
    freeLimitExhaustionBehavior: 'AutoPause'
  }
}

resource registros 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: 'log-proviemplea'
  location: location
  tags: etiquetas
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
    workspaceCapping: { dailyQuotaGb: json('0.1') }
  }
}

// Azure for Students admite un solo entorno de Container Apps por suscripción.
resource entorno 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: 'cae-proviemplea'
  location: location
  tags: etiquetas
  properties: {
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: registros.properties.customerId
        sharedKey: registros.listKeys().primarySharedKey
      }
    }
    workloadProfiles: [{ name: 'Consumption', workloadProfileType: 'Consumption' }]
  }
}

output registroNombre string = registro.name
output registroServidor string = registro.properties.loginServer
output sqlServidorNombre string = servidorSql.name
output sqlServidor string = servidorSql.properties.fullyQualifiedDomainName
output apiDominio string = 'proviemplea-api.${entorno.properties.defaultDomain}'
output webDominio string = 'proviemplea.${entorno.properties.defaultDomain}'
