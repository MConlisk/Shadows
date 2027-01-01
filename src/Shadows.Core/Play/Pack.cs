namespace Shadows.Core.Play;

/// <summary>What someone is carrying.</summary>
public sealed class Pack
{
    private readonly SortedDictionary<Item, int> _counts = [];

    public IReadOnlyDictionary<Item, int> Counts => _counts;

    /// <summary>All of it as it is now, to be kept or sent.</summary>
    public IReadOnlyList<(Item Item, int Count)> List => [.. _counts.Select(c => (c.Key, c.Value))];

    /// <summary>Goes up whenever anything here does, so a server knows when there is news to send.</summary>
    public int Changes { get; private set; }

    public int this[Item item] => _counts.GetValueOrDefault(item);

    /// <summary>What all of it weighs together.</summary>
    public long Weight { get; private set; }

    /// <summary>The best of one kind of gear in here, if there is any.</summary>
    /// <param name="user">Counts only what they are able to use.</param>
    public Grade? Best(Gear gear, Character? user = null)
    {
        for (var grade = Grade.EnhancedUmbrite; ; grade--)
        {
            var item = new Item(gear, grade);
            if (_counts.ContainsKey(item) && user?.CanUse(item) != false) return grade;
            if (grade == Grade.Wood) return null;
        }
    }

    public void Add(Item item, int count = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        _counts[item] = checked(this[item] + count);
        Weight += (long)count * item.Weight;
        Changes++;
    }

    public bool TryTake(Item item, int count = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        var left = this[item] - count;
        if (left < 0) return false;
        if (left == 0) _counts.Remove(item);
        else _counts[item] = left;
        Weight -= (long)count * item.Weight;
        Changes++;
        return true;
    }

    /// <summary>Whether there is enough of everything, counting an item more than once if it is asked for more than once.</summary>
    public bool Holds(IEnumerable<(Item Item, int Count)> all)
    {
        var need = new Dictionary<Item, long>();
        foreach (var (item, count) in all)
        {
            if (count <= 0) continue;
            var total = need.GetValueOrDefault(item) + count;
            if (total > this[item]) return false;
            need[item] = total;
        }
        return true;
    }

    /// <summary>Takes all of it, or none.</summary>
    public bool TryTake(IReadOnlyCollection<(Item Item, int Count)> all)
    {
        if (!Holds(all)) return false;
        foreach (var (item, count) in all) TryTake(item, count);
        return true;
    }

    internal void Replace(IEnumerable<(Item Item, int Count)> with)
    {
        _counts.Clear();
        foreach (var (item, count) in with) _counts[item] = count;
        Weight = _counts.Sum(c => (long)c.Value * c.Key.Weight);
        Changes++;
    }
}
