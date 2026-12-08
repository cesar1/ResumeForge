using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ResumeForge.Application.Ai;

namespace ResumeForge.Infrastructure.Persistence;

/// <summary>
/// One AI request: who, which feature, which model and how many tokens. Used for the daily limit
/// and cost tracking. Deliberately stores <b>no prompt or reply text</b>, so resume content and
/// pasted job descriptions are not kept a second time.
/// </summary>
public sealed class AiGenerationLog
{
    public long Id { get; private set; }
    public string UserId { get; private set; } = "";
    public AiFeature Feature { get; private set; }
    public string Model { get; private set; } = "";
    public long InputTokens { get; private set; }
    public long OutputTokens { get; private set; }
    public bool Succeeded { get; private set; }
    public DateTime CreatedUtc { get; private set; }

    private AiGenerationLog() { } // EF Core

    public AiGenerationLog(string userId, AiFeature feature, string model, long inputTokens, long outputTokens, bool succeeded, DateTime createdUtc)
    {
        UserId = userId;
        Feature = feature;
        Model = model;
        InputTokens = inputTokens;
        OutputTokens = outputTokens;
        Succeeded = succeeded;
        CreatedUtc = createdUtc;
    }
}

internal sealed class AiGenerationLogConfiguration : IEntityTypeConfiguration<AiGenerationLog>
{
    public void Configure(EntityTypeBuilder<AiGenerationLog> builder)
    {
        builder.ToTable("AiGenerationLogs");
        builder.Property(l => l.UserId).HasMaxLength(450).IsRequired();
        builder.Property(l => l.Feature).HasConversion<string>().HasMaxLength(20);
        builder.Property(l => l.Model).HasMaxLength(100).IsRequired();

        // Deleting an account deletes its log rows.
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.Cascade);

        // "How many requests has this user made today?" is asked before every AI call.
        builder.HasIndex(l => new { l.UserId, l.CreatedUtc });
    }
}
