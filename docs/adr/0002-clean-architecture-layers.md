# 0002 — Four projects, dependencies pointing inward

**Status:** Accepted

## Context
The domain has real rules: date ranges, ordering, which items a resume version includes, concurrency. They
must hold whichever page or service changes the data, and stay testable without a database or web server.

## Decision
Split the solution into Domain → Application → Infrastructure → Web, with dependencies pointing inward.
`Profile` and `ResumeVersion` are aggregate roots that change only through methods. Infrastructure types
are `internal`, exposed through Application interfaces.

## Consequences
- Domain rules and prompt building are unit-tested in isolation; persistence and isolation between users
  are tested against real SQL Server.
- EF Core maps private fields and internal constructors, which takes some extra configuration.
- More projects than a single-project app needs at this size. The boundaries are a deliberate part of what
  this portfolio demonstrates.
