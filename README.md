# ResumeForge

An AI-assisted resume builder: enter your career history once, then let Claude draft a summary,
sharpen bullet points, and tailor a resume to a specific job description — you review and approve
every suggestion before it's saved. Export to PDF.

Built with C# / .NET 10, Blazor, SQL Server and Azure DevOps.

> **Status:** Milestone 6 — feature-complete MVP, deployed to Azure by the pipeline on every merge to `main`. Profile editor, resume versions with live PDF preview, and Claude-powered suggestions (summary, bullet rewrites, tailor-to-job), behind security hardening mapped to the OWASP Top 10 in [`SECURITY.md`](SECURITY.md). See [Roadmap](#roadmap).
>
> **Try it:** [resumeforge-ohzehk7hgunzc.azurewebsites.net](https://resumeforge-ohzehk7hgunzc.azurewebsites.net). It runs on Azure's free tier, so the first visit after a quiet spell can take up to a minute while the app and database wake up.

[![Build Status](https://dev.azure.com/cesareozavala/ResumeForge/_apis/build/status/cesar1.ResumeForge?branchName=main)](https://dev.azure.com/cesareozavala/ResumeForge/_build/latest?definitionId=1&branchName=main)

### Where things live
| | |
|---|---|
| Source code | GitHub — this repository (public) |
| Work tracking (Boards) | Azure DevOps — `cesareozavala/ResumeForge` (private; screenshots in `docs/`) |
| CI/CD (Pipelines) | Azure DevOps, building from this repo via [`azure-pipelines.yml`](azure-pipelines.yml) |
| Hosting | Azure App Service (Linux) + Azure SQL serverless, defined in Bicep ([`infra/`](infra/)); see [`docs/deployment.md`](docs/deployment.md) |

## Skills demonstrated

| Skill | Where to look |
|---|---|
| C#, .NET | Layered solution (`src/`), records, async/await, DI, nullable reference types, warnings-as-errors |
| ASP.NET / Blazor / MVC | `src/ResumeForge.Web` — Blazor Web App (Interactive Server); MVC controller for PDF download (`Controllers/ResumesController.cs`); minimal-API `/health` |
| SQL Server & DB design | EF Core code-first schema, migrations, check constraints, indexes, rowversion concurrency — see [`docs/database.md`](docs/database.md) (ERD + design decisions) |
| SDLC | Azure Boards epics/stories/sprints, Definition of Done, release notes |
| Git | Branch policies, PR-only merges to `main`, Conventional Commits, release tags |
| Azure DevOps | `azure-pipelines.yml` multi-stage YAML: build, test, coverage, vulnerability scan (fails the build); then on `main`, a deployment job: Bicep infrastructure, EF Core migrations bundle, zip deploy, smoke test. Signs in with workload identity federation (no secrets) |
| Azure | App Service, Azure SQL (Entra-only auth, free offer), Key Vault, managed identity, Application Insights via OpenTelemetry, infrastructure as code in Bicep — see [`docs/deployment.md`](docs/deployment.md) |
| AI integration | Claude via the official Anthropic C# SDK behind an interface: structured JSON output, effort tuning, refusal fallback, per-user daily limit — see [`docs/ai.md`](docs/ai.md) |
| Unit testing | `tests/ResumeForge.UnitTests` (xUnit: domain rules, form validation, prompt building and reply validation); `tests/ResumeForge.IntegrationTests` (real SQL Server: persistence, concurrency, cross-user isolation, AI limits with a fake model) |
| Technical docs | This README, [`docs/architecture.md`](docs/architecture.md), [decision records](docs/adr/), [`docs/deployment.md`](docs/deployment.md), [`docs/database.md`](docs/database.md), [`docs/ai.md`](docs/ai.md), [`CLAUDE.md`](CLAUDE.md) (working conventions for AI coding assistants), [`SECURITY.md`](SECURITY.md) (OWASP Top 10 mapping) |
| Secure coding | Per-user data isolation (tested), unsafe-URL rejection, server-side validation behind every form; AI: server-side key, no contact details sent, prompt-injection fencing, reply validation, usage limits; strict CSP and security headers, rate limiting, account lockout, Key Vault, CodeQL and Dependabot — see [`SECURITY.md`](SECURITY.md) |

## Solution layout

```
src/
  ResumeForge.Domain/          Entities and value objects — no dependencies
  ResumeForge.Application/     Use cases, interfaces, DTOs, validation
  ResumeForge.Infrastructure/  EF Core, Claude AI service, PDF export
  ResumeForge.Web/             Blazor UI, ASP.NET Core Identity, DI wiring
tests/
  ResumeForge.UnitTests/
  ResumeForge.IntegrationTests/
```

Dependencies point inward: Web → Infrastructure → Application → Domain.

## Getting started

Prerequisites: [.NET 10 SDK](https://dotnet.microsoft.com/download) and SQL Server LocalDB (ships with Visual Studio).

```powershell
dotnet tool restore                      # installs the pinned dotnet-ef tool
dotnet ef database update --project src/ResumeForge.Infrastructure --startup-project src/ResumeForge.Web
dotnet test ResumeForge.slnx             # integration tests create and drop their own LocalDB databases
dotnet run --project src/ResumeForge.Web # then open http://localhost:5182, register, and go to My Profile
```

PDFs are generated with [QuestPDF](https://www.questpdf.com/) under its free Community license (fine for
individuals and companies under $1M annual revenue).

AI suggestions need an Anthropic API key, stored with user-secrets: see [`docs/ai.md`](docs/ai.md#configuring-a-key-locally).
Everything else works without one, and the tests never call the API.

Local accounts don't send real email yet: after registering, use the "Click here to confirm your account" link on the confirmation page.

## Roadmap

1. ✅ Solution skeleton, CI pipeline, first tests
2. ✅ Domain model, SQL Server schema, Identity, profile editor
3. ✅ Resume versions, live preview and PDF export
4. ✅ Claude integration: summary, bullet rewrite, tailor-to-job
5. ✅ Security hardening and [`SECURITY.md`](SECURITY.md)
6. ✅ Azure deployment, monitoring, architecture docs and ADRs

Next ideas: job-application tracker, ATS keyword score, Word export.
