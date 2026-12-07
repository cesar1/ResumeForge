using ResumeForge.Domain.Common;
using ResumeForge.Domain.Profiles;

namespace ResumeForge.UnitTests.Domain;

public class ProfileTests
{
    private static readonly DateTime Now = new(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);

    private static ContactInfo Contact(string fullName = "Ada Lovelace", string? email = null, string? linkedIn = null) =>
        new(fullName, null, email, null, null, linkedIn, null, null);

    private static Profile NewProfile() => new("user-1", Contact(), Now);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithoutName_IsRejected(string name)
    {
        var ex = Assert.Throws<DomainValidationException>(() => new Profile("user-1", Contact(name), Now));
        Assert.Contains("Full name", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Create_TrimsValues_AndStampsTimes()
    {
        var profile = new Profile("user-1", Contact("  Ada Lovelace  "), Now);

        Assert.Equal("Ada Lovelace", profile.FullName);
        Assert.Equal(Now, profile.CreatedUtc);
        Assert.Equal(Now, profile.UpdatedUtc);
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("a@b")]
    [InlineData("two@@example.com")]
    [InlineData("spaces in@example.com")]
    public void UpdateContactInfo_InvalidEmail_IsRejected(string email)
    {
        var profile = NewProfile();
        Assert.Throws<DomainValidationException>(() => profile.UpdateContactInfo(Contact(email: email), Now));
    }

    [Theory]
    [InlineData("javascript:alert(1)")] // would run script if rendered as a link
    [InlineData("data:text/html,hi")]
    [InlineData("/relative/path")]
    [InlineData("ftp://example.com")]
    public void UpdateContactInfo_UnsafeOrRelativeUrl_IsRejected(string url)
    {
        var profile = NewProfile();
        Assert.Throws<DomainValidationException>(() => profile.UpdateContactInfo(Contact(linkedIn: url), Now));
    }

    [Fact]
    public void UpdateContactInfo_TooLongName_IsRejected()
    {
        var profile = NewProfile();
        var tooLong = new string('x', FieldLengths.Name + 1);
        Assert.Throws<DomainValidationException>(() => profile.UpdateContactInfo(Contact(tooLong), Now));
    }

    [Fact]
    public void AddWorkExperience_AppendsInOrder()
    {
        var profile = NewProfile();
        var period = new DateRange(new DateOnly(2020, 1, 1));

        profile.AddWorkExperience("Contoso", "Developer", null, period, Now);
        profile.AddWorkExperience("Fabrikam", "Senior Developer", "Denver, CO", period, Now);

        Assert.Equal([0, 1], profile.WorkExperiences.Select(w => w.SortOrder));
        Assert.Equal("Fabrikam", profile.WorkExperiences[1].Employer);
    }

    [Fact]
    public void Bullet_LongerThanLimit_IsRejected()
    {
        var profile = NewProfile();
        var job = profile.AddWorkExperience("Contoso", "Developer", null, new DateRange(new DateOnly(2020, 1, 1)), Now);
        TestIds.Assign(job, 10);

        Assert.Throws<DomainValidationException>(() => profile.AddBullet(10, new string('x', FieldLengths.Bullet + 1), Now));
    }

    [Fact]
    public void MoveAndRemoveBullets_KeepOrderContiguous()
    {
        var profile = NewProfile();
        var job = profile.AddWorkExperience("Contoso", "Developer", null, new DateRange(new DateOnly(2020, 1, 1)), Now);
        TestIds.Assign(job, 10);
        TestIds.Assign(profile.AddBullet(10, "First", Now), 1);
        TestIds.Assign(profile.AddBullet(10, "Second", Now), 2);
        TestIds.Assign(profile.AddBullet(10, "Third", Now), 3);

        profile.MoveBullet(10, 3, -2, Now); // Third to the top
        Assert.Equal(["Third", "First", "Second"], Ordered(job));

        profile.RemoveBullet(10, 1, Now); // remove "First"
        Assert.Equal(["Third", "Second"], Ordered(job));
        Assert.Equal([0, 1], job.Bullets.OrderBy(b => b.SortOrder).Select(b => b.SortOrder));
    }

    [Fact]
    public void Move_PastTheEnds_IsClamped()
    {
        var profile = NewProfile();
        TestIds.Assign(profile.AddSkill("C#", null, Now), 1);
        TestIds.Assign(profile.AddSkill("SQL", null, Now), 2);

        profile.MoveSkill(1, -5, Now); // already first

        Assert.Equal(["C#", "SQL"], profile.Skills.OrderBy(s => s.SortOrder).Select(s => s.Name));
    }

    [Fact]
    public void AddSkill_DuplicateIgnoringCase_IsRejected()
    {
        var profile = NewProfile();
        profile.AddSkill("C#", "Languages", Now);

        var ex = Assert.Throws<DomainValidationException>(() => profile.AddSkill("c#", null, Now));
        Assert.Contains("already", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Education_EndBeforeStart_IsRejected() =>
        Assert.Throws<DomainValidationException>(() =>
            NewProfile().AddEducation("State University", "B.S.", null, new DateOnly(2010, 9, 1), new DateOnly(2009, 5, 1), Now));

    [Fact]
    public void UnknownItem_ThrowsNotFound() =>
        Assert.Throws<NotFoundException>(() => NewProfile().RemoveProject(999, Now));

    private static string[] Ordered(WorkExperience job) => [.. job.Bullets.OrderBy(b => b.SortOrder).Select(b => b.Text)];
}
