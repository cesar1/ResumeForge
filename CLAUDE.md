# CLAUDE.md — ResumeForge

Guidance for AI coding assistants (and humans) working in this repository.
Start with [`README.md`](README.md) for what the app is; this file says **how to work on it**.

## What this is

An AI-assisted resume builder and a **portfolio project** for a .NET developer job application. Code quality,
tests, docs and a clean PR history are part of the deliverable, not extras.

- C# / .NET 10, Blazor Web App (Interactive Server), ASP.NET Core Identity, EF Core 10 + SQL Server, QuestPDF,
  Claude via the official Anthropic C# SDK.
- Code: public GitHub repo `cesar1/ResumeForge`. Boards and Pipelines: private Azure DevOps project
  `cesareozavala/ResumeForge` (pipeline `cesar1.ResumeForge`, defined in `azure-pipelines.yml`).
- Roadmap and status: README → Roadmap. Design notes: `docs/architecture.md`, `docs/adr/`, `docs/database.md`,
  `docs/ai.md`. Hosting: `docs/deployment.md` (Azure, `infra/main.bicep`, deployed by the pipeline from `main`).

## Commands (Windows)

A 32-bit .NET 5 `dotnet` comes first on PATH on the dev machine. **Call the .NET 10 SDK by full path:**

```powershell
& "C:\Program Files\dotnet\dotnet.exe" build ResumeForge.slnx
& "C:\Program Files\dotnet\dotnet.exe" test ResumeForge.slnx
& "C:\Program Files\dotnet\dotnet.exe" run --project src/ResumeForge.Web --launch-profile http   # http://localhost:5182
& "C:\Program Files\dotnet\dotnet.exe" tool restore                                              # pinned dotnet-ef 10.0.15
```

EF Core migrations (always pass both projects; output goes to `Persistence/Migrations`):

```powershell
& "C:\Program Files\dotnet\dotnet.exe" tool run dotnet-ef migrations add <Name> --project src/ResumeForge.Infrastructure --startup-project src/ResumeForge.Web --output-dir Persistence/Migrations
& "C:\Program Files\dotnet\dotnet.exe" tool run dotnet-ef database update --project src/ResumeForge.Infrastructure --startup-project src/ResumeForge.Web
```

- Integration tests create and drop their own database: LocalDB locally; in CI, `RESUMEFORGE_TEST_SQL` points
  at a SQL Server 2022 container. No setup needed beyond LocalDB.
- Stop a background `dotnet run` by finding the process whose command line contains `ResumeForge.Web`.

## Architecture rules

```
src/ResumeForge.Domain          entities, value objects, rules — no dependencies
src/ResumeForge.Application     interfaces, input models (DataAnnotations), views, pure logic (ResumeSelection, ResumePrompts)
src/ResumeForge.Infrastructure  EF Core, services, QuestPDF renderer, Claude client — classes are `internal`
src/ResumeForge.Web             Blazor UI, Identity, MVC controller for PDFs, DI wiring
```

- **Dependencies point inward** (Web → Infrastructure → Application → Domain). Domain references nothing.
- **Aggregates own their rules.** `Profile` and `ResumeVersion` are aggregate roots: change them only through
  their methods (which take `DateTime utcNow` from `TimeProvider`), never by setting properties. Sections use
  private `List<T>` fields and internal constructors.
- **Every query is scoped to the signed-in user** (`ICurrentUser`). An ID belonging to someone else must behave
  exactly like a missing one: throw `NotFoundException`. Each new feature needs a "user B can't touch user A's
  data" integration test.
- **Short-lived DbContexts** from `IDbContextFactory<ApplicationDbContext>` in services (Blazor Server guidance);
  the scoped context exists only for Identity.
- **Optimistic concurrency** via `rowversion`; surface conflicts as `ConcurrencyConflictException`.
- **Validate twice:** DataAnnotations on input models for the form, then `Guard` / domain checks on the server.
  User-facing errors are `DomainValidationException` with a message safe to show.
- **AI:** `IResumeAiClient` (`ClaudeResumeAiClient`) is the *only* class that talks to Anthropic. Everything else
  goes through `IAiAssistService`. AI output is a suggestion the user must accept; never save it automatically.
  Keep contact details out of prompts, fence user text in tags with `ResumePrompts.Esc`, validate every ID in a
  reply against the user's profile. Model: `claude-opus-5-5`. Read `docs/ai.md` before changing any of this.
