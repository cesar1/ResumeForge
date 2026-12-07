using ResumeForge.Application.Profiles;
using ResumeForge.Domain.Resumes;

namespace ResumeForge.Application.Resumes;

/// <summary>Maps between a profile and the set of items a resume version shows.</summary>
public static class ResumeSelection
{
    /// <summary>Every item currently in the profile — the starting selection for a new resume.</summary>
    public static IEnumerable<ResumeItemRef> AllItems(ProfileView profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        foreach (var job in profile.WorkExperiences)
        {
            yield return new(ResumeItemType.WorkExperience, job.Id);
            foreach (var bullet in job.Bullets)
            {
                yield return new(ResumeItemType.Bullet, bullet.Id);
            }
        }

        foreach (var e in profile.Educations) { yield return new(ResumeItemType.Education, e.Id); }
        foreach (var s in profile.Skills) { yield return new(ResumeItemType.Skill, s.Id); }
        foreach (var c in profile.Certifications) { yield return new(ResumeItemType.Certification, c.Id); }
        foreach (var p in profile.Projects) { yield return new(ResumeItemType.Project, p.Id); }
    }

    /// <summary>
    /// The profile with only the selected items, in the profile's order. Selected items that no
    /// longer exist (deleted since the resume was saved) are simply absent. A bullet only shows
    /// when its job is also selected.
    /// </summary>
    public static ProfileView Filter(ProfileView profile, IReadOnlySet<ResumeItemRef> selected)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(selected);

        bool Has(ResumeItemType type, int id) => selected.Contains(new ResumeItemRef(type, id));

        return profile with
        {
            WorkExperiences = [.. profile.WorkExperiences
                .Where(j => Has(ResumeItemType.WorkExperience, j.Id))
                .Select(j => j with { Bullets = [.. j.Bullets.Where(b => Has(ResumeItemType.Bullet, b.Id))] })],
            Educations = [.. profile.Educations.Where(e => Has(ResumeItemType.Education, e.Id))],
            Skills = [.. profile.Skills.Where(s => Has(ResumeItemType.Skill, s.Id))],
            Certifications = [.. profile.Certifications.Where(c => Has(ResumeItemType.Certification, c.Id))],
            Projects = [.. profile.Projects.Where(p => Has(ResumeItemType.Project, p.Id))],
        };
    }
}
