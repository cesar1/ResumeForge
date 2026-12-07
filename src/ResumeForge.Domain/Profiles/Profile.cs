using ResumeForge.Domain.Common;

namespace ResumeForge.Domain.Profiles;

/// <summary>Values for the resume header. Used to create or update a <see cref="Profile"/>.</summary>
public sealed record ContactInfo(
    string FullName,
    string? Headline,
    string? Email,
    string? Phone,
    string? Location,
    string? LinkedInUrl,
    string? WebsiteUrl,
    string? Summary);

/// <summary>
/// One user's resume data: the header plus every section. This is the <em>aggregate root</em> —
/// sections are only changed through methods here, and the whole profile is loaded and saved together.
/// </summary>
public sealed class Profile : Entity
{
    private readonly List<WorkExperience> _workExperiences = [];
    private readonly List<Education> _educations = [];
    private readonly List<Skill> _skills = [];
    private readonly List<Certification> _certifications = [];
    private readonly List<Project> _projects = [];

    private Profile() { } // for EF Core

    public Profile(string userId, ContactInfo contact, DateTime utcNow)
    {
        UserId = Guard.Required(userId, "User", 450);
        CreatedUtc = utcNow;
        UpdateContactInfo(contact, utcNow);
    }

    /// <summary>The ASP.NET Core Identity user who owns this profile.</summary>
    public string UserId { get; private set; } = "";

    public string FullName { get; private set; } = "";
    public string? Headline { get; private set; }
    public string? Email { get; private set; }
    public string? Phone { get; private set; }
    public string? Location { get; private set; }
    public string? LinkedInUrl { get; private set; }
    public string? WebsiteUrl { get; private set; }
    public string? Summary { get; private set; }

    public DateTime CreatedUtc { get; private set; }
    public DateTime UpdatedUtc { get; private set; }

    /// <summary>SQL Server rowversion: changes on every save, used to detect conflicting edits.</summary>
    public ulong Version { get; private set; }

    public IReadOnlyList<WorkExperience> WorkExperiences => _workExperiences;
    public IReadOnlyList<Education> Educations => _educations;
    public IReadOnlyList<Skill> Skills => _skills;
    public IReadOnlyList<Certification> Certifications => _certifications;
    public IReadOnlyList<Project> Projects => _projects;

    public void UpdateContactInfo(ContactInfo contact, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(contact);
        FullName = Guard.Required(contact.FullName, "Full name", FieldLengths.Name);
        Headline = Guard.Optional(contact.Headline, "Headline", FieldLengths.Title);
        Email = Guard.Optional(contact.Email, "Email", FieldLengths.Email);
        if (Email is not null && !IsPlausibleEmail(Email))
        {
            throw new DomainValidationException("Email doesn't look like a valid email address.");
        }

        Phone = Guard.Optional(contact.Phone, "Phone", FieldLengths.Phone);
        Location = Guard.Optional(contact.Location, "Location", FieldLengths.Location);
        LinkedInUrl = Guard.OptionalUrl(contact.LinkedInUrl, "LinkedIn URL", FieldLengths.Url);
        WebsiteUrl = Guard.OptionalUrl(contact.WebsiteUrl, "Website URL", FieldLengths.Url);
        Summary = Guard.Optional(contact.Summary, "Summary", FieldLengths.Summary);
        Touch(utcNow);
    }

    // ---- Work experience & bullets -------------------------------------------------------

    public WorkExperience AddWorkExperience(string employer, string jobTitle, string? location, DateRange period, DateTime utcNow)
    {
        Touch(utcNow);
        return OrderedList.Append(_workExperiences, new WorkExperience(employer, jobTitle, location, period));
    }

    public void UpdateWorkExperience(int id, string employer, string jobTitle, string? location, DateRange period, DateTime utcNow)
    {
        Job(id).Update(employer, jobTitle, location, period);
        Touch(utcNow);
    }

    public void RemoveWorkExperience(int id, DateTime utcNow)
    {
        OrderedList.Remove(_workExperiences, id, "Work experience");
        Touch(utcNow);
    }

    public void MoveWorkExperience(int id, int offset, DateTime utcNow)
    {
        OrderedList.Move(_workExperiences, id, offset, "Work experience");
        Touch(utcNow);
    }

    public Bullet AddBullet(int workExperienceId, string text, DateTime utcNow)
    {
        var bullet = Job(workExperienceId).AddBullet(text);
        Touch(utcNow);
        return bullet;
    }

    public void UpdateBullet(int workExperienceId, int bulletId, string text, DateTime utcNow)
    {
        Job(workExperienceId).GetBullet(bulletId).Update(text);
        Touch(utcNow);
    }

    public void RemoveBullet(int workExperienceId, int bulletId, DateTime utcNow)
    {
        Job(workExperienceId).RemoveBullet(bulletId);
        Touch(utcNow);
    }

