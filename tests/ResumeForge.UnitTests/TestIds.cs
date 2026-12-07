using ResumeForge.Domain.Common;

namespace ResumeForge.UnitTests;

/// <summary>
/// The database assigns IDs on save. Unit tests have no database, so this sets one directly
/// to let tests address items by ID the way the app does.
/// </summary>
internal static class TestIds
{
    public static T Assign<T>(T entity, int id) where T : Entity
    {
        typeof(Entity).GetProperty(nameof(Entity.Id))!.SetValue(entity, id);
        return entity;
    }
}
