using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ResumeForge.Domain.Profiles;
using ResumeForge.Domain.Resumes;

namespace ResumeForge.Infrastructure.Persistence.Configurations;

internal sealed class ResumeVersionConfiguration : IEntityTypeConfiguration<ResumeVersion>
{
    public void Configure(EntityTypeBuilder<ResumeVersion> version)
    {
        version.ToTable("ResumeVersions");
        version.Property(v => v.Title).HasMaxLength(ResumeVersion.TitleMaxLength).IsRequired();

        // Stored as text ("Classic"/"Modern") so the column reads clearly in SQL and survives enum reordering.
        version.Property(v => v.Template).HasConversion<string>().HasMaxLength(20);

        version.HasOne<Profile>().WithMany().HasForeignKey(v => v.ProfileId).OnDelete(DeleteBehavior.Cascade);
        version.HasIndex(v => v.ProfileId);
        version.Ignore(v => v.IncludedItems);

        // Selected items: (type, id) rows owned by the version, keyed by all three columns so the
        // same item can't be stored twice. No foreign key to the item tables — see docs/database.md.
        version.OwnsMany(v => v.Items, item =>
        {
            item.ToTable("ResumeVersionItems");
            item.WithOwner().HasForeignKey("ResumeVersionId");
            item.Property(i => i.Type).HasConversion<string>().HasMaxLength(20);
            item.HasKey("ResumeVersionId", nameof(ResumeVersionItem.Type), nameof(ResumeVersionItem.ItemId));
            item.Ignore(i => i.Ref);
        });
        version.Navigation(v => v.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
