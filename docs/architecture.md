# Architecture

ResumeForge is one ASP.NET Core process (a Blazor Web App with Interactive Server rendering) backed by SQL
Server, with Claude as its only outbound dependency. This page gives the big picture; the details are in
[`database.md`](database.md), [`ai.md`](ai.md), [`deployment.md`](deployment.md) and [`../SECURITY.md`](../SECURITY.md).
Decisions and their reasons are recorded as [ADRs](adr/).

## System context

```mermaid
flowchart LR
    user([Job seeker<br/>browser])
    subgraph azure [Azure resource group]
        app[ResumeForge<br/>App Service, .NET 10]
        sql[(Azure SQL<br/>serverless, free offer)]
        kv[Key Vault]
        ai[Application Insights]
    end
    claude[Anthropic API<br/>Claude]
    devops[Azure DevOps<br/>Pipelines]

    user -- "HTTPS + WebSocket (Blazor circuit)" --> app
    app -- "EF Core, managed identity" --> sql
    app -- "reads Anthropic--ApiKey at startup" --> kv
    app -- OpenTelemetry --> ai
    app -- "prompts without contact details" --> claude
    devops -- "Bicep, migrations, zip deploy<br/>(workload identity federation)" --> azure
```

## Inside the app

```mermaid
flowchart TB
    web["ResumeForge.Web<br/>Blazor pages, Identity, PDF controller, security middleware, DI"]
    infra["ResumeForge.Infrastructure<br/>EF Core DbContext + migrations, services,<br/>QuestPDF renderer, Claude client"]
    app["ResumeForge.Application<br/>interfaces, input models, views,<br/>ResumeSelection, ResumePrompts"]
    domain["ResumeForge.Domain<br/>Profile and ResumeVersion aggregates, rules"]
    web --> infra --> app --> domain
    web --> app
```

- **Dependencies point inward.** The domain references nothing. Infrastructure classes are `internal` and
  reached only through Application interfaces registered by `AddInfrastructure`.
- **Aggregates own their rules.** `Profile` and `ResumeVersion` change only through their methods, so an
  invalid state can't be saved from any page.
- **Every query is scoped to the signed-in user** through `ICurrentUser`. Another user's ID behaves like a
  missing one.
- **Short-lived DbContexts** from a factory. A Blazor Server circuit lives as long as the browser tab, so a
  scoped context would grow stale and couldn't be used in parallel.

## A request, end to end: tailoring a resume

1. The user pastes a job description on a resume version page. The page's Blazor event handler runs on the
   server, over the circuit's WebSocket.
2. `AiAssistService` checks the per-user burst and daily limits and loads the user's profile (scoped to them).
3. `ResumePrompts` builds the prompt: profile facts without contact details, and the job description
   fenced and encoded as untrusted data.
4. `ClaudeResumeAiClient` calls Claude with a JSON schema. The reply is parsed, and any ID that isn't in
   the user's profile is dropped.
5. The page shows the suggestion as a diff. Nothing is saved until the user accepts items, which goes
   through the `ResumeVersion` aggregate.
6. The preview iframe re-requests the PDF from `ResumesController`. The download uses the same endpoint, so
   preview and download always match.

## Cross-cutting concerns

| Concern | Where |
|---|---|
| Authentication | ASP.NET Core Identity, cookies, lockout, optional 2FA and passkeys |
| Security headers, CSP | `Security/SecurityHeaders.cs` |
| Rate limiting | `Security/RateLimits.cs` (HTTP), `AiBurstLimiter` and daily quota (AI) |
| Running behind App Service | `Hosting/AzureHosting.cs`: forwarded headers from the front end only, Azure Monitor |
| Health | `/health`, which deliberately doesn't touch the database so pings don't wake it |
| Configuration and secrets | `appsettings.json` (non-secret), user-secrets locally, Key Vault in Azure |
