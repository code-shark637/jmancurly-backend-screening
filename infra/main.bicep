// Daily Reward backend infrastructure.
// Declares a Linux Consumption Azure Function App (.NET 8 isolated worker) plus the
// storage account it requires, with environment-specific naming and app settings.
// Deployment is NOT performed automatically by CI; see .github/workflows/backend-ci.yml.

@description('Deployment environment. Drives resource naming and app settings.')
@allowed([
  'dev'
  'staging'
  'prod'
])
param environmentName string = 'dev'

@description('Short, globally-unique-ish suffix (e.g. your initials or a random token) to avoid name collisions.')
param nameSuffix string

@description('Azure region for all resources.')
param location string = resourceGroup().location

@description('PlayFab Title ID this backend serves. Not a secret, but environment-specific.')
param playFabTitleId string

@description('Fixed daily reward amount granted per successful claim.')
param dailyRewardAmount int = 50

@description('Currency ID granted for the daily login reward.')
param dailyRewardCurrencyId string = 'currency.soft'

@description('Optional Key Vault resource ID to source secrets from via Key Vault references. Leave empty to skip.')
param keyVaultResourceId string = ''

@description('Key Vault secret name holding the PlayFab secret key, if keyVaultResourceId is set.')
param playFabSecretKeySecretName string = 'playfab-secret-key'

var namePrefix = 'gamebackend-${environmentName}-${nameSuffix}'
var storageAccountName = toLower(replace('gbe${environmentName}${nameSuffix}', '-', ''))
var functionAppName = '${namePrefix}-func'
var appServicePlanName = '${namePrefix}-plan'
var appInsightsName = '${namePrefix}-ai'
var useKeyVault = !empty(keyVaultResourceId)

resource storageAccount 'Microsoft.Storage/storageAccounts@2023-01-01' = {
  name: take(storageAccountName, 24)
  location: location
  sku: {
    name: 'Standard_LRS'
  }
  kind: 'StorageV2'
  properties: {
    minimumTlsVersion: 'TLS1_2'
    allowBlobPublicAccess: false
  }
}

resource appInsights 'Microsoft.Insights/components@2020-02-02' = {
  name: appInsightsName
  location: location
  kind: 'web'
  properties: {
    Application_Type: 'web'
  }
}

resource appServicePlan 'Microsoft.Web/serverfarms@2023-01-01' = {
  name: appServicePlanName
  location: location
  sku: {
    name: 'Y1'
    tier: 'Dynamic'
  }
  properties: {}
}

resource functionApp 'Microsoft.Web/sites@2023-01-01' = {
  name: functionAppName
  location: location
  kind: 'functionapp,linux'
  properties: {
    serverFarmId: appServicePlan.id
    httpsOnly: true
    siteConfig: {
      linuxFxVersion: 'DOTNET-ISOLATED|8.0'
      appSettings: [
        {
          name: 'AzureWebJobsStorage'
          value: 'DefaultEndpointsProtocol=https;AccountName=${storageAccount.name};EndpointSuffix=core.windows.net;AccountKey=${storageAccount.listKeys().keys[0].value}'
        }
        {
          name: 'FUNCTIONS_EXTENSION_VERSION'
          value: '~4'
        }
        {
          name: 'FUNCTIONS_WORKER_RUNTIME'
          value: 'dotnet-isolated'
        }
        {
          name: 'APPLICATIONINSIGHTS_CONNECTION_STRING'
          value: appInsights.properties.ConnectionString
        }
        {
          name: 'ENVIRONMENT'
          value: environmentName
        }
        {
          name: 'PLAYFAB_TITLE_ID'
          value: playFabTitleId
        }
        {
          name: 'DAILY_REWARD_AMOUNT'
          value: string(dailyRewardAmount)
        }
        {
          name: 'DAILY_REWARD_CURRENCY_ID'
          value: dailyRewardCurrencyId
        }
        {
          // Placeholder only. No real secret value is ever stored in this template.
          // When keyVaultResourceId is supplied, this resolves via a Key Vault reference.
          // Otherwise it is left blank and must be configured out-of-band (e.g. `az functionapp config appsettings set`).
          name: 'PLAYFAB_SECRET_KEY'
          value: useKeyVault
            ? '@Microsoft.KeyVault(SecretUri=${reference(keyVaultResourceId, '2023-07-01').vaultUri}secrets/${playFabSecretKeySecretName}/)'
            : ''
        }
      ]
    }
  }
}

output functionAppName string = functionApp.name
output functionAppDefaultHostname string = functionApp.properties.defaultHostName
output storageAccountName string = storageAccount.name