- **PDFs:** the preview iframe and the download use the same endpoint (`ResumesController`), so they always match.

## Code standards

- `Directory.Build.props`: nullable on, **warnings are errors**, `AnalysisLevel latest-recommended`, code style
  enforced in build. Fix analyzer findings rather than suppressing them. Suppressions so far are deliberate and
  scoped (see `NoWarn` and the folder sections at the end of `.editorconfig`). Rules that commonly bite:
  - CA1716: don't name parameters after keywords in other languages (`template` → `layout`).
  - CA1861: no constant arrays as arguments, including in tests (use `List<T>`).
  - CA1873: guard costly log arguments with `logger.IsEnabled(...)`.
- Migrations are generated code (`generated_code = true`); never hand-edit them except to fix generation bugs.
- Blazor pages that need interactivity use `@rendermode InteractiveServer`; protected pages use `[Authorize]`.
- Render user and AI text as encoded text. No `MarkupString`.
- **The CSP allows no inline code** (`script-src 'self'`, `style-src 'self'`): no `<script>` blocks, `on…=` attributes or
  `style=""` in markup. Put JS in `wwwroot/js` and styles in `app.css`; Blazor `@onclick` is fine. `WebSecurityTests`
  checks this. Security controls and their tests are listed in `SECURITY.md`; keep it current.
- XML doc comments on public types and anything non-obvious; explain *why*, not *what*.

## Tests

- `tests/ResumeForge.UnitTests`: xUnit 2.9 (async lifetime uses `Task`, not `ValueTask`). Domain rules,
  validation, prompt building and reply parsing.
- `tests/ResumeForge.IntegrationTests`: real SQL Server via `SqlServerFixture` (one database per test class),
  plus `WebApplicationFactory<Program>` for HTTP-level tests.
- **Tests never call the real Claude API.** The fixture swaps in `FakeAiClient`; CI has no key.
- Run the full suite before every commit. A change isn't done until the build is clean and every test passes.

## Git and PR workflow

- Branch from `main` (`feature/…`, `docs/…`, `fix/…`) → PR on GitHub → Azure Pipelines check must pass →
  **the owner reviews and merges** (merge commit). Never merge, force-push `main`, or enable auto-merge.
- Conventional Commits (`feat(ai): …`, `test: …`, `docs: …`), several logical commits per PR.
- PR descriptions: what the user can do now, how it works, security notes, tests, manual check.
- **Check every PR for review comments** (`gh api repos/cesar1/ResumeForge/pulls/<n>/comments`) before calling it
  done or cleaning up after a merge. The owner leaves line comments as questions; answer them in the thread.
- After a merge: `git checkout main`, `git pull`, delete the branch locally and on GitHub.

## Secrets

- **Never commit secrets.** The Anthropic key is `Anthropic:ApiKey` in the Web project's **user-secrets**
  (stored in the Windows profile, outside the repo); in Azure it comes from Key Vault when `KeyVault:Uri` is set
  (secret name `Anthropic--ApiKey`, see `SECURITY.md`).
  `appsettings.json` holds only non-secret settings.
- Don't read, print or copy secret values; to check one is set, list secret *names* only.
- CI generates a random SA password for its throwaway SQL container and marks it secret.

## Infrastructure

- `infra/main.bicep` is the single source of truth for Azure; never change resources by hand in the portal
  (the next deploy reverts drift). Check a change with `az deployment group what-if` before opening the PR.
- Keep it on the free tiers unless the owner agrees otherwise, and add no stored credentials: the app uses its
  managed identity, the pipeline uses workload identity federation.
- A schema change ships as an EF migration; the pipeline applies it before deploying the code, so migrations
  must work with the previous version of the app still running.

## Gotchas

- **Windows PowerShell 5.1** is the shell. `Get-Content`/`Set-Content` without `-Encoding` mangle UTF-8
  (e.g. "—"). Edit files with an editor or the `[IO.File]` APIs and explicit UTF-8 without BOM.
- `Microsoft.AspNetCore.Mvc.Testing` and other `Microsoft.*` packages must be pinned to **10.0.x**; the latest
  versions target .NET 11.
- QuestPDF uses the Community license (set in a static constructor); fine for this project's use.
- Local QA account: `qa-tester@resumeforge.test` in LocalDB only.
