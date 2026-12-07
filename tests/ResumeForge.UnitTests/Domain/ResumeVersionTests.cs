using ResumeForge.Domain.Common;
using ResumeForge.Domain.Resumes;

namespace ResumeForge.UnitTests.Domain;

public class ResumeVersionTests
{
    private static readonly DateTime Now = new(2026, 12, 8, 9, 0, 0, DateTimeKind.Utc);

    private static ResumeItemRef Skill(int id) => new(ResumeItemType.Skill, id);

    [Fact]
    public void Create_WithoutTitle_IsRejected() =>
        Assert.Throws<DomainValidationException>(() => new ResumeVersion(1, "  ", ResumeTemplate.Classic, [], Now));

    [Fact]
    public void Create_UnknownTemplate_IsRejected() =>
        Assert.Throws<DomainValidationException>(() => new ResumeVersion(1, "Acme", (ResumeTemplate)99, [], Now));

    [Fact]
    public void Create_IgnoresDuplicateItems()
    {
        var version = new ResumeVersion(1, "Acme", ResumeTemplate.Modern, [Skill(1), Skill(1), Skill(2)], Now);

        Assert.Equal(2, version.Items.Count);
    }

    [Fact]
    public void Update_ReplacesSelection_AndStampsTime()
    {
        var version = new ResumeVersion(1, "Acme", ResumeTemplate.Classic, [Skill(1), Skill(2)], Now);
        var later = Now.AddHours(1);

        version.Update("Acme – Senior", ResumeTemplate.Modern, [Skill(2), Skill(3)], later);

        Assert.Equal("Acme – Senior", version.Title);
        Assert.Equal(ResumeTemplate.Modern, version.Template);
        Assert.Equal(new HashSet<ResumeItemRef> { Skill(2), Skill(3) }, version.IncludedItems.ToHashSet());
        Assert.Equal(later, version.UpdatedUtc);
        Assert.Equal(Now, version.CreatedUtc);
    }
}
