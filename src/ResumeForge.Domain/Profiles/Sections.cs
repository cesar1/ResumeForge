using ResumeForge.Domain.Common;

namespace ResumeForge.Domain.Profiles;

// The resume sections owned by a Profile. They are only created and changed through Profile
// (constructors and setters are internal), so every rule runs no matter which screen did the edit.

public sealed class WorkExperience : OrderedEntity
{
    private readonly List<Bullet> _bullets = [];

    private WorkExperience() { } // for EF Core

    internal WorkExperience(string employer, string jobTitle, string? location, DateRange period) =>
        Update(employer, jobTitle, location, period);

    public string Employer { get; private set; } = "";
    public string JobTitle { get; private set; } = "";
    public string? Location { get; private set; }
    public DateRange Period { get; private set; } = null!;

    public IReadOnlyList<Bullet> Bullets => _bullets;

    internal void Update(string employer, string jobTitle, string? location, DateRange period)
    {
        ArgumentNullException.ThrowIfNull(period);
        Employer = Guard.Required(employer, "Employer", FieldLengths.Title);
        JobTitle = Guard.Required(jobTitle, "Job title", FieldLengths.Title);
        Location = Guard.Optional(location, "Location", FieldLengths.Location);
        Period = period;
    }

    internal Bullet AddBullet(string text) => OrderedList.Append(_bullets, new Bullet(text));
    internal Bullet GetBullet(int id) => OrderedList.Find(_bullets, id, "Bullet");
    internal void RemoveBullet(int id) => OrderedList.Remove(_bullets, id, "Bullet");
    internal void MoveBullet(int id, int offset) => OrderedList.Move(_bullets, id, offset, "Bullet");
}

public sealed class Bullet : OrderedEntity
{
    private Bullet() { }

    internal Bullet(string text) => Update(text);

    public string Text { get; private set; } = "";

    internal void Update(string text) => Text = Guard.Required(text, "Bullet", FieldLengths.Bullet);
}

public sealed class Education : OrderedEntity
{
    private Education() { }

    internal Education(string institution, string? degree, string? fieldOfStudy, DateOnly? start, DateOnly? end) =>
        Update(institution, degree, fieldOfStudy, start, end);

    public string Institution { get; private set; } = "";
    public string? Degree { get; private set; }
    public string? FieldOfStudy { get; private set; }
    public DateOnly? StartDate { get; private set; }
    public DateOnly? EndDate { get; private set; }

    internal void Update(string institution, string? degree, string? fieldOfStudy, DateOnly? start, DateOnly? end)
    {
        Guard.DateOrder(start, end, "Education");
        Institution = Guard.Required(institution, "Institution", FieldLengths.Title);
        Degree = Guard.Optional(degree, "Degree", FieldLengths.Title);
        FieldOfStudy = Guard.Optional(fieldOfStudy, "Field of study", FieldLengths.Title);
        StartDate = start;
        EndDate = end;
    }
}

public sealed class Skill : OrderedEntity
{
    private Skill() { }

    internal Skill(string name, string? category) => Update(name, category);

    public string Name { get; private set; } = "";
    public string? Category { get; private set; }

    internal void Update(string name, string? category)
    {
        Name = Guard.Required(name, "Skill", FieldLengths.SkillName);
        Category = Guard.Optional(category, "Category", FieldLengths.SkillCategory);
    }
}

public sealed class Certification : OrderedEntity
{
    private Certification() { }

    internal Certification(string name, string? issuer, DateOnly? issued, DateOnly? expires, string? credentialUrl) =>
        Update(name, issuer, issued, expires, credentialUrl);

    public string Name { get; private set; } = "";
    public string? Issuer { get; private set; }
    public DateOnly? IssuedDate { get; private set; }
    public DateOnly? ExpiresDate { get; private set; }
    public string? CredentialUrl { get; private set; }

    internal void Update(string name, string? issuer, DateOnly? issued, DateOnly? expires, string? credentialUrl)
    {
        Guard.DateOrder(issued, expires, "Certification");
        Name = Guard.Required(name, "Certification", FieldLengths.Title);
        Issuer = Guard.Optional(issuer, "Issuer", FieldLengths.Issuer);
        CredentialUrl = Guard.OptionalUrl(credentialUrl, "Credential URL", FieldLengths.Url);
        IssuedDate = issued;
        ExpiresDate = expires;
    }
}

public sealed class Project : OrderedEntity
{
    private Project() { }

    internal Project(string name, string? description, string? url) => Update(name, description, url);

    public string Name { get; private set; } = "";
    public string? Description { get; private set; }
    public string? Url { get; private set; }

    internal void Update(string name, string? description, string? url)
    {
        Name = Guard.Required(name, "Project name", FieldLengths.Title);
        Description = Guard.Optional(description, "Description", FieldLengths.ProjectDescription);
        Url = Guard.OptionalUrl(url, "Project URL", FieldLengths.Url);
    }
}
