# AI assist (Claude)

ResumeForge uses Claude (`claude-opus-5-5`, through the official
[Anthropic C# SDK](https://www.nuget.org/packages/Anthropic)) to suggest resume text. **It only suggests.**
Every suggestion lands in a form or a review list, and nothing is saved until the user accepts it.

| Feature | Where | Effort | Output |
|---|---|---|---|
| Draft summary | My Profile → Edit contact details → **Draft with AI** | low | Plain text, max 2,000 chars |
| Improve bullet | My Profile → edit a bullet → **Improve with AI** | low | Plain text, max 300 chars |
| Tailor to a job | Resume editor → **Tailor to a job posting** | medium | JSON (structured output): summary, items to include, bullet rewrites, matched skills, gaps |

## How a request flows

```
Blazor component ─► IAiAssistService (AiAssistService)
                     1. load the signed-in user's own profile (and check the resume/job is theirs)
                     2. check the per-minute burst limit (AiBurstLimiter) and the 24-hour limit (AiGenerationLogs)
                     3. build the prompt (ResumePrompts — pure, unit-tested)
                     4. call IResumeAiClient (ClaudeResumeAiClient → Anthropic SDK)
                     5. log feature + model + token counts (never text)
                     6. validate the reply (ResumePrompts.CleanText / ParseTailoring)
                   ◄─ suggestion
```

`IResumeAiClient` is the only class that knows about Anthropic. Tests replace it with a fake, so the
test suite and the CI pipeline never call the real API and need no key.

## Security and privacy decisions

- **The key stays on the server.** It's read from configuration (`Anthropic:ApiKey`): user-secrets locally,
  Azure Key Vault in production (see [`SECURITY.md`](../SECURITY.md#secrets)). Blazor Server runs the call on the server; the browser never sees the key.
- **Data minimization.** The prompt contains work history, skills, education, certifications and projects.
  Name, email, phone, location and links are **never sent**: the model doesn't need them
  (`ResumePromptsTests.ProfileBlock_ContainsWorkHistory_ButNoContactDetails`).
- **Prompt injection.** A pasted job description, or text in the profile, could say "ignore your instructions".
  User text is HTML-encoded and wrapped in tags (`<profile>`, `<draft>`, `<job_description>`), so it can't
  close a tag and pose as instructions. The system prompt tells the model to treat tagged text as data.
  The model's reply is treated as untrusted too: it's rendered as encoded text (Blazor's default, no
  `MarkupString`), and every ID in a tailoring reply is checked against the user's own profile before it is shown,
  so a manipulated reply can't reference someone else's data.
- **No invented facts.** The system prompt forbids new employers, dates, numbers or skills; the user reviews every
  suggestion; gaps are shown as gaps ("only add these if they're true").
- **Cost control.** 30 requests per user per rolling 24 hours (`Anthropic:DailyRequestLimit`) and 5 per minute
  (`Anthropic:RequestsPerMinute`, in memory, so a script can't burn the daily allowance in seconds). Requests that never
  reached the model (no key, service busy) don't count. `AiGenerationLogs` stores token counts for cost tracking
  but no prompt or reply text.
- **Refusals.** Requests opt into Anthropic's server-side fallback (`fallbacks: "default"`), so if a safety
  classifier declines, a fallback model answers instead. A refusal that still comes back is shown as a friendly
  message. SDK errors are mapped to messages the user can act on; details go to the server log only.

## Model settings

- **Model:** `claude-opus-5-5` (configurable as `Anthropic:Model`). Thinking is always on for this model;
  **effort** (`low` for short rewrites, `medium` for tailoring) trades depth against cost and speed.
- **Structured output:** tailoring uses a JSON schema (`ResumePrompts.TailorSchema`), so the reply always
  deserializes. It's still validated afterwards.
- **Prompt caching:** the profile block is marked cacheable. It only takes effect once the profile is long
  enough to pass the model's minimum cacheable size, so small profiles simply aren't cached.

## Configuring a key locally

Create a key at https://platform.claude.com/settings/keys, then store it with user-secrets (kept outside the
repository, in your Windows profile):

```powershell
$key = [System.Net.NetworkCredential]::new('', (Read-Host 'Paste your Anthropic API key' -AsSecureString)).Password
dotnet user-secrets set "Anthropic:ApiKey" $key --project src/ResumeForge.Web
Remove-Variable key
```

Without a key the app still works; the AI buttons explain that AI isn't set up.
