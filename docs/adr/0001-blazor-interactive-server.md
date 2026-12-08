# 0001 — Blazor Web App with Interactive Server rendering

**Status:** Accepted

## Context
The app is form-heavy: a profile editor, resume versions, and AI suggestions that the user accepts item by
item. It needs rich interactivity, but it's built by one C# developer, and its data and the Claude API key
must stay on the server.

## Decision
Use a Blazor Web App (.NET 10) with **Interactive Server** rendering. ASP.NET Core Identity pages render
statically; protected pages opt in with `@rendermode InteractiveServer`. PDFs come from a small MVC
controller.

## Consequences
- One language and one process for UI and logic. Components call application services directly, with no
  public JSON API to secure, version or document.
- Secrets and data never reach the browser; the client receives only rendered UI updates.
- Each open tab holds a server-side circuit and a WebSocket. That costs server memory and needs sticky
  sessions (ARR affinity) if the app ever scales out. That's acceptable at portfolio scale.
- Calls over the circuit bypass the HTTP rate limiter, so AI limits are enforced in the service itself
  (see `SECURITY.md`).
- DbContexts must be short-lived (factory), since a circuit outlives a request.
