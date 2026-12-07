using System.ComponentModel.DataAnnotations;
using ResumeForge.Domain.Profiles;

namespace ResumeForge.Application.Profiles;

// Form models bound by the Blazor pages. The attributes give instant, friendly messages in the browser;
// the domain repeats the important rules, so a bad request that skips the form is still rejected.

public sealed class ContactInfoInput
{
    [Required(ErrorMessage = "Full name is required.")]
    [StringLength(FieldLengths.Name)]
    public string FullName { get; set; } = "";

    [StringLength(FieldLengths.Title)]
    public string? Headline { get; set; }

    [EmailAddress, StringLength(FieldLengths.Email)]
    public string? Email { get; set; }

    [Phone, StringLength(FieldLengths.Phone)]
    public string? Phone { get; set; }

    [StringLength(FieldLengths.Location)]
    public string? Location { get; set; }

    [Url(ErrorMessage = "Enter a full address starting with https://"), StringLength(FieldLengths.Url)]
    public string? LinkedInUrl { get; set; }

    [Url(ErrorMessage = "Enter a full address starting with https://"), StringLength(FieldLengths.Url)]
    public string? WebsiteUrl { get; set; }

    [StringLength(FieldLengths.Summary)]
    public string? Summary { get; set; }

    public ContactInfo ToDomain() => new(FullName, Headline, Email, Phone, Location, LinkedInUrl, WebsiteUrl, Summary);
}

public sealed class WorkExperienceInput : IValidatableObject
{
    [Required, StringLength(FieldLengths.Title)]
    public string Employer { get; set; } = "";

    [Required(ErrorMessage = "Job title is required."), StringLength(FieldLengths.Title)]
    public string JobTitle { get; set; } = "";

    [StringLength(FieldLengths.Location)]
    public string? Location { get; set; }

    [Required(ErrorMessage = "Start month is required.")]
    public DateOnly? Start { get; set; }

    /// <summary>Ignored when <see cref="IsCurrent"/> is true.</summary>
    public DateOnly? End { get; set; }

    public bool IsCurrent { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!IsCurrent && End is null)
        {
            yield return new ValidationResult("Enter an end month or tick \"I currently work here\".", [nameof(End)]);
        }
        else if (!IsCurrent && Start is { } s && End is { } e && e < s)
        {
            yield return new ValidationResult("End month can't be before the start month.", [nameof(End)]);
        }
    }
}

public sealed class BulletInput
{
    [Required(ErrorMessage = "Bullet text is required.")]
    [StringLength(FieldLengths.Bullet, ErrorMessage = "Keep bullets to {1} characters or fewer.")]
    public string Text { get; set; } = "";
}

public sealed class EducationInput : IValidatableObject
{
    [Required, StringLength(FieldLengths.Title)]
    public string Institution { get; set; } = "";

    [StringLength(FieldLengths.Title)]
    public string? Degree { get; set; }

    [StringLength(FieldLengths.Title)]
    public string? FieldOfStudy { get; set; }

    public DateOnly? Start { get; set; }
    public DateOnly? End { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Start is { } s && End is { } e && e < s)
        {
            yield return new ValidationResult("End date can't be before the start date.", [nameof(End)]);
        }
    }
}

public sealed class SkillInput
{
    [Required(ErrorMessage = "Skill name is required."), StringLength(FieldLengths.SkillName)]
    public string Name { get; set; } = "";

    [StringLength(FieldLengths.SkillCategory)]
    public string? Category { get; set; }
}

public sealed class CertificationInput : IValidatableObject
{
    [Required(ErrorMessage = "Certification name is required."), StringLength(FieldLengths.Title)]
    public string Name { get; set; } = "";

    [StringLength(FieldLengths.Issuer)]
    public string? Issuer { get; set; }

    public DateOnly? Issued { get; set; }
    public DateOnly? Expires { get; set; }

    [Url(ErrorMessage = "Enter a full address starting with https://"), StringLength(FieldLengths.Url)]
    public string? CredentialUrl { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Issued is { } i && Expires is { } e && e < i)
        {
            yield return new ValidationResult("Expiry date can't be before the issue date.", [nameof(Expires)]);
        }
    }
}

public sealed class ProjectInput
{
    [Required(ErrorMessage = "Project name is required."), StringLength(FieldLengths.Title)]
    public string Name { get; set; } = "";

    [StringLength(FieldLengths.ProjectDescription)]
    public string? Description { get; set; }

    [Url(ErrorMessage = "Enter a full address starting with https://"), StringLength(FieldLengths.Url)]
    public string? Url { get; set; }
}
