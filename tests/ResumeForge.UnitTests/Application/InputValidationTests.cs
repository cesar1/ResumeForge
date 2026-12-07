using System.ComponentModel.DataAnnotations;
using ResumeForge.Application.Profiles;

namespace ResumeForge.UnitTests.Application;

/// <summary>The same checks Blazor's DataAnnotationsValidator runs on the forms.</summary>
public class InputValidationTests
{
    private static List<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void WorkExperience_NoEndAndNotCurrent_AsksForOne()
    {
        var input = new WorkExperienceInput { Employer = "Contoso", JobTitle = "Dev", Start = new DateOnly(2020, 1, 1) };

        var error = Assert.Single(Validate(input));
        Assert.Contains(nameof(WorkExperienceInput.End), error.MemberNames);
    }

    [Fact]
    public void WorkExperience_EndBeforeStart_IsInvalid()
    {
        var input = new WorkExperienceInput
        {
            Employer = "Contoso", JobTitle = "Dev", Start = new DateOnly(2020, 6, 1), End = new DateOnly(2020, 1, 1),
        };

        Assert.Single(Validate(input));
    }

    [Fact]
    public void WorkExperience_CurrentJob_IsValidWithoutEnd()
    {
        var input = new WorkExperienceInput { Employer = "Contoso", JobTitle = "Dev", Start = new DateOnly(2020, 1, 1), IsCurrent = true };

        Assert.Empty(Validate(input));
    }

    [Fact]
    public void ContactInfo_MissingName_And_BadUrl_AreBothReported()
    {
        var input = new ContactInfoInput { FullName = "", LinkedInUrl = "not a url" };

        var members = Validate(input).SelectMany(r => r.MemberNames).ToList();
        Assert.Contains(nameof(ContactInfoInput.FullName), members);
        Assert.Contains(nameof(ContactInfoInput.LinkedInUrl), members);
    }

    [Fact]
    public void Bullet_OverLimit_IsInvalid() =>
        Assert.NotEmpty(Validate(new BulletInput { Text = new string('x', 301) }));
}
