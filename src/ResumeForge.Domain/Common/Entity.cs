namespace ResumeForge.Domain.Common;

/// <summary>Base type for everything stored with its own identity (database key).</summary>
public abstract class Entity
{
    /// <summary>Database-generated key; 0 until the entity is first saved.</summary>
    public int Id { get; private set; }
}

/// <summary>An entity whose position on the resume is chosen by its owner.</summary>
public abstract class OrderedEntity : Entity
{
    /// <summary>Zero-based position among its siblings.</summary>
    public int SortOrder { get; internal set; }
}
