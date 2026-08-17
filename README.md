# Daily Reward Claim Backend

Backend/DevOps screening exercise. Implements `ClaimDailyRewardV1`, an Azure Function
standing in for the PlayFab ExecuteFunction target that would grant a daily login reward.
Includes unit tests, Bicep IaC, and a GitHub Actions CI pipeline.

## Layout

```
src/GameBackend/                 Azure Functions project (.NET 8, isolated worker)
tests/GameBackend.Tests/         xUnit tests, run against the service layer directly
infra/main.bicep                 Function App, Storage, App Insights, app settings
.github/workflows/backend-ci.yml restore/build/test/publish + bicep validate
GameBackend.sln
```

## Running it

Needs the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```bash
dotnet restore GameBackend.sln
dotnet test GameBackend.sln
```

To run the function itself (optional, needs [Azure Functions Core Tools](https://learn.microsoft.com/azure/azure-functions/functions-run-local)):

```bash
cp src/GameBackend/local.settings.json.example src/GameBackend/local.settings.json
cd src/GameBackend
func start
```

```bash
curl -X POST http://localhost:7071/api/ClaimDailyRewardV1 \
  -H "Content-Type: application/json" \
  -d '{
        "FunctionArgument": { "questId": "daily_login", "clientRequestId": "req-1" },
        "CallerEntityProfile": { "Entity": { "Id": "title_player_123", "Type": "title_player_account" } },
        "TitleAuthenticationContext": { "Id": "TEST_TITLE", "EntityToken": "mock-token" }
      }'
```

## Architecture

```
Unity client -> PlayFab ExecuteFunction -> ClaimDailyRewardV1 (this repo)
```

PlayFab attaches `CallerEntityProfile` from the caller's authenticated session before
forwarding the call, so that's the only field we treat as identity. Inside the function:

- `Functions/ClaimDailyRewardV1.cs` — HTTP concerns only: body parsing, status codes.
- `Services/DailyRewardService.cs` — business rules and idempotency. No HTTP dependency,
  so it's tested directly without a Functions host.
- `Services/IDailyRewardStateStore` — has this quest/player/date already been claimed.
- `Services/ICurrencyWallet` — grant/read currency balance.

The function itself stays a thin adapter; everything worth testing lives in the service.

### Trust boundary

`FunctionArgument.questId`, `clientRequestId`, and `clientPlayerId` are client-owned and
untrusted. `clientPlayerId` in particular is deserialized into the DTO only because it's
part of the documented request contract — the function never reads it (see the comment
in `ClaimDailyRewardV1.cs`). Player identity comes exclusively from
`CallerEntityProfile.Entity.Id`/`.Type`, which PlayFab attaches server-side. Quest
whitelist, reward amount, and currency ID are server-owned config, not request input.

### Idempotency

Key is `{questId}:{playerEntityId}:{claimDateUtc}`, e.g.
`daily_login:title_player_123:2026-07-09` — built entirely from trusted values, not from
`clientRequestId`. `DailyRewardService.ClaimAsync` flow:

1. Reject unknown quest IDs or missing caller identity before touching state.
2. Reserve the key atomically via `TryBeginClaimAsync` (`ConcurrentDictionary.TryAdd` in
   the in-memory fake — a single check-and-set, safe under concurrent duplicates).
3. Lost the race (key already reserved) → return "already claimed", `rewardAmount: 0`,
   no grant.
4. Won the race → grant via `ICurrencyWallet.GrantAsync`. If that throws, release the
   reservation so a real retry isn't stuck behind a transient failure, and return
   `UpstreamPlayFabError`.

## Assumptions and tradeoffs

Given the timebox, a few things are deliberately simplified:

- State store and wallet are in-memory and process-local. Fine for this exercise, real
  enough for tests, not durable — see "Next up" below.
- `ConcurrentDictionary.TryAdd` gives atomicity within one process, not across scaled-out
  Function instances. Production needs a real conditional write (PlayFab `UpdateUserData`
  with a data-version check, or a Cosmos/Table Storage insert keyed on the idempotency key).
- The HTTP trigger uses `AuthorizationLevel.Function` as a placeholder. The real trust
  model is PlayFab calling the function server-to-server; that handshake isn't implemented
  here.
- The packet doesn't fully specify the error response shape, only the field list. I went
  with `success: false`, null reward/claim fields, and `errorCode`/`errorMessage`
  populated, with HTTP status per the table in the exercise (400 validation, 502 upstream).
- The in-memory wallet starts every player at 0 and accumulates grants — a real wallet
  would already carry a balance from prior activity.

## Config and secrets

`ENVIRONMENT`, `PLAYFAB_TITLE_ID`, `DAILY_REWARD_AMOUNT`, `DAILY_REWARD_CURRENCY_ID` are
plain app settings declared in `infra/main.bicep` — not secret, just per-environment
config. A real secret (e.g. a PlayFab secret key) is represented as a placeholder app
setting, `PLAYFAB_SECRET_KEY`, that resolves to a Key Vault reference
(`@Microsoft.KeyVault(SecretUri=...)`) when a Key Vault resource ID is supplied, and is
left blank otherwise — no real secret value is committed anywhere.

Locally, config lives in `src/GameBackend/local.settings.json`, which is git-ignored.
`local.settings.json.example` documents the expected keys.

## CI/CD

`.github/workflows/backend-ci.yml` runs on every push/PR to `main`:

1. `build-test` — restore/build/test the solution, upload `.trx` results, then publish
   the Functions project and upload it as a build artifact.
2. `validate-iac` — `az bicep build` against `infra/main.bicep`, catching syntax errors
   without needing an Azure subscription.

Deployment is not part of this workflow on purpose — no `az deployment group create` or
`func azure functionapp publish` runs automatically. A real rollout would be a separate
workflow that triggers on a tag/release or manual dispatch, runs against a GitHub
Environment (`dev`/`staging`/`prod`) with required reviewers on staging/prod, authenticates
via OIDC (no long-lived Azure secrets in GitHub), and deploys with
`az deployment group create -f infra/main.bicep -p infra/main.<env>.bicepparam` before
publishing the artifact `build-test` already produced. None of the PR checks need
production credentials or PlayFab access, and nothing in the workflow prints secrets.

## Infrastructure

`infra/main.bicep` declares a Linux Consumption Function App
(`DOTNET-ISOLATED|8.0`, `httpsOnly: true`), the storage account Functions needs
(TLS 1.2 minimum, public blob access off), an Application Insights component wired via
`APPLICATIONINSIGHTS_CONNECTION_STRING`, and the app settings listed above.
`environmentName` drives resource naming; `infra/main.dev.bicepparam`,
`.staging.bicepparam`, and `.prod.bicepparam` give each environment its own parameters.

Not deployed by CI, and not required for this exercise, but to try it manually:

```bash
az deployment group create \
  --resource-group <your-rg> \
  --template-file infra/main.bicep \
  --parameters infra/main.dev.bicepparam
```

## Monitoring

`DailyRewardService` logs upstream failures through `ILogger` with questId,
playerEntityId, and claimDateUtc attached — flows into Application Insights once deployed.
Worth alerting on in production: error rate on `UpstreamPlayFabError` (502) responses, and
a duplicate-grant check comparing grants issued against unique idempotency keys reserved
per day (should always be zero).

## Rollback and cleanup

Rollback means re-running the (separate, gated) deployment workflow against a previous
tag/release, or redeploying a prior artifact via deployment slots / `az functionapp
deployment source config-zip`. No destructive infra changes needed — the Bicep template
is idempotent, so redeploying it doesn't wipe state.

Cleanup: `az group delete --name <your-rg>` removes everything declared in
`infra/main.bicep` (Function App, plan, storage account, App Insights), since it's all
scoped to one resource group with nothing external depending on it.

## Next up

- Swap `InMemoryDailyRewardStateStore` for a real conditional-write store (PlayFab
  player/title data, Cosmos DB, or Table Storage) for cross-instance atomicity and
  durability across restarts.
- Swap `InMemoryCurrencyWallet` for real PlayFab Economy/Inventory calls, with retry/backoff
  and a clear split between retryable and non-retryable errors.
- TTL/cleanup for old idempotency keys — they only need to live 24-48h.
- Integration tests against an actual HTTP host (`func start` + HTTP client, or
  `Microsoft.AspNetCore.Mvc.Testing`-style), on top of the current service-level unit tests.
- Real request authentication matching the PlayFab-to-function trust model — a signed
  header PlayFab attaches, or restricting the function to a private endpoint only PlayFab's
  CloudScript egress can reach.
