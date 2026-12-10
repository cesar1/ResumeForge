# Changelog

All notable changes to ResumeForge. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and versions follow [Semantic Versioning](https://semver.org/).

## [1.0.0] — 2026-12-10

First release: a working AI-assisted resume builder, live on Azure at
**https://resumeforge-inj7qtafk6ssk.azurewebsites.net**.

You enter your career history once. Claude then helps you write a summary, sharpen bullet points and tailor
a resume to a specific job, and you approve every suggestion before it's saved. Export to PDF.

### Features

- **Accounts.** Register, confirm and sign in with ASP.NET Core Identity. Optional two-factor
  authentication and passkeys. Each user sees only their own data.
- **Profile editor** ([#1](https://github.com/cesar1/ResumeForge/pull/1)). Contact details, work
  experience with bullets, education, skills, certifications and projects. Validated on the form and
  again on the server, with optimistic concurrency so two tabs can't silently overwrite each other.
- **Resume versions and PDF export** ([#2](https://github.com/cesar1/ResumeForge/pull/2)). Save named
  versions (for example, "Acme – Backend Developer"), choose which items each one includes, and pick a
  layout. The live preview and the PDF download use the same endpoint, so they always match.
- **AI assist with Claude** ([#3](https://github.com/cesar1/ResumeForge/pull/3)):
  - *Generate summary* from your profile.
  - *Improve bullet:* rewrite one bullet as an action and a result, without inventing facts.
  - *Tailor to job:* paste a job description and get a reordered and reworded resume, the skills that
    match, and the gaps. You accept each item individually.

### Security ([#5](https://github.com/cesar1/ResumeForge/pull/5))

Mapped to the OWASP Top 10 in [`SECURITY.md`](SECURITY.md):

- **Isolation between users:** every query is scoped to the signed-in user, and an integration test for
  each feature proves another user's IDs behave as missing.
- **Browser protections:** strict Content-Security-Policy with no inline script or style, plus HSTS,
  clickjacking and MIME-sniffing protection.
- **Abuse limits:** sign-in rate limit per IP address (correct behind Azure's front end), account lockout,
  PDF rate limit, and AI limits per user (5 a minute, 30 a day).
- **AI safety:** no contact details in prompts, pasted text fenced off as data, replies validated against a
  schema and the user's own profile, and suggestions never saved automatically.
- **Pipeline checks:** CodeQL scanning, Dependabot updates, and a build that fails on vulnerable packages.

### Deployment and operations ([#11](https://github.com/cesar1/ResumeForge/pull/11))

- Infrastructure as code in Bicep: App Service (Linux, F1), Azure SQL serverless on the free offer,
  Key Vault, a managed identity, and Application Insights. About $0/month in Azure.
- The Azure DevOps pipeline deploys every merge to `main`: infrastructure → EF Core migrations bundle →
  database access → app → `/health` smoke test.
- **No stored credentials anywhere:**
  - The app signs in to SQL and Key Vault with its managed identity.
  - SQL accepts Microsoft Entra sign-ins only.
  - The pipeline reaches Azure through workload identity federation.
  - The pipeline's identity can grant exactly one role.
- Monitoring through OpenTelemetry to Application Insights, with a daily cap on log volume.

### Fixed during the first deployment

- Moved to West US 3, because West US 2 stopped accepting new Azure SQL servers
  ([#12](https://github.com/cesar1/ResumeForge/pull/12)).
- Added the region to resource names, so a failed create's leftover name can't block a move
  ([#13](https://github.com/cesar1/ResumeForge/pull/13)).
- Install the SqlServer PowerShell module on the Linux build agent
  ([#14](https://github.com/cesar1/ResumeForge/pull/14)).

### Documentation

- [`README.md`](README.md): what the app is, with a table mapping each job skill to the code that shows it.
- [`docs/architecture.md`](docs/architecture.md) and five [decision records](docs/adr/).
- [`docs/database.md`](docs/database.md), [`docs/ai.md`](docs/ai.md) and [`docs/deployment.md`](docs/deployment.md).
- [`CLAUDE.md`](CLAUDE.md): working conventions for AI coding assistants
  ([#4](https://github.com/cesar1/ResumeForge/pull/4)).

### Quality

- 49 unit tests and 32 integration tests, run against a real SQL Server in CI. The tests never call the
  real Claude API.
- Warnings are errors, with .NET analyzers at `latest-recommended`.
- Every change since milestone 1 went through a pull request with a green pipeline and an owner review.

### Dependencies

Dependabot updates: actions/checkout 7 ([#6](https://github.com/cesar1/ResumeForge/pull/6)),
codeql-action 4 ([#7](https://github.com/cesar1/ResumeForge/pull/7)),
coverlet.collector 10.1.1 ([#9](https://github.com/cesar1/ResumeForge/pull/9)) and
xunit.runner.visualstudio 4.0.2 ([#10](https://github.com/cesar1/ResumeForge/pull/10)).

### Tech stack

C# / .NET 10 · Blazor Web App (Interactive Server) · ASP.NET Core Identity · EF Core 10 + SQL Server ·
QuestPDF · Anthropic C# SDK (`claude-opus-5-5`) · Azure App Service, Azure SQL, Key Vault,
Application Insights · Bicep · Azure DevOps Pipelines · GitHub · xUnit

[1.0.0]: https://github.com/cesar1/ResumeForge/releases/tag/v1.0.0
