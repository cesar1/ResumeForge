# Deployment

ResumeForge runs on Azure App Service (Linux) with Azure SQL Database, sized to Azure's free tiers.
Every merge to `main` deploys automatically through the Azure DevOps pipeline. No passwords or keys are
stored anywhere in the pipeline, the infrastructure code or the app's settings.

## What gets deployed

All in one resource group (`rg-resumeforge`; resources in West US 3), defined in [`infra/main.bicep`](../infra/main.bicep):

| Resource | Size | Why |
|---|---|---|
| App Service plan + web app | Linux **F1** (free) | Runs the Blazor Server app on .NET 10. WebSockets on, ARR affinity on (Blazor Server keeps state per instance), HTTPS only, TLS 1.2+, FTP and basic-auth publishing off. |
| User-assigned managed identity | — | The app's only credential. It signs in to SQL and Key Vault; there's no secret to leak or rotate. |
| Azure SQL Database | Serverless, **free offer** | 100,000 vCore-seconds and 32 GB a month free. When the allowance runs out it pauses until next month instead of billing. Auto-pauses after an hour idle. |
| SQL server | Microsoft Entra-only auth | No SQL logins exist. Admin is the Entra group *ResumeForge SQL Admins*. |
| Key Vault | Standard, RBAC | Holds the Anthropic API key (`Anthropic--ApiKey`). The app's identity has *Key Vault Secrets User*, which can read secrets but not list or change them. |
| Application Insights + Log Analytics | 0.1 GB/day cap | Requests, failures, dependencies and logs through OpenTelemetry. The cap keeps a log storm from costing money. |

Expected cost: **$0/month** for Azure (the free tiers above; Key Vault operations cost fractions of a cent).
Claude API usage is billed separately by Anthropic and is limited per user (see [`SECURITY.md`](../SECURITY.md#abuse-limits)).

## How the pipeline deploys

[`azure-pipelines.yml`](../azure-pipelines.yml) has two stages. **Build** runs on every PR and push:
build, tests against a throwaway SQL Server, vulnerability scan. It then publishes three artifacts: the web
app, a self-contained EF Core **migrations bundle** (`efbundle`), and the `infra` folder.

**Deploy** runs only for `main` (never for PRs), as a deployment job on the `production` environment.

```mermaid
flowchart LR
    A[Bicep<br/>az deployment group create] --> B[Migrate<br/>efbundle]
    B --> C[Grant app DB access<br/>grant-app-access.sql]
    C --> D[Deploy app<br/>AzureWebApp]
    D --> E[Smoke test<br/>GET /health]
```

1. **Infrastructure.** Bicep is idempotent: it creates what's missing and corrects drift. Its outputs (app
   name, SQL server, identity) feed the later steps.
2. **Migrations.** The bundle connects as the pipeline's identity, a member of the SQL admin group, using
   `Authentication=Active Directory Default`. Schema changes run before the new code ships.
3. **Database access for the app.** The script creates a database user for the app's identity `WITH SID`
   (its client ID) and gives it `db_datareader` and `db_datawriter` only. The app can't change the schema.
4. **App.** Zip deploy through the service connection. Basic-auth publishing is disabled.
5. **Smoke test.** Polls `/health` for up to 5 minutes, enough for the free plan's cold start.
   `/health` doesn't touch the database, so the pings don't keep the serverless database awake.

Authentication from Azure DevOps to Azure uses **workload identity federation**. The service connection
trusts tokens Azure DevOps issues for this pipeline, so there is no client secret to expire or leak.

## One-time setup

Already done for the live deployment. Listed here so it can be reproduced in another subscription.

1. **Resource group and providers.**
   ```powershell
   az group create --name rg-resumeforge --location westus2
   foreach ($p in 'Microsoft.Web','Microsoft.Sql','Microsoft.KeyVault','Microsoft.Insights','Microsoft.OperationalInsights','Microsoft.ManagedIdentity') { az provider register --namespace $p }
   ```
2. **SQL admin group.** Create a Microsoft Entra security group (here *ResumeForge SQL Admins*) and add
   yourself, so you can query the database with your own sign-in.
3. **Service connection.** Azure DevOps → Project settings → Service connections → Azure Resource Manager →
   App registration (automatic), workload identity federation, scope *resource group* `rg-resumeforge`,
   name `resumeforge-azure`. This gives the pipeline's service principal *Contributor* on the group.
4. **Extra permissions for the pipeline's service principal** (find it under the group's role assignments):
   - Add it to the SQL admin group so it can run migrations and create the app's database user.
   - Give it *Role Based Access Control Administrator* on the resource group, **with a condition** that
     allows assigning and removing only *Key Vault Secrets User*. Bicep needs this to grant the app read
     access to Key Vault, and the condition stops the pipeline from granting itself or anyone anything else.