    public void MoveBullet(int workExperienceId, int bulletId, int offset, DateTime utcNow)
    {
        Job(workExperienceId).MoveBullet(bulletId, offset);
        Touch(utcNow);
    }

    // ---- Education -----------------------------------------------------------------------

    public Education AddEducation(string institution, string? degree, string? fieldOfStudy, DateOnly? start, DateOnly? end, DateTime utcNow)
    {
        Touch(utcNow);
        return OrderedList.Append(_educations, new Education(institution, degree, fieldOfStudy, start, end));
    }

    public void UpdateEducation(int id, string institution, string? degree, string? fieldOfStudy, DateOnly? start, DateOnly? end, DateTime utcNow)
    {
        OrderedList.Find(_educations, id, "Education").Update(institution, degree, fieldOfStudy, start, end);
        Touch(utcNow);
    }

    public void RemoveEducation(int id, DateTime utcNow)
    {
        OrderedList.Remove(_educations, id, "Education");
        Touch(utcNow);
    }

    public void MoveEducation(int id, int offset, DateTime utcNow)
    {
        OrderedList.Move(_educations, id, offset, "Education");
        Touch(utcNow);
    }

    // ---- Skills --------------------------------------------------------------------------

    public Skill AddSkill(string name, string? category, DateTime utcNow)
    {
        var skill = new Skill(name, category);
        EnsureSkillIsUnique(skill.Name, exceptId: null);
        Touch(utcNow);
        return OrderedList.Append(_skills, skill);
    }

    public void UpdateSkill(int id, string name, string? category, DateTime utcNow)
    {
        var skill = OrderedList.Find(_skills, id, "Skill");
        EnsureSkillIsUnique(name?.Trim() ?? "", exceptId: id);
        skill.Update(name!, category);
        Touch(utcNow);
    }

    public void RemoveSkill(int id, DateTime utcNow)
    {
        OrderedList.Remove(_skills, id, "Skill");
        Touch(utcNow);
    }

    public void MoveSkill(int id, int offset, DateTime utcNow)
    {
        OrderedList.Move(_skills, id, offset, "Skill");
        Touch(utcNow);
    }

    // ---- Certifications ------------------------------------------------------------------

    public Certification AddCertification(string name, string? issuer, DateOnly? issued, DateOnly? expires, string? credentialUrl, DateTime utcNow)
    {
        Touch(utcNow);
        return OrderedList.Append(_certifications, new Certification(name, issuer, issued, expires, credentialUrl));
    }

    public void UpdateCertification(int id, string name, string? issuer, DateOnly? issued, DateOnly? expires, string? credentialUrl, DateTime utcNow)
    {
        OrderedList.Find(_certifications, id, "Certification").Update(name, issuer, issued, expires, credentialUrl);
        Touch(utcNow);
    }

    public void RemoveCertification(int id, DateTime utcNow)
    {
        OrderedList.Remove(_certifications, id, "Certification");
        Touch(utcNow);
    }

    public void MoveCertification(int id, int offset, DateTime utcNow)
    {
        OrderedList.Move(_certifications, id, offset, "Certification");
        Touch(utcNow);
    }

    // ---- Projects ------------------------------------------------------------------------

    public Project AddProject(string name, string? description, string? url, DateTime utcNow)
    {
        Touch(utcNow);
        return OrderedList.Append(_projects, new Project(name, description, url));
    }

    public void UpdateProject(int id, string name, string? description, string? url, DateTime utcNow)
    {
        OrderedList.Find(_projects, id, "Project").Update(name, description, url);
        Touch(utcNow);
    }

    public void RemoveProject(int id, DateTime utcNow)
    {
        OrderedList.Remove(_projects, id, "Project");
        Touch(utcNow);
    }

    public void MoveProject(int id, int offset, DateTime utcNow)
    {
        OrderedList.Move(_projects, id, offset, "Project");
        Touch(utcNow);
    }

    // ---- Helpers -------------------------------------------------------------------------

    private WorkExperience Job(int id) => OrderedList.Find(_workExperiences, id, "Work experience");

    private void Touch(DateTime utcNow) => UpdatedUtc = utcNow;

    private void EnsureSkillIsUnique(string name, int? exceptId)
    {
        if (_skills.Exists(s => s.Id != exceptId && string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new DomainValidationException($"\"{name}\" is already in your skills.");
        }
    }

    // Deliberately loose: one "@" with text on both sides and a dot in the domain. The real
    // check that an address works is sending mail to it, which a resume doesn't need.
    private static bool IsPlausibleEmail(string email)
    {
        var at = email.IndexOf('@', StringComparison.Ordinal);
        return at > 0
            && at == email.LastIndexOf('@')
            && email.IndexOf('.', at) > at + 1
            && !email.EndsWith('.')
            && !email.Contains(' ', StringComparison.Ordinal);
    }
}
