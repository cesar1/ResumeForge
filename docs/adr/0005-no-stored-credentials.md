# 0005 — Managed identity and workload identity federation instead of secrets

**Status:** Accepted

## Context
A deployment usually involves a database password, a deployment credential and an API key, and each one
can leak through logs, settings or a repo.

## Decision
- The app uses a **user-assigned managed identity** for SQL (`Authentication=Active Directory Managed
  Identity`) and Key Vault. The SQL server accepts **Microsoft Entra sign-ins only**.
- Azure DevOps reaches Azure through **workload identity federation**, with no client secret.
- The Anthropic key, the one real secret, lives only in Key Vault and is added by hand.
- The pipeline's identity can grant exactly one role (*Key Vault Secrets User*), through a conditioned
  *Role Based Access Control Administrator* assignment.
- User-assigned rather than system-assigned, so Bicep knows the identity's client ID. The pipeline can then
  create its SQL user `WITH SID`, with no Microsoft Graph permissions for the SQL server.

## Consequences
- There is nothing to rotate and nothing that can leak from the repo, pipeline or app settings.
- Local development differs: LocalDB with Windows auth and user-secrets for the key.
- Setup has a few manual Entra steps (admin group, service connection permissions), documented in
  [`../deployment.md`](../deployment.md).
