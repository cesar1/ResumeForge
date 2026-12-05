# ResumeForge

An AI-assisted resume builder: enter your career history once, then let Claude draft a summary,
sharpen bullet points, and tailor a resume to a specific job description — you review and approve
every suggestion before it's saved. Export to PDF.

Built with C# / .NET 10, Blazor, SQL Server and Azure DevOps.

> **Status:** Milestone 1 — solution skeleton and CI. See [Roadmap](#roadmap).

[![Build Status](https://dev.azure.com/cesareozavala/ResumeForge/_apis/build/status/cesar1.ResumeForge?branchName=main)](https://dev.azure.com/cesareozavala/ResumeForge/_build/latest?definitionId=1&branchName=main)

### Where things live
| | |
|---|---|
| Source code | GitHub — this repository (public) |
| Work tracking (Boards) | Azure DevOps — `cesareozavala/ResumeForge` (private; screenshots in `docs/`) |
| CI/CD (Pipelines) | Azure DevOps, building from this repo via [`azure-pipelines.yml`](azure-pipelines.yml) |
| Hosting | Azure App Service + Azure SQL |

## Skills demonstrated

| Skill | Where to look |
|---|---|
| C#, .NET | Layered solution (`src/`), records, async/await, DI, nullable reference types, warnings-as-errors |
| ASP.NET / Blazor | `src/ResumeForge.Web` — Blazor Web App (Interactive Server) + minimal-API endpoints (`/health`) |
| SQL Server & DB design | EF Core code-first schema and migrations; ERD in `docs/` *(milestone 2)* |
| SDLC | Azure Boards epics/stories/sprints, Definition of Done, release notes |
| Git | Branch policies, PR-only merges to `main`, Conventional Commits, release tags |
| Azure DevOps | `azure-pipelines.yml` multi-stage YAML: build, test, coverage, vulnerability scan, artifact |
| Unit testing | `tests/ResumeForge.UnitTests` (xUnit), `tests/ResumeForge.IntegrationTests` (WebApplicationFactory) |
| Technical docs | This README, `docs/architecture.md`, ADRs, `SECURITY.md` *(in progress)* |
| Secure coding | Secrets in Key Vault / user-secrets, per-user data isolation, rate limiting, CI scans *(milestone 5)* |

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

Prerequisites: [.NET 10 SDK](https://dotnet.microsoft.com/download), SQL Server LocalDB (ships with Visual Studio) or Docker.

```powershell
dotnet build ResumeForge.slnx
dotnet test ResumeForge.slnx
dotnet run --project src/ResumeForge.Web
```

## Roadmap

1. ✅ Solution skeleton, CI pipeline, first tests
2. Domain model, SQL Server schema, Identity, profile editor
3. Resume preview and PDF export
4. Claude integration: summary, bullet rewrite, tailor-to-job
5. Security hardening and `SECURITY.md`
6. Azure deployment, monitoring, full docs
