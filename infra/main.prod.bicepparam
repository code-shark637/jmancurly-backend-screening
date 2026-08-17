using 'main.bicep'

param environmentName = 'prod'
param nameSuffix = 'demo'
param playFabTitleId = 'PROD_TITLE_ID'
param dailyRewardAmount = 50
param dailyRewardCurrencyId = 'currency.soft'
// Real deployments should set keyVaultResourceId to a provisioned Key Vault resource ID.
param keyVaultResourceId = ''
