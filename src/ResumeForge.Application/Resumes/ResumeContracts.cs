using System.ComponentModel.DataAnnotations;
using ResumeForge.Application.Profiles;
using ResumeForge.Domain.Resumes;

namespace ResumeForge.Application.Resumes;

/// <summary>
/// Saved resume versions for the signed-in user. Like <see cref="IProfileService"/>, every method
/// works only on the current user's data; a version ID belonging to someone else is "not found".
/// </summary>
public interface IResumeService
{
    Task<IReadOnlyList<ResumeVersionSummary>> ListAsync(CancellationToken ct = default);

    Task<ResumeVersionView> GetAsync(int id, CancellationToken ct = default);

    /// <summary>Creates a version that starts with every current profile item selected.</summary>
    Task<ResumeVersionView> CreateAsync(string title, ResumeTemplate layout, CancellationToken ct = default);

    /// <summary>Saves title, template and selection. Items not in the user's profile are dropped.</summary>
    Task<ResumeVersionView> UpdateAsync(int id, ResumeVersionInput input, CancellationToken ct = default);

    Task DeleteAsync(int id, CancellationToken ct = default);

    /// <summary>The version's content, ready to render: the profile reduced to the selected items.</summary>
    Task<ResumeDocument> GetDocumentAsync(int id, CancellationToken ct = default);
}

/// <summary>Turns a resume into PDF bytes. Implemented with QuestPDF in Infrastructure.</summary>
public interface IResumePdfRenderer
{
    byte[] Render(ResumeDocument document);
}

/// <summary>Everything needed to draw one resume.</summary>
public sealed record ResumeDocument(string Title, ResumeTemplate Template, ProfileView Content);

public sealed record ResumeVersionSummary(int Id, string Title, ResumeTemplate Template, int ItemCount, DateTime UpdatedUtc);

public sealed record ResumeVersionView(int Id, string Title, ResumeTemplate Template, IReadOnlySet<ResumeItemRef> Items)
{
    public ResumeVersionInput ToInput() => new() { Title = Title, Template = Template, Items = [.. Items] };
}

/// <summary>Form model for the resume editor. <see cref="Items"/> is toggled by the checkboxes.</summary>
public sealed class ResumeVersionInput
{
    [Required(ErrorMessage = "Give this resume a name, e.g. the company and role.")]
    [StringLength(ResumeVersion.TitleMaxLength)]
    public string Title { get; set; } = "";

    public ResumeTemplate Template { get; set; }

    public HashSet<ResumeItemRef> Items { get; set; } = [];
}