5. **Pipeline variables** (Pipelines → Edit → Variables). Neither is secret:
   - `SQL_ADMIN_NAME`: the group's display name
   - `SQL_ADMIN_OBJECT_ID`: the group's object ID
6. **Optional approval gate.** Pipelines → Environments → `production` → Approvals and checks. With an
   approval, every deploy waits for a person to approve it.

## Adding the Anthropic API key

The key goes into Key Vault by hand, by someone with *Key Vault Secrets Officer* on the vault. It is never
in the repo, the pipeline or the app settings.

```powershell
az keyvault secret set --vault-name <vault name> --name Anthropic--ApiKey --file <path to a file holding only the key>
az webapp restart --resource-group rg-resumeforge --name <web app name>
```

Using `--file` keeps the key out of your shell history. Delete the file afterwards. Key Vault uses `--`
where .NET configuration uses `:`, so `Anthropic--ApiKey` becomes `Anthropic:ApiKey`. Secrets load at
startup, so restart after changing it. Without a key the site works, and the AI buttons explain that
suggestions aren't configured.

## Operating it

- **Logs and errors:** the Application Insights resource → Failures / Logs, or the App Service → Log stream.
- **Query the database:** the Azure portal's Query editor, or SSMS/Azure Data Studio with *Microsoft Entra
  MFA*. Your IP must be allowed on the SQL server firewall: add it, then remove it when you're done.
- **Roll back:** revert the commit on `main` (`git revert <sha>`, then a PR). Migrations only move forward,
  so a change that drops data needs its own corrective migration.
- **Scale up:** set the Bicep parameter `appServiceSku` to `B1` (about $13/month). That adds Always On, so
  there's no cold start.

## Choosing a region

Azure SQL restricts new servers in some busy regions per subscription. When this was first deployed,
West US 2, West US and East US 2 refused with `RegionDoesNotAllowProvisioning`, so `location` defaults to
West US 3. Check a region before changing it (`status` must be `Available`):

```powershell
az rest --method get --url "https://management.azure.com/subscriptions/<subscription id>/providers/Microsoft.Sql/locations/<region>/capabilities?api-version=2023-08-01-preview" --query status
```

Resource names include a hash of the region, so changing `location` creates a fresh set of resources (and
a new web app URL) rather than colliding with the old ones. Delete the old set afterwards. Key Vault and Log
Analytics soft-delete, so purge them if you need a name back. The hash exists because a failed create can
leave a name reserved in its old region: Azure refused to reuse it in a new region, and deleting it didn't
release it.

## Known limits of the free tier

- **F1 plan:** 60 CPU minutes a day, no Always On (the first request after idle takes a few seconds), and
  no SLA. Fine for a demo; use B1 or higher for real traffic.
- **Paused database:** the first request after an hour idle waits while the database resumes, up to about
  a minute. The connection string allows 60 seconds.
- **First deploy:** a new Key Vault role assignment can take a few minutes to take effect. If the app starts
  before then, it fails to read the vault. Restart it once.

## Tearing it down

```powershell
az group delete --name rg-resumeforge
az keyvault purge --name <vault name>   # soft delete keeps the vault name reserved for 7 days otherwise
```
