# Database design

ResumeForge stores sign-in accounts and resume data in one SQL Server database, managed with
EF Core code-first migrations (`src/ResumeForge.Infrastructure/Persistence/Migrations`).

## Entity relationships

```mermaid
erDiagram
    AspNetUsers ||--o| Profiles : "owns"
    Profiles ||--o{ WorkExperiences : has
    WorkExperiences ||--o{ Bullets : has
    Profiles ||--o{ Educations : has
    Profiles ||--o{ Skills : has
    Profiles ||--o{ Certifications : has
    Profiles ||--o{ Projects : has
    Profiles ||--o{ ResumeVersions : has
    ResumeVersions ||--o{ ResumeVersionItems : includes
    AspNetUsers ||--o{ AiGenerationLogs : "AI usage"

    Profiles {
        int Id PK
        nvarchar450 UserId FK "unique"
        nvarchar100 FullName
        nvarchar150 Headline
        nvarchar256 Email
        nvarchar30 Phone
        nvarchar100 Location
        nvarchar300 LinkedInUrl
        nvarchar300 WebsiteUrl
        nvarchar2000 Summary
        datetime2 CreatedUtc
        datetime2 UpdatedUtc
        rowversion RowVersion
    }
    WorkExperiences {
        int Id PK
        int ProfileId FK
        nvarchar150 Employer
        nvarchar150 JobTitle
        nvarchar100 Location
        date StartDate
        date EndDate "NULL = Present"
        int SortOrder
    }
    Bullets {
        int Id PK
        int WorkExperienceId FK
        nvarchar300 Text
        int SortOrder
    }
    Educations {
        int Id PK
        int ProfileId FK
        nvarchar150 Institution
        nvarchar150 Degree
        nvarchar150 FieldOfStudy
        date StartDate
        date EndDate
        int SortOrder
    }
    Skills {
        int Id PK
        int ProfileId FK
        nvarchar50 Name "unique per profile"
        nvarchar50 Category
        int SortOrder
    }
    Certifications {
        int Id PK
        int ProfileId FK
        nvarchar150 Name
        nvarchar100 Issuer
        date IssuedDate
        date ExpiresDate
        nvarchar300 CredentialUrl
        int SortOrder
    }
    Projects {
        int Id PK
        int ProfileId FK
        nvarchar150 Name
        nvarchar1000 Description
        nvarchar300 Url
        int SortOrder
    }
    ResumeVersions {
        int Id PK
        int ProfileId FK
        nvarchar100 Title
        nvarchar20 Template "Classic | Modern"
        datetime2 CreatedUtc
        datetime2 UpdatedUtc
    }
    ResumeVersionItems {
        int ResumeVersionId PK,FK
        nvarchar20 Type PK "WorkExperience, Bullet, Skill..."
        int ItemId PK "Id in the table named by Type"
    }
```

## Constraints and indexes

| Object | Purpose |
|---|---|
| `IX_Profiles_UserId` (unique) | Exactly one profile per user; fast lookup of "my profile" |
| `IX_Skills_ProfileId_Name` (unique) | No duplicate skills on one profile (also checked case-insensitively in the domain) |
| `IX_<Section>_ProfileId_SortOrder` | Sections are always read for one profile in display order |
| `IX_Bullets_WorkExperienceId_SortOrder` | Same, for bullets within a job |
| `CK_WorkExperiences_EndAfterStart` | `EndDate IS NULL OR EndDate >= StartDate` |
| `CK_Educations_EndAfterStart`, `CK_Certifications_ExpiresAfterIssued` | Same rule where both dates are optional |
| Foreign keys, `ON DELETE CASCADE` | Deleting an account removes its profile and everything under it |
| `Profiles.RowVersion` | Optimistic concurrency: a save based on stale data fails instead of overwriting |
| `IX_ResumeVersions_ProfileId` | Listing "my resumes" |
| `PK_ResumeVersionItems (ResumeVersionId, Type, ItemId)` | An item can only be selected once per resume; the key doubles as the lookup index |
| `IX_AiGenerationLogs_UserId_CreatedUtc` | "How many AI requests in the last 24 hours?", asked before every AI call |

## Design decisions

- **One aggregate.** `Profile` is the aggregate root. Every section is loaded and saved through it, so
  business rules live in one place (`src/ResumeForge.Domain/Profiles/Profile.cs`) no matter which page made the change.
- **Data isolation by construction.** All reads go through one query filtered by the signed-in user's ID
  (`ProfileService.LoadAsync`). A section ID from someone else's profile is simply not found, so guessing IDs in
  a request can't read or change another user's data. Covered by `ProfileServiceTests.UserB_CannotReadOrChange_UserAsData`.
- **Bullets in their own table** (first normal form) rather than a delimited text column, so each can be
  reordered, edited or rewritten by the AI individually.
- **No shared skills lookup table.** Skills are each user's own free text; a global table would add joins
  and moderation problems for no benefit at this scale.
- **Integer identity keys** — small and fast to join. `UserId` is a string because ASP.NET Core Identity defines it.
- **`date`, not `datetime`**, for resume dates (month precision; the domain normalizes to the 1st).
  `DateRange` is mapped as an EF Core *complex type* — two columns on `WorkExperiences`, not a separate table.
- **Explicit column lengths everywhere** (shared constants in `FieldLengths.cs`) instead of `nvarchar(max)`,
  so the forms, the domain and the database agree, and oversized input is rejected early.
- **Minimal personal data.** City-level location only; nothing a resume doesn't need.
- **A resume version is a selection, not a copy.** `ResumeVersions` stores a title, a template and which
  profile items to include; the PDF is rendered from the live profile. Fixing a typo in the profile fixes
  every resume, and there is no duplicated text to drift out of sync.
- **Polymorphic item references (`Type` + `ItemId`) instead of six join tables.** The trade-off: SQL Server
  can't enforce a foreign key on `ItemId`. That is handled in code instead — saving keeps only IDs that exist
  in the signed-in user's own profile, and rendering ignores IDs whose item has since been deleted
  (covered by `ResumeServiceTests`). Real foreign keys from six tables back to one profile would also hit
  SQL Server's "multiple cascade paths" restriction.
- **`AiGenerationLogs` holds counts, not content**: user, feature, model, token counts, success, time. No prompt or
  reply text, so resume content and pasted job descriptions aren't stored twice. Rows cascade-delete with the account.
  See [`ai.md`](ai.md).
- **New resumes start with everything selected**; you untick what a given job doesn't need. A bullet only
  appears when its job is selected too.

## Working with migrations

```powershell
# create a migration after changing the model
dotnet ef migrations add <Name> --project src/ResumeForge.Infrastructure --startup-project src/ResumeForge.Web --output-dir Persistence/Migrations

# apply to your local database (LocalDB by default)
dotnet ef database update --project src/ResumeForge.Infrastructure --startup-project src/ResumeForge.Web
```

`dotnet ef` is pinned as a local tool (`dotnet-tools.json`); run `dotnet tool restore` once after cloning.
