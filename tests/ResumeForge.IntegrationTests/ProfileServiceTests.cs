using ResumeForge.Application.Profiles;
using ResumeForge.Domain.Common;

namespace ResumeForge.IntegrationTests;

/// <summary>
/// Runs the real ProfileService against a real SQL Server database: proves the EF Core mapping,
/// constraints, concurrency check and — most importantly — that users can't touch each other's data.
/// </summary>
public class ProfileServiceTests(SqlServerFixture fixture) : IClassFixture<SqlServerFixture>
{
    private async Task<IProfileService> SignInAsNewUserAsync()
    {
        fixture.CurrentUser.UserId = await fixture.CreateUserAsync();
        return fixture.ProfileService();
    }

    private static ContactInfoInput Contact(string name = "Ada Lovelace") => new() { FullName = name, Email = "ada@example.com" };

    [Fact]
    public async Task NewUser_HasNoProfile_UntilContactInfoIsSaved()
    {
        var service = await SignInAsNewUserAsync();

        Assert.Null(await service.GetMyProfileAsync());

        var created = await service.SaveContactInfoAsync(Contact(), expectedVersion: null);
        var loaded = await service.GetMyProfileAsync();

        Assert.NotNull(loaded);
        Assert.Equal(created.Id, loaded.Id);
        Assert.Equal("Ada Lovelace", loaded.FullName);
        Assert.NotEqual(0UL, loaded.Version); // rowversion was assigned by SQL Server
    }

    [Fact]
    public async Task AddingSections_BeforeProfileExists_GivesFriendlyError()
    {
        var service = await SignInAsNewUserAsync();

        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => service.AddSkillAsync(new SkillInput { Name = "C#" }));
        Assert.Contains("contact details", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FullProfile_RoundTripsThroughTheDatabase()
    {
        var service = await SignInAsNewUserAsync();
        await service.SaveContactInfoAsync(Contact(), null);

        var p = await service.AddWorkExperienceAsync(new WorkExperienceInput
        {
            Employer = "Contoso", JobTitle = "TFS Administrator", Start = new DateOnly(2015, 3, 1), End = new DateOnly(2019, 8, 1),
        });
        var jobId = p.WorkExperiences.Single().Id;
        await service.AddBulletAsync(jobId, new BulletInput { Text = "Migrated 40 team projects to Git" });
        await service.AddBulletAsync(jobId, new BulletInput { Text = "Built CI pipelines for 12 C# apps" });
        await service.AddEducationAsync(new EducationInput { Institution = "State University", Degree = "B.S." });
        await service.AddSkillAsync(new SkillInput { Name = "C#", Category = "Languages" });
        await service.AddCertificationAsync(new CertificationInput { Name = "AZ-400", Issuer = "Microsoft" });
        await service.AddProjectAsync(new ProjectInput { Name = "ResumeForge", Url = "https://github.com/cesar1/ResumeForge" });

        var loaded = (await service.GetMyProfileAsync())!;

        var job = Assert.Single(loaded.WorkExperiences);
        Assert.Equal("Mar 2015 – Aug 2019", job.Period);
        Assert.Equal(["Migrated 40 team projects to Git", "Built CI pipelines for 12 C# apps"], job.Bullets.Select(b => b.Text));
        Assert.Single(loaded.Educations);
        Assert.Single(loaded.Skills);
        Assert.Single(loaded.Certifications);
        Assert.Single(loaded.Projects);
    }

    [Fact]
    public async Task Reordering_IsSaved()
    {
        var service = await SignInAsNewUserAsync();
        await service.SaveContactInfoAsync(Contact(), null);
        await service.AddSkillAsync(new SkillInput { Name = "C#" });
        await service.AddSkillAsync(new SkillInput { Name = "SQL Server" });
        var p = await service.AddSkillAsync(new SkillInput { Name = "Azure DevOps" });

        await service.MoveSkillAsync(p.Skills.Single(s => s.Name == "Azure DevOps").Id, -2);

        var loaded = (await service.GetMyProfileAsync())!;
        Assert.Equal(["Azure DevOps", "C#", "SQL Server"], loaded.Skills.Select(s => s.Name));
    }

    [Fact]
    public async Task DeletingAJob_DeletesItsBullets()
    {
        var service = await SignInAsNewUserAsync();
        await service.SaveContactInfoAsync(Contact(), null);
        var p = await service.AddWorkExperienceAsync(new WorkExperienceInput { Employer = "Contoso", JobTitle = "Dev", Start = new DateOnly(2020, 1, 1), IsCurrent = true });
        var jobId = p.WorkExperiences.Single().Id;
        await service.AddBulletAsync(jobId, new BulletInput { Text = "Did things" });

        var after = await service.DeleteWorkExperienceAsync(jobId);

        Assert.Empty(after.WorkExperiences);
        Assert.Empty((await service.GetMyProfileAsync())!.WorkExperiences);
    }

    [Fact]
    public async Task StaleEdit_IsRejected_InsteadOfOverwriting()
    {
        var service = await SignInAsNewUserAsync();
        var original = await service.SaveContactInfoAsync(Contact("Ada"), null);

        // "Tab 1" saves a change; the version moves on.
        await service.SaveContactInfoAsync(Contact("Ada Lovelace"), original.Version);

        // "Tab 2" still has the original version and tries to save.
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() =>
            service.SaveContactInfoAsync(Contact("Ada King"), original.Version));

        Assert.Equal("Ada Lovelace", (await service.GetMyProfileAsync())!.FullName);
    }

    [Fact]
    public async Task UserB_CannotReadOrChange_UserAsData()
    {
        // User A builds a profile with a job.
        var serviceA = await SignInAsNewUserAsync();
        var userA = fixture.CurrentUser.UserId!;
        await serviceA.SaveContactInfoAsync(Contact("User A"), null);
        var a = await serviceA.AddWorkExperienceAsync(new WorkExperienceInput { Employer = "A Corp", JobTitle = "Dev", Start = new DateOnly(2020, 1, 1), IsCurrent = true });
        var jobOfA = a.WorkExperiences.Single().Id;

        // User B signs in and has their own profile.
        var serviceB = await SignInAsNewUserAsync();
        var b = await serviceB.SaveContactInfoAsync(Contact("User B"), null);
        Assert.NotEqual(a.Id, b.Id);
        Assert.Empty(b.WorkExperiences); // can't see A's job

        // B tries to edit and delete A's job by guessing its ID.
        await Assert.ThrowsAsync<NotFoundException>(() => serviceB.UpdateWorkExperienceAsync(jobOfA,
            new WorkExperienceInput { Employer = "Hacked", JobTitle = "Hacked", Start = new DateOnly(2020, 1, 1), IsCurrent = true }));
        await Assert.ThrowsAsync<NotFoundException>(() => serviceB.DeleteWorkExperienceAsync(jobOfA));
        await Assert.ThrowsAsync<NotFoundException>(() => serviceB.AddBulletAsync(jobOfA, new BulletInput { Text = "Injected" }));

        // Switch back to A: their data is untouched.
        fixture.CurrentUser.UserId = userA;
        var aAfter = (await fixture.ProfileService().GetMyProfileAsync())!;
        var job = Assert.Single(aAfter.WorkExperiences);
        Assert.Equal("A Corp", job.Employer);
        Assert.Empty(job.Bullets);
    }
}
