// API y web del piloto. Requiere base.bicep desplegado y las imágenes publicadas en el registro.
targetScope = 'resourceGroup'

param location string = resourceGroup().location

@description('Etiqueta de las imágenes publicadas (commit).')
param version string

param appDbUser string

@secure()
@minLength(16)
param appDbPassword string

@secure()
@minLength(32)
param jwtKey string

@secure()
@description('Primer administrador OMIL. Vacío una vez creado.')
param adminEmail string

@secure()
param adminPassword string

@secure()
param adminRun string

param adminNombre string = 'Administrador OMIL'

var sufijo = uniqueString(subscription().id, resourceGroup().id, location)
var etiquetas = { proyecto: 'proviemplea', entorno: 'piloto' }
var apiDominio = 'proviemplea-api.${entorno.properties.defaultDomain}'
var webOrigen = 'https://proviemplea.${entorno.properties.defaultDomain}'
var crearAdmin = !empty(adminEmail) && !empty(adminPassword)
var conexion = 'Server=tcp:${servidorSql.properties.fullyQualifiedDomainName},1433;Database=ProviEmpleaDB;User Id=${appDbUser};Password=${appDbPassword};Encrypt=True;TrustServerCertificate=False;Connect Timeout=60;'

resource entorno 'Microsoft.App/managedEnvironments@2024-03-01' existing = { name: 'cae-proviemplea' }
resource identidad 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' existing = { name: 'id-proviemplea' }
resource registro 'Microsoft.ContainerRegistry/registries@2023-07-01' existing = { name: 'acrproviemplea${sufijo}' }
resource almacenamiento 'Microsoft.Storage/storageAccounts@2023-05-01' existing = { name: 'stprovi${sufijo}' }
resource servidorSql 'Microsoft.Sql/servers@2023-08-01' existing = { name: 'sql-proviemplea-${sufijo}' }

resource api 'Microsoft.App/containerApps@2024-03-01' = {
  name: 'proviemplea-api'
  location: location
  tags: etiquetas
  identity: { type: 'UserAssigned', userAssignedIdentities: { '${identidad.id}': {} } }
  properties: {
    managedEnvironmentId: entorno.id
    workloadProfileName: 'Consumption'
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: { external: true, targetPort: 8080, transport: 'auto', allowInsecure: false }
      registries: [{ server: registro.properties.loginServer, identity: identidad.id }]
      secrets: concat([
        { name: 'conexion-bd', value: conexion }
        { name: 'jwt-key', value: jwtKey }
      ], crearAdmin ? [
        { name: 'admin-email', value: adminEmail }
        { name: 'admin-password', value: adminPassword }
        { name: 'admin-run', value: adminRun }
      ] : [])
    }
    template: {
      containers: [
        {
          name: 'api'
          image: '${registro.properties.loginServer}/proviemplea-api:${version}'
          resources: { cpu: json('0.5'), memory: '1Gi' }
          env: concat([
            // Staging: datos ficticios y textos de privacidad provisionales. Production los exige aprobados.
            { name: 'ASPNETCORE_ENVIRONMENT', value: 'Staging' }
            // IP real del cliente detrás del ingress: la usa el límite de intentos de login.
            { name: 'ASPNETCORE_FORWARDEDHEADERS_ENABLED', value: 'true' }
            { name: 'AllowedHosts', value: apiDominio }
            { name: 'Cors__AllowedOrigins__0', value: webOrigen }
            { name: 'ConnectionStrings__DefaultConnection', secretRef: 'conexion-bd' }
            { name: 'Jwt__Key', secretRef: 'jwt-key' }
            { name: 'Almacenamiento__Proveedor', value: 'AzureBlob' }
            { name: 'Almacenamiento__BlobServiceUri', value: almacenamiento.properties.primaryEndpoints.blob }
            { name: 'Almacenamiento__BlobContenedor', value: 'comprobantes' }
            { name: 'AZURE_CLIENT_ID', value: identidad.properties.clientId }
          ], crearAdmin ? [
            { name: 'AdminInicial__Email', secretRef: 'admin-email' }
            { name: 'AdminInicial__Password', secretRef: 'admin-password' }
            { name: 'AdminInicial__Run', secretRef: 'admin-run' }
            { name: 'AdminInicial__NombreCompleto', value: adminNombre }
          ] : [])
        }
      ]
      // Una sola réplica: el límite de intentos de login se guarda en memoria.
      scale: { minReplicas: 0, maxReplicas: 1 }
    }
  }
}

resource web 'Microsoft.App/containerApps@2024-03-01' = {
  name: 'proviemplea'
  location: location
  tags: etiquetas
  identity: { type: 'UserAssigned', userAssignedIdentities: { '${identidad.id}': {} } }
  properties: {
    managedEnvironmentId: entorno.id
    workloadProfileName: 'Consumption'
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: { external: true, targetPort: 8080, transport: 'auto', allowInsecure: false }
      registries: [{ server: registro.properties.loginServer, identity: identidad.id }]
    }
    template: {
      containers: [
        {
          name: 'web'
          image: '${registro.properties.loginServer}/proviemplea-web:${version}'
          resources: { cpu: json('0.25'), memory: '0.5Gi' }
          env: [{ name: 'API_ORIGIN', value: 'https://${apiDominio}' }]
        }
      ]
      scale: { minReplicas: 0, maxReplicas: 1 }
    }
  }
}

output apiUrl string = 'https://${api.properties.configuration.ingress.fqdn}'
output webUrl string = 'https://${web.properties.configuration.ingress.fqdn}'
