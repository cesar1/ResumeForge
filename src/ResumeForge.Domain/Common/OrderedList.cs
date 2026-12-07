namespace ResumeForge.Domain.Common;

/// <summary>Add / remove / move helpers that keep <see cref="OrderedEntity.SortOrder"/> contiguous (0, 1, 2…).</summary>
internal static class OrderedList
{
    public static T Append<T>(List<T> items, T item) where T : OrderedEntity
    {
        item.SortOrder = items.Count;
        items.Add(item);
        return item;
    }

    public static T Find<T>(List<T> items, int id, string what) where T : OrderedEntity =>
        items.Find(i => i.Id == id) ?? throw new NotFoundException($"{what} {id} was not found.");

    public static void Remove<T>(List<T> items, int id, string what) where T : OrderedEntity
    {
        items.Remove(Find(items, id, what));
        Renumber(items);
    }

    /// <summary>Moves an item up (negative) or down (positive); clamps at the ends.</summary>
    public static void Move<T>(List<T> items, int id, int offset, string what) where T : OrderedEntity
    {
        var item = Find(items, id, what);
        var ordered = items.OrderBy(i => i.SortOrder).ToList();
        var from = ordered.IndexOf(item);
        var to = Math.Clamp(from + offset, 0, ordered.Count - 1);
        ordered.RemoveAt(from);
        ordered.Insert(to, item);
        for (var i = 0; i < ordered.Count; i++)
        {
            ordered[i].SortOrder = i;
        }
    }

    private static void Renumber<T>(List<T> items) where T : OrderedEntity
    {
        var i = 0;
        foreach (var item in items.OrderBy(x => x.SortOrder))
        {
            item.SortOrder = i++;
        }
    }
}
