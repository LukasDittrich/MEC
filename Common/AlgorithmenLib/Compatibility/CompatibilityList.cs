namespace AlgorithmenLib.Compatibility;

/// <summary>
/// Stores which items may be used together. Compatibility is symmetric:
/// if A is compatible with B, B must also be compatible with A.
/// </summary>
public sealed class CompatibilityList<T> where T : notnull
{
    private readonly Dictionary<T, HashSet<T>> _compatibleItems;
    private readonly IReadOnlyList<T> _items;

    internal CompatibilityList(IReadOnlyList<T> items, Dictionary<T, HashSet<T>> compatibleItems)
    {
        _items = Array.AsReadOnly(items.ToArray());
        _compatibleItems = compatibleItems;
    }

    /// <summary>The items in the same order as the source matrix.</summary>
    public IReadOnlyList<T> Items => _items;

    /// <summary>Returns whether the two items may be selected together.</summary>
    public bool CanCombine(T first, T second)
    {
        if (!_compatibleItems.ContainsKey(first))
            throw new ArgumentException("The first item is not part of this compatibility list.", nameof(first));

        if (!_compatibleItems.ContainsKey(second))
            throw new ArgumentException("The second item is not part of this compatibility list.", nameof(second));

        return EqualityComparer<T>.Default.Equals(first, second)
            || _compatibleItems[first].Contains(second);
    }

    /// <summary>Returns all items that may be combined with the given item.</summary>
    public IReadOnlyCollection<T> GetCompatibleItems(T item)
    {
        if (!_compatibleItems.TryGetValue(item, out HashSet<T>? compatible))
            throw new ArgumentException("The item is not part of this compatibility list.", nameof(item));

        return compatible.ToArray();
    }

    public bool Contains(T item) => _compatibleItems.ContainsKey(item);
}
