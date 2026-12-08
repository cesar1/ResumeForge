// ResumeForge infrastructure: everything the app needs in one resource group, sized to Azure's free tiers.
// Deployed by the pipeline (azure-pipelines.yml, Deploy stage); see docs/deployment.md.
//
// No secrets live here or in app settings: the app reaches SQL and Key Vault with a managed identity,
// SQL accepts Microsoft Entra sign-ins only, and the Anthropic key is added to Key Vault by hand.

targetScope = 'resourceGroup'

// West US 3 because West US 2 (the resource group's region) stopped accepting new Azure SQL servers.
// The app and database stay in one region so every query is local.
@description('Azure region for every resource.')
param location string = 'westus3'

@description('Short name used in resource names.')
@maxLength(12)
param appName string = 'resumeforge'

@description('App Service plan size. F1 is free (60 CPU minutes a day, no SLA); B1 is the smallest paid size.')
@allowed(['F1', 'B1'])
param appServiceSku string = 'F1'

@description('Display name of the Microsoft Entra group (or user) that administers the SQL server.')
param sqlAdminName string

@description('Object ID of that group or user.')
param sqlAdminObjectId string

@description('Kind of principal the SQL admin is.')
@allowed(['Group', 'User', 'Application'])
param sqlAdminPrincipalType string = 'Group'

// Globally unique names (web app, SQL server and Key Vault names are public DNS names). The region is part
// of the suffix because Azure can hold a name in its old region after a failed create, which blocked moving
// from West US 2 to West US 3; with the region in the name, a move never collides with what it left behind.
var suffix = uniqueString(resourceGroup().id, location)
var webAppName = '${appName}-${suffix}'
var sqlServerName = '${appName}-sql-${suffix}'
var databaseName = appName
var keyVaultName = take('kv-${appName}-${suffix}', 24)

// Built-in role: read secret values (and nothing else) from a Key Vault.
var keyVaultSecretsUserRoleId = '4633458b-17de-408a-b874-0445c86b69e6'

// ---------- Monitoring ----------

resource logs 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: '${appName}-logs-${suffix}'
  location: location
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
    workspaceCapping: { dailyQuotaGb: json('0.1') } // hard cap: a runaway log loop can't run up a bill
  }
}

resource appInsights 'Microsoft.Insights/components@2020-02-02' = {
  name: '${appName}-ai-${suffix}'
  location: location
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: logs.id
  }
}

// ---------- Identity ----------

// User-assigned rather than system-assigned because its client ID is known here: the pipeline creates the
// app's database user from it (WITH SID), which needs no directory lookup and so no Microsoft Graph
// permissions for the SQL server or the pipeline.
resource appIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: '${appName}-id-${suffix}'
  location: location
}

// ---------- Secrets ----------

resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: keyVaultName
  location: location
  properties: {
    tenantId: subscription().tenantId
    sku: { family: 'A', name: 'standard' }
    enableRbacAuthorization: true // access by Azure role, not legacy access policies
    enableSoftDelete: true
    softDeleteRetentionInDays: 7
  }
}

resource webAppReadsSecrets 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(keyVault.id, appIdentity.id, keyVaultSecretsUserRoleId)
  scope: keyVault
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultSecretsUserRoleId)
    principalId: appIdentity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

// ---------- Database ----------

resource sqlServer 'Microsoft.Sql/servers@2023-08-01-preview' = {
  name: sqlServerName
  location: location
  properties: {
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled' // free tiers have no private networking; Entra-only sign-in guards access
    administrators: {
      administratorType: 'ActiveDirectory'
      azureADOnlyAuthentication: true // no SQL logins or passwords at all
      login: sqlAdminName
      sid: sqlAdminObjectId
      principalType: sqlAdminPrincipalType
      tenantId: subscription().tenantId
    }
  }
}

// Lets Azure services (the web app, pipeline agents) connect. They still need an Entra identity with access.
resource allowAzureServices 'Microsoft.Sql/servers/firewallRules@2023-08-01-preview' = {
  parent: sqlServer
  name: 'AllowAllWindowsAzureIps'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

// Azure SQL free offer: 100,000 vCore-seconds and 32 GB per month at no cost. At the limit the database
// pauses until next month instead of billing, so it can never cost money.
resource database 'Microsoft.Sql/servers/databases@2023-08-01-preview' = {
  parent: sqlServer
  name: databaseName
  location: location
  sku: {
    name: 'GP_S_Gen5'
    tier: 'GeneralPurpose'
    family: 'Gen5'
    capacity: 2
  }
  properties: {
    useFreeLimit: true
    freeLimitExhaustionBehavior: 'AutoPause'
    autoPauseDelay: 60 // minutes idle before pausing (the minimum)
    minCapacity: json('0.5')
    maxSizeBytes: 34359738368 // 32 GB, the free limit
    requestedBackupStorageRedundancy: 'Local'
    zoneRedundant: false
  }
}

// ---------- Web app ----------

resource plan 'Microsoft.Web/serverfarms@2023-12-01' = {
  name: '${appName}-plan-${suffix}'
  location: location
  kind: 'linux'
  sku: { name: appServiceSku }
  properties: {
    reserved: true // Linux
  }
}

resource webApp 'Microsoft.Web/sites@2023-12-01' = {
  name: webAppName
  location: location
  kind: 'app,linux'
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${appIdentity.id}': {} }
  }
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    clientAffinityEnabled: true // Blazor Server keeps per-visitor state on the instance that served them
    siteConfig: {
      linuxFxVersion: 'DOTNETCORE|10.0'
      alwaysOn: appServiceSku != 'F1' // not available on the free plan
      webSocketsEnabled: true // Blazor Server's live connection
      http20Enabled: true
      minTlsVersion: '1.2'
      ftpsState: 'Disabled'
      appSettings: [
        { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
        { name: 'AZURE_CLIENT_ID', value: appIdentity.properties.clientId } // DefaultAzureCredential (Key Vault) uses this identity
        { name: 'KeyVault__Uri', value: keyVault.properties.vaultUri }
        { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: appInsights.properties.ConnectionString }
      ]
      connectionStrings: [
        {
          name: 'DefaultConnection'
          type: 'SQLAzure'
          // Managed identity: no password. Connect Timeout covers resuming a paused serverless database.
          connectionString: 'Server=tcp:${sqlServer.properties.fullyQualifiedDomainName},1433;Database=${databaseName};Authentication=Active Directory Managed Identity;User Id=${appIdentity.properties.clientId};Encrypt=True;Connect Timeout=60'
        }
      ]
    }
  }
}

// Deployments authenticate with Microsoft Entra; no FTP or basic-auth publishing passwords exist.
resource scmBasicAuth 'Microsoft.Web/sites/basicPublishingCredentialsPolicies@2023-12-01' = {
  parent: webApp
  name: 'scm'
  properties: { allow: false }
}

resource ftpBasicAuth 'Microsoft.Web/sites/basicPublishingCredentialsPolicies@2023-12-01' = {
  parent: webApp
  name: 'ftp'
  properties: { allow: false }
}

output webAppName string = webApp.name
output webAppHostName string = webApp.properties.defaultHostName
output sqlServerFqdn string = sqlServer.properties.fullyQualifiedDomainName
output databaseName string = database.name
output keyVaultName string = keyVault.name
output appIdentityName string = appIdentity.name
output appIdentityClientId string = appIdentity.properties.clientId
