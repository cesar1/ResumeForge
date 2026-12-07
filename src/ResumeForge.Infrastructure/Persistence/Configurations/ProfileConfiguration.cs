using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ResumeForge.Domain.Profiles;

namespace ResumeForge.Infrastructure.Persistence.Configurations;

/// <summary>Maps the Profile aggregate and all its sections to SQL Server tables.</summary>
internal sealed class ProfileConfiguration : IEntityTypeConfiguration<Profile>
{
    public void Configure(EntityTypeBuilder<Profile> profile)
    {
        profile.ToTable("Profiles");
        profile.Property(p => p.UserId).HasMaxLength(450).IsRequired();
        profile.HasIndex(p => p.UserId).IsUnique(); // exactly one profile per user
        profile.HasOne<ApplicationUser>().WithOne().HasForeignKey<Profile>(p => p.UserId).OnDelete(DeleteBehavior.Cascade);

        profile.Property(p => p.FullName).HasMaxLength(FieldLengths.Name).IsRequired();
        profile.Property(p => p.Headline).HasMaxLength(FieldLengths.Title);
        profile.Property(p => p.Email).HasMaxLength(FieldLengths.Email);
        profile.Property(p => p.Phone).HasMaxLength(FieldLengths.Phone);
        profile.Property(p => p.Location).HasMaxLength(FieldLengths.Location);
        profile.Property(p => p.LinkedInUrl).HasMaxLength(FieldLengths.Url);
        profile.Property(p => p.WebsiteUrl).HasMaxLength(FieldLengths.Url);
        profile.Property(p => p.Summary).HasMaxLength(FieldLengths.Summary);

        // rowversion is binary(8) in SQL Server; exposed to C# as a number.
        profile.Property(p => p.Version).IsRowVersion().HasConversion<byte[]>().HasColumnName("RowVersion");

        // Sections: EF writes to the private List<T> fields behind the read-only properties.
        profile.HasMany(p => p.WorkExperiences).WithOne().HasForeignKey("ProfileId").OnDelete(DeleteBehavior.Cascade);
        profile.HasMany(p => p.Educations).WithOne().HasForeignKey("ProfileId").OnDelete(DeleteBehavior.Cascade);
        profile.HasMany(p => p.Skills).WithOne().HasForeignKey("ProfileId").OnDelete(DeleteBehavior.Cascade);
        profile.HasMany(p => p.Certifications).WithOne().HasForeignKey("ProfileId").OnDelete(DeleteBehavior.Cascade);
        profile.HasMany(p => p.Projects).WithOne().HasForeignKey("ProfileId").OnDelete(DeleteBehavior.Cascade);
        foreach (var nav in new[] { nameof(Profile.WorkExperiences), nameof(Profile.Educations), nameof(Profile.Skills), nameof(Profile.Certifications), nameof(Profile.Projects) })
        {
            profile.Navigation(nav).UsePropertyAccessMode(PropertyAccessMode.Field);
        }
    }
}

internal sealed class WorkExperienceConfiguration : IEntityTypeConfiguration<WorkExperience>
{
    public void Configure(EntityTypeBuilder<WorkExperience> job)
    {
        job.ToTable("WorkExperiences", t =>
            t.HasCheckConstraint("CK_WorkExperiences_EndAfterStart", "[EndDate] IS NULL OR [EndDate] >= [StartDate]"));
        job.Property(j => j.Employer).HasMaxLength(FieldLengths.Title).IsRequired();
        job.Property(j => j.JobTitle).HasMaxLength(FieldLengths.Title).IsRequired();
        job.Property(j => j.Location).HasMaxLength(FieldLengths.Location);

        // DateRange is a value object: stored as two columns on this table, not its own table.
        job.ComplexProperty(j => j.Period, p =>
        {
            p.Property(r => r.Start).HasColumnName("StartDate").HasColumnType("date");
            p.Property(r => r.End).HasColumnName("EndDate").HasColumnType("date");
        });

        job.HasIndex("ProfileId", nameof(WorkExperience.SortOrder));
        job.HasMany(j => j.Bullets).WithOne().HasForeignKey("WorkExperienceId").OnDelete(DeleteBehavior.Cascade);
        job.Navigation(j => j.Bullets).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class BulletConfiguration : IEntityTypeConfiguration<Bullet>
{
    public void Configure(EntityTypeBuilder<Bullet> bullet)
    {
        bullet.ToTable("Bullets");
        bullet.Property(b => b.Text).HasMaxLength(FieldLengths.Bullet).IsRequired();
        bullet.HasIndex("WorkExperienceId", nameof(Bullet.SortOrder));
    }
}

internal sealed class EducationConfiguration : IEntityTypeConfiguration<Education>
{
    public void Configure(EntityTypeBuilder<Education> education)
    {
        education.ToTable("Educations", t =>
            t.HasCheckConstraint("CK_Educations_EndAfterStart", "[StartDate] IS NULL OR [EndDate] IS NULL OR [EndDate] >= [StartDate]"));
        education.Property(e => e.Institution).HasMaxLength(FieldLengths.Title).IsRequired();
        education.Property(e => e.Degree).HasMaxLength(FieldLengths.Title);
        education.Property(e => e.FieldOfStudy).HasMaxLength(FieldLengths.Title);
        education.HasIndex("ProfileId", nameof(Education.SortOrder));
    }
}

internal sealed class SkillConfiguration : IEntityTypeConfiguration<Skill>
{
    public void Configure(EntityTypeBuilder<Skill> skill)
    {
        skill.ToTable("Skills");
        skill.Property(s => s.Name).HasMaxLength(FieldLengths.SkillName).IsRequired();
        skill.Property(s => s.Category).HasMaxLength(FieldLengths.SkillCategory);
        skill.HasIndex("ProfileId", nameof(Skill.Name)).IsUnique(); // no duplicate skills per profile
    }
}

internal sealed class CertificationConfiguration : IEntityTypeConfiguration<Certification>
{
    public void Configure(EntityTypeBuilder<Certification> cert)
    {
        cert.ToTable("Certifications", t =>
            t.HasCheckConstraint("CK_Certifications_ExpiresAfterIssued", "[IssuedDate] IS NULL OR [ExpiresDate] IS NULL OR [ExpiresDate] >= [IssuedDate]"));
        cert.Property(c => c.Name).HasMaxLength(FieldLengths.Title).IsRequired();
        cert.Property(c => c.Issuer).HasMaxLength(FieldLengths.Issuer);
        cert.Property(c => c.CredentialUrl).HasMaxLength(FieldLengths.Url);
        cert.HasIndex("ProfileId", nameof(Certification.SortOrder));
    }
}

internal sealed class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> project)
    {
        project.ToTable("Projects");
        project.Property(p => p.Name).HasMaxLength(FieldLengths.Title).IsRequired();
        project.Property(p => p.Description).HasMaxLength(FieldLengths.ProjectDescription);
        project.Property(p => p.Url).HasMaxLength(FieldLengths.Url);
        project.HasIndex("ProfileId", nameof(Project.SortOrder));
    }
}
