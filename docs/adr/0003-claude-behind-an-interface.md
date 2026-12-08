# 0003 — Claude behind one interface; AI output is only ever a suggestion

**Status:** Accepted

## Context
The AI features send personal career data to a paid external model and get back text that could be wrong,
invented, or steered by a prompt-injected job description.

## Decision
`IResumeAiClient` (`ClaudeResumeAiClient`, the official Anthropic C# SDK) is the only class that talks to
Anthropic. Everything else goes through `IAiAssistService`, which enforces limits, builds prompts without
contact details, fences user text as data, and validates replies against a schema and the user's own
profile. Suggestions are shown for review and are never saved automatically.

## Consequences
- Tests replace the client with `FakeAiClient`, so CI never needs a key or spends money.
- The provider or model could change in one class.
- The user is always the last check on accuracy, which costs one extra click per accepted item.
- Details: [`../ai.md`](../ai.md).
