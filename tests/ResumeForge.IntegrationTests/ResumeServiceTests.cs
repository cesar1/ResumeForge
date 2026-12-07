using System.Text;
using Microsoft.Extensions.DependencyInjection;
using ResumeForge.Application.Profiles;
using ResumeForge.Application.Resumes;
using ResumeForge.Domain.Common;
using ResumeForge.Domain.Resumes;

namespace ResumeForge.IntegrationTests;

/// <summary>Resume versions and PDF output against a real SQL Server database.</summary>
public class ResumeServiceTests(SqlServerFixture fixture) : IClassFixture<SqlServerFixture>
{
    private IResumeService Resumes() => fixture.Services.CreateScope().ServiceProvider.GetRequiredService<IResumeService>();

    /// <summary>Signs in a new user with a profile: 2 jobs (with bullets) and 2 skills.</summary>
    private async Task<(string UserId, ProfileView Profile)> NewUserWithProfileAsync()
    {
        fixture.CurrentUser.UserId = await fixture.CreateUserAsync();
        var profiles = fixture.ProfileService();
        await profiles.SaveContactInfoAsync(new ContactInfoInput { FullName = "Ada Lovelace", Email = "ada@example.com" }, null);
        var p = await profiles.AddWorkExperienceAsync(new() { Employer = "Contoso", JobTitle = "Developer", Start = new DateOnly(2020, 1, 1), IsCurrent = true });
        await profiles.AddBulletAsync(p.WorkExperiences[0].Id, new BulletInput { Text = "Shipped the thing" });
        await profiles.AddWorkExperienceAsync(new() { Employer = "Fabrikam", JobTitle = "Intern", Start = new DateOnly(2018, 6, 1), End = new DateOnly(2018, 8, 1) });
        await profiles.AddSkillAsync(new SkillInput { Name = "C#", Category = "Languages" });
        var profile = await profiles.AddSkillAsync(new SkillInput { Name = "SQL Server", Category = "Databases" });
        return (fixture.CurrentUser.UserId!, profile);
    }

    [Fact]
    public async Task Create_WithoutProfile_GivesFriendlyError()
    {
        fixture.CurrentUser.UserId = await fixture.CreateUserAsync();

        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => Resumes().CreateAsync("Acme", ResumeTemplate.Classic));
        Assert.Contains("profile", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Create_StartsWithEverythingSelected()
    {
        var (_, profile) = await NewUserWithProfileAsync();

        var created = await Resumes().CreateAsync("Acme – Backend", ResumeTemplate.Modern);

        Assert.Equal(ResumeSelection.AllItems(profile).ToHashSet(), created.Items.ToHashSet());
        var summary = Assert.Single(await Resumes().ListAsync());
        Assert.Equal("Acme – Backend", summary.Title);
        Assert.Equal(5, summary.ItemCount); // 2 jobs + 1 bullet + 2 skills
    }

    [Fact]
    public async Task Update_SavesSelection_AndDropsItemsNotInTheProfile()
    {
        var (_, profile) = await NewUserWithProfileAsync();
        var created = await Resumes().CreateAsync("Acme", ResumeTemplate.Classic);
        var csharp = new ResumeItemRef(ResumeItemType.Skill, profile.Skills.Single(s => s.Name == "C#").Id);
        var notMine = new ResumeItemRef(ResumeItemType.Skill, 999_999);

        var updated = await Resumes().UpdateAsync(created.Id, new ResumeVersionInput
        {
            Title = "Acme v2", Template = ResumeTemplate.Modern, Items = [csharp, notMine],
        });

        Assert.Equal([csharp], updated.Items);
        var doc = await Resumes().GetDocumentAsync(created.Id);
        Assert.Equal("Acme v2", doc.Title);
        Assert.Equal(ResumeTemplate.Modern, doc.Template);
        Assert.Equal(["C#"], doc.Content.Skills.Select(s => s.Name));
        Assert.Empty(doc.Content.WorkExperiences);
    }

    [Fact]
    public async Task DeletingAProfileItem_JustDropsItFromTheResume()
    {
        var (_, profile) = await NewUserWithProfileAsync();
        var created = await Resumes().CreateAsync("Acme", ResumeTemplate.Classic);

        await fixture.ProfileService().DeleteWorkExperienceAsync(profile.WorkExperiences.Single(j => j.Employer == "Fabrikam").Id);

        var doc = await Resumes().GetDocumentAsync(created.Id);
        Assert.Equal(["Contoso"], doc.Content.WorkExperiences.Select(j => j.Employer));
    }

    [Fact]
    public async Task UserB_CannotSeeOrChange_UserAsResumes()
    {
        await NewUserWithProfileAsync();
        var resumeOfA = await Resumes().CreateAsync("A's resume", ResumeTemplate.Classic);

        await NewUserWithProfileAsync(); // now signed in as B
        var b = Resumes();

        Assert.Empty(await b.ListAsync());
        await Assert.ThrowsAsync<NotFoundException>(() => b.GetAsync(resumeOfA.Id));
        await Assert.ThrowsAsync<NotFoundException>(() => b.GetDocumentAsync(resumeOfA.Id));
        await Assert.ThrowsAsync<NotFoundException>(() => b.UpdateAsync(resumeOfA.Id, new ResumeVersionInput { Title = "Hacked" }));
        await Assert.ThrowsAsync<NotFoundException>(() => b.DeleteAsync(resumeOfA.Id));
    }

    [Theory]
    [InlineData(ResumeTemplate.Classic)]
    [InlineData(ResumeTemplate.Modern)]
    public async Task Pdf_IsAValidPdf_ForEachTemplate(ResumeTemplate template)
    {
        await NewUserWithProfileAsync();
        var created = await Resumes().CreateAsync("Acme", template);
        var renderer = fixture.Services.GetRequiredService<IResumePdfRenderer>();

        var bytes = renderer.Render(await Resumes().GetDocumentAsync(created.Id));

        Assert.True(bytes.Length > 1000, $"PDF unexpectedly small: {bytes.Length} bytes");
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }
}
