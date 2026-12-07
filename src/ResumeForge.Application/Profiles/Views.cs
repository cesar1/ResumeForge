using ResumeForge.Domain.Profiles;

namespace ResumeForge.Application.Profiles;

// Read-only snapshots handed to the UI. Pages never hold live domain or EF objects, so nothing they
// do can change saved data except calling IProfileService.

public sealed record ProfileView(
    int Id,
    ulong Version,
    string FullName,
    string? Headline,
    string? Email,
    string? Phone,
    string? Location,
    string? LinkedInUrl,
    string? WebsiteUrl,
    string? Summary,
    IReadOnlyList<WorkExperienceView> WorkExperiences,
    IReadOnlyList<EducationView> Educations,
    IReadOnlyList<SkillView> Skills,
    IReadOnlyList<CertificationView> Certifications,
    IReadOnlyList<ProjectView> Projects)
{
    public ContactInfoInput ToInput() => new()
    {
        FullName = FullName, Headline = Headline, Email = Email, Phone = Phone, Location = Location,
        LinkedInUrl = LinkedInUrl, WebsiteUrl = WebsiteUrl, Summary = Summary,
    };

    public static ProfileView From(Profile p) => new(
        p.Id, p.Version, p.FullName, p.Headline, p.Email, p.Phone, p.Location, p.LinkedInUrl, p.WebsiteUrl, p.Summary,
        [.. p.WorkExperiences.OrderBy(w => w.SortOrder).Select(WorkExperienceView.From)],
        [.. p.Educations.OrderBy(e => e.SortOrder).Select(e => new EducationView(e.Id, e.Institution, e.Degree, e.FieldOfStudy, e.StartDate, e.EndDate))],
        [.. p.Skills.OrderBy(s => s.SortOrder).Select(s => new SkillView(s.Id, s.Name, s.Category))],
        [.. p.Certifications.OrderBy(c => c.SortOrder).Select(c => new CertificationView(c.Id, c.Name, c.Issuer, c.IssuedDate, c.ExpiresDate, c.CredentialUrl))],
        [.. p.Projects.OrderBy(x => x.SortOrder).Select(x => new ProjectView(x.Id, x.Name, x.Description, x.Url))]);
}

public sealed record WorkExperienceView(
    int Id, string Employer, string JobTitle, string? Location, DateOnly Start, DateOnly? End, string Period,
    IReadOnlyList<BulletView> Bullets)
{
    public WorkExperienceInput ToInput() => new()
    {
        Employer = Employer, JobTitle = JobTitle, Location = Location, Start = Start, End = End, IsCurrent = End is null,
    };

    public static WorkExperienceView From(WorkExperience w) => new(
        w.Id, w.Employer, w.JobTitle, w.Location, w.Period.Start, w.Period.End, w.Period.ToString(),
        [.. w.Bullets.OrderBy(b => b.SortOrder).Select(b => new BulletView(b.Id, b.Text))]);
}

public sealed record BulletView(int Id, string Text);

public sealed record EducationView(int Id, string Institution, string? Degree, string? FieldOfStudy, DateOnly? Start, DateOnly? End)
{
    public EducationInput ToInput() => new() { Institution = Institution, Degree = Degree, FieldOfStudy = FieldOfStudy, Start = Start, End = End };
}

public sealed record SkillView(int Id, string Name, string? Category)
{
    public SkillInput ToInput() => new() { Name = Name, Category = Category };
}

public sealed record CertificationView(int Id, string Name, string? Issuer, DateOnly? Issued, DateOnly? Expires, string? CredentialUrl)
{
    public CertificationInput ToInput() => new() { Name = Name, Issuer = Issuer, Issued = Issued, Expires = Expires, CredentialUrl = CredentialUrl };
}

public sealed record ProjectView(int Id, string Name, string? Description, string? Url)
{
    public ProjectInput ToInput() => new() { Name = Name, Description = Description, Url = Url };
}
