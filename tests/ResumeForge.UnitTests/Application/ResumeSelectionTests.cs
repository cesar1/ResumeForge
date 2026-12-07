using ResumeForge.Application.Profiles;
using ResumeForge.Application.Resumes;
using ResumeForge.Domain.Resumes;

namespace ResumeForge.UnitTests.Application;

public class ResumeSelectionTests
{
    private static ResumeItemRef Job(int id) => new(ResumeItemType.WorkExperience, id);
    private static ResumeItemRef Bullet(int id) => new(ResumeItemType.Bullet, id);
    private static ResumeItemRef Skill(int id) => new(ResumeItemType.Skill, id);

    private static ProfileView SampleProfile() => new(
        1, 1, "Ada Lovelace", null, null, null, null, null, null, null,
        WorkExperiences:
        [
            new(10, "Contoso", "Developer", null, new DateOnly(2020, 1, 1), null, "Jan 2020 – Present",
                [new BulletView(100, "Built A"), new BulletView(101, "Built B")]),
            new(11, "Fabrikam", "Intern", null, new DateOnly(2019, 1, 1), new DateOnly(2019, 6, 1), "Jan 2019 – Jun 2019",
                [new BulletView(110, "Helped C")]),
        ],
        Educations: [new EducationView(20, "State University", "B.S.", null, null, null)],
        Skills: [new SkillView(30, "C#", null), new SkillView(31, "SQL", null), new SkillView(32, "Azure", null)],
        Certifications: [],
        Projects: [new ProjectView(50, "ResumeForge", null, null)]);

    [Fact]
    public void AllItems_ListsEveryItemIncludingBullets()
    {
        var all = ResumeSelection.AllItems(SampleProfile()).ToList();

        Assert.Equal(10, all.Count); // 2 jobs + 3 bullets + 1 education + 3 skills + 1 project
        Assert.Contains(Bullet(110), all);
        Assert.Contains(new ResumeItemRef(ResumeItemType.Project, 50), all);
    }

    [Fact]
    public void Filter_KeepsOnlySelectedItems_InProfileOrder()
    {
        var selected = new HashSet<ResumeItemRef> { Skill(32), Skill(30), Job(10), Bullet(101) };

        var result = ResumeSelection.Filter(SampleProfile(), selected);

        Assert.Equal(["C#", "Azure"], result.Skills.Select(s => s.Name)); // profile order, not selection order
        var job = Assert.Single(result.WorkExperiences);
        Assert.Equal(["Built B"], job.Bullets.Select(b => b.Text));
        Assert.Empty(result.Educations);
        Assert.Empty(result.Projects);
        Assert.Equal("Ada Lovelace", result.FullName); // header is always shown
    }

    [Fact]
    public void Filter_BulletWithoutItsJob_IsNotShown()
    {
        var result = ResumeSelection.Filter(SampleProfile(), new HashSet<ResumeItemRef> { Bullet(110) });

        Assert.Empty(result.WorkExperiences);
    }

    [Fact]
    public void Filter_IgnoresItemsThatNoLongerExist()
    {
        var result = ResumeSelection.Filter(SampleProfile(), new HashSet<ResumeItemRef> { Skill(999), Skill(31) });

        Assert.Equal(["SQL"], result.Skills.Select(s => s.Name));
    }
}
