# 0004 — Azure App Service F1 and the Azure SQL free offer

**Status:** Accepted

## Context
The deployment should be public so reviewers can try it, match the target job's stack (Azure, SQL Server,
Azure DevOps), and cost nothing to keep running.

## Decision
Host on an App Service **F1** Linux plan and an Azure SQL serverless database on the **free offer**, with
`freeLimitExhaustionBehavior: AutoPause` so it pauses rather than bills. Infrastructure is Bicep, deployed
by the pipeline. AWS was considered and set aside to stay within the job's Azure stack.

## Consequences
- $0/month for Azure. Claude usage is capped per user.
- Cold starts: F1 has no Always On, and the database pauses after an hour idle. The first visit after
  idle can take up to a minute. `/health` avoids the database so monitoring doesn't keep it awake.
- 60 CPU minutes a day and no SLA. Moving to B1 is a one-parameter change (`appServiceSku`).
- No private networking on these tiers: SQL is reachable from Azure services, guarded by Entra-only sign-in.
