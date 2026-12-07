using ResumeForge.Domain.Common;

namespace ResumeForge.Domain.Resumes;

/// <summary>Visual layouts a resume can be rendered with.</summary>
public enum ResumeTemplate
{
    Classic = 0,
    Modern = 1,
}

/// <summary>The kinds of profile items a resume version can include.</summary>
public enum ResumeItemType
{
    WorkExperience = 0,
    Bullet = 1,
    Education = 2,
    Skill = 3,
    Certification = 4,
    Project = 5,
}

/// <summary>Points at one item in the owner's profile, e.g. (Bullet, 42).</summary>
public readonly record struct ResumeItemRef(ResumeItemType Type, int ItemId);

/// <summary>
/// A named, saved resume built from the user's profile, e.g. "Acme – Backend Developer":
/// a template plus the exact set of profile items to show. Its own aggregate, separate from
/// <see cref="Profiles.Profile"/>, so versions can be added and edited without loading or
/// locking the whole profile.
/// </summary>
public sealed class ResumeVersion : Entity
{
    public const int TitleMaxLength = 100;

    private readonly List<ResumeVersionItem> _items = [];

    private ResumeVersion() { } // for EF Core

    public ResumeVersion(int profileId, string title, ResumeTemplate template, IEnumerable<ResumeItemRef> items, DateTime utcNow)
    {
        ProfileId = profileId;
        CreatedUtc = utcNow;
        Update(title, template, items, utcNow);
    }

    public int ProfileId { get; private set; }
    public string Title { get; private set; } = "";
    public ResumeTemplate Template { get; private set; }
    public DateTime CreatedUtc { get; private set; }
    public DateTime UpdatedUtc { get; private set; }

    public IReadOnlyList<ResumeVersionItem> Items => _items;

    /// <summary>The included items as a set, for quick "is this shown?" checks.</summary>
    public IReadOnlySet<ResumeItemRef> IncludedItems => _items.Select(i => i.Ref).ToHashSet();

    public void Update(string title, ResumeTemplate template, IEnumerable<ResumeItemRef> items, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (!Enum.IsDefined(template))
        {
            throw new DomainValidationException("Unknown resume template.");
        }

        Title = Guard.Required(title, "Resume title", TitleMaxLength);
        Template = template;

        // Apply only the difference: drop items no longer selected, add new ones. (Clearing and
        // re-adding rows with the same keys would make EF Core delete and insert identical rows.)
        // Callers decide *which* items are valid (they must exist in the owner's profile).
        var wanted = items.ToHashSet();
        _items.RemoveAll(i => !wanted.Contains(i.Ref));
        var existing = _items.Select(i => i.Ref).ToHashSet();
        foreach (var item in wanted.Where(w => !existing.Contains(w)))
        {
            _items.Add(new ResumeVersionItem(item.Type, item.ItemId));
        }

        UpdatedUtc = utcNow;
    }
}

/// <summary>One included profile item. Stored as (type, id) rows; see docs/database.md for why.</summary>
public sealed class ResumeVersionItem
{
    private ResumeVersionItem() { } // for EF Core

    internal ResumeVersionItem(ResumeItemType type, int itemId)
    {
        Type = type;
        ItemId = itemId;
    }

    public ResumeItemType Type { get; private set; }
    public int ItemId { get; private set; }

    public ResumeItemRef Ref => new(Type, ItemId);
}
