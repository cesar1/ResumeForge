# Security

How ResumeForge protects its users' data, mapped to the [OWASP Top 10 (2021)](https://owasp.org/Top10/).
Each control names the code that implements it and, where there is one, the test that proves it.

## Reporting a vulnerability

This is a portfolio project, but reports are welcome: open a
[private security advisory](https://github.com/cesar1/ResumeForge/security/advisories/new) on GitHub.
Please don't file a public issue for a vulnerability.

## What we protect

A user's career history: employers, dates, achievements, contact details, and the job descriptions they
paste in. The Anthropic API key, which costs money if it leaks. And the service itself, which renders PDFs
and calls a paid AI model, so both have to be protected from abuse.

## OWASP Top 10 mapping

### A01 Broken access control
- **Every query is scoped to the signed-in user** through `ICurrentUser`. An ID belonging to someone else
  behaves exactly like a missing one (`NotFoundException`), so IDs can't be probed (no IDOR).
  Tests: each feature has a "user B can't read or change user A's data" integration test
  (`ProfileServiceTests`, `ResumeServiceTests`, `AiAssistServiceTests`).
- Protected pages use `[Authorize]`; the PDF endpoint (`ResumesController`) requires sign-in
  (`ResumePdfEndpointTests`).
- AI replies are checked too: an ID Claude returns that isn't in the user's own profile is dropped
  (`ResumePrompts.ParseTailoring`).

### A02 Cryptographic failures
- HTTPS only outside Development: HTTPS redirection, HSTS, `upgrade-insecure-requests` in the CSP, and the
  sign-in cookie is `Secure`, `HttpOnly`, `SameSite=Lax` (`Program.cs`).
- Passwords are hashed by ASP.NET Core Identity (PBKDF2). The app never stores or logs them.

### A03 Injection
- **SQL:** EF Core LINQ only, always parameterized; there is no raw SQL.
- **HTML/script:** Blazor encodes all output. User and AI text is never rendered with `MarkupString`.
  Links the user enters must be `http(s)` (no `javascript:` URLs).
- **Content Security Policy** (`Security/SecurityHeaders.cs`): `script-src 'self'` with no
  `unsafe-inline` or `unsafe-eval`, so even an injected `<script>` wouldn't run. Inline styles were moved
  into `app.css` so `style-src` is `'self'` as well. Tests: `WebSecurityTests`.
- **Prompt injection:** pasted job descriptions and profile text go to Claude fenced in tags and encoded
  (`ResumePrompts.Esc`); the system prompt says tagged text is data, not instructions. The reply is only
  ever a suggestion the user has to accept, is validated against a JSON schema, and is length-capped.
  See [`docs/ai.md`](docs/ai.md).

### A04 Insecure design
- Domain aggregates (`Profile`, `ResumeVersion`) enforce their own rules; input is validated twice
  (DataAnnotations on the form, `Guard` and domain checks on the server).
- Optimistic concurrency (`rowversion`) stops two tabs from silently overwriting each other.
- AI output is never saved automatically.

### A05 Security misconfiguration
- Response headers on every request: `X-Content-Type-Options: nosniff`, `X-Frame-Options: SAMEORIGIN` and
  `frame-ancestors 'self'` (clickjacking), `Referrer-Policy: strict-origin-when-cross-origin`,
  `Permissions-Policy` (camera, microphone, geolocation and others off), and
  `Cross-Origin-Opener-Policy: same-origin`.
- The developer exception page is shown only in Development.
- `appsettings.json` holds no secrets.
- **Azure** (`infra/main.bicep`): HTTPS only, TLS 1.2 minimum, FTP and basic-auth publishing disabled, SQL
  accepts Microsoft Entra sign-ins only (no SQL logins or passwords exist), Key Vault uses Azure RBAC.

### A06 Vulnerable and outdated components
- The pipeline **fails the build** if `dotnet list package --vulnerable --include-transitive` finds any
  (`azure-pipelines.yml`).
- Dependabot opens weekly update PRs for NuGet packages and GitHub Actions (`.github/dependabot.yml`).
  Each one still goes through the pipeline and review.

### A07 Identification and authentication failures
- Passwords need at least 12 characters with mixed character types.
- **Lockout:** 5 failed sign-ins lock the account for 15 minutes, new accounts included
  (`Login.razor` passes `lockoutOnFailure: true`).
- **Rate limit:** 10 form posts per minute per IP address to any `/Account/*` page (sign-in, register,
  password reset), answered with `429` and `Retry-After` (`Security/RateLimits.cs`). Lockout protects each
  account; the rate limit slows one address guessing across many.
- Two-factor authentication (authenticator app) and passkeys are available from Account → Manage.
- Sign-in cookies expire after 8 hours of inactivity.
- Tests: `WebSecurityTests.Identity_LocksOutAfterFiveFailures_AndRequiresLongPasswords`,
  `LoginRateLimitTests`.

### A08 Software and data integrity failures
- Every change reaches `main` through a pull request that has to pass the pipeline (build, all tests,
  vulnerability scan) and be reviewed by the owner.
- Production is changed only by the pipeline, from `main`. The pipeline's identity is scoped to one resource
  group and can grant exactly one role (*Key Vault Secrets User*), enforced by an Azure role assignment
  condition. The app's database user can read and write data but not change the schema.
- Antiforgery tokens on every form post.

### A09 Security logging and monitoring failures
- Every AI request is logged to `AiGenerationLogs` with the user, feature, model and token counts, never
  the prompt text.
- Failed sign-ins and lockouts are logged by Identity.
- In Azure, requests, exceptions, dependency calls and logs go to Application Insights through OpenTelemetry
  (`Hosting/AzureHosting.cs`). The Log Analytics workspace has a daily cap.

### A10 Server-side request forgery
- The server makes outbound calls only to the Anthropic API, through the SDK with a fixed base URL. No user
  input becomes a URL the server fetches.

## Abuse limits

| What | Limit | Where |
|---|---|---|
| Form posts to `/Account/*` | 10 per minute per IP | `Security/RateLimits.cs` (global limiter) |
| PDF renders | 30 per minute per user | `Security/RateLimits.cs` (`pdf` policy) |
| AI requests, burst | 5 per minute per user | `AiBurstLimiter` (`Anthropic:RequestsPerMinute`) |
| AI requests, daily | 30 per rolling 24 hours per user | `AiAssistService` (`Anthropic:DailyRequestLimit`) |

AI requests travel over the Blazor connection rather than as separate HTTP requests, so the HTTP rate
limiter can't see them. That is why the AI service enforces its own limits. A request that fails because of
a limit or an outage doesn't count against the daily allowance.

**Behind App Service**, the connection's remote address is the platform's front end, not the visitor.
`Hosting/AzureHosting.cs` turns on forwarded headers when the app runs on App Service (`WEBSITE_SITE_NAME`
is set) and accepts exactly one `X-Forwarded-For` hop: the entry the front end appends. Addresses a client
puts in the header itself are ignored, so a visitor can't dodge the limit by inventing new ones.
Tests: `AppServiceForwardedHeadersTests`.

## Secrets

- **Locally:** the Anthropic key is in the Web project's user-secrets (`Anthropic:ApiKey`), stored in the
  Windows profile, outside the repository.
- **In Azure:** set `KeyVault:Uri` and the app loads secrets from Azure Key Vault using
  `DefaultAzureCredential` with the app's user-assigned managed identity (`AZURE_CLIENT_ID`), so there is
  no credential to store. Name the secret `Anthropic--ApiKey`; Key Vault uses `--` where configuration uses
  `:`. Bicep gives the identity the *Key Vault Secrets User* role. The same identity signs in to SQL.
- **Deployment:** Azure DevOps reaches Azure through workload identity federation, so there is no client
  secret. See [`docs/deployment.md`](docs/deployment.md).
- GitHub secret scanning and push protection are on for the repository.
- CI never has an API key: tests replace Claude with `FakeAiClient`. The pipeline's throwaway SQL Server
  password is random and marked secret.

## Static analysis

- **CodeQL** (`.github/workflows/codeql.yml`, `security-extended` queries) scans every pull request and
  `main` weekly. Findings appear under Security → Code scanning.
- The .NET analyzers run at `latest-recommended` with warnings as errors, so security rules (CA2100, CA3xxx,
  CA5xxx) fail the build.
