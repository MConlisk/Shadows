using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>A picture of a place, for whoever has it to hold while they walk. Whichever way that is, it takes them to the dimension in it.</summary>
/// <param name="X">The column they stood in when it was taken, and the row under their feet.</param>
public sealed record Card(DimensionId Dimension, int X, int Row)
{
    public bool IsSound => X is >= 0 and < Land.Width && Row is > 0 and <= Column.Height;
}

/// <summary>
/// The cards one player has. The first is of the town: everyone starts with it, and nobody can lose it. Without any, the
/// only way anywhere is one dial at a time.
/// </summary>
public sealed class Deck
{
    /// <summary>As many as anyone can have, the one of the town too.</summary>
    public const int Most = 12;

    private readonly List<Card> _all;

    internal Deck(Town town) => _all = [new Card(Town.Dimension, town.Middle, town.Level)];

    public IReadOnlyList<Card> All => _all;
    /// <summary>Every one that they took themselves.</summary>
    public IReadOnlyList<Card> Taken => _all[1..];
    public bool IsFull => _all.Count >= Most;

    /// <summary>Goes up whenever anything here changes, so a server knows when there is news to send.</summary>
    public int Changes { get; private set; }

    /// <summary>A card by its place in the deck, or null if there are not so many.</summary>
    public Card? this[int? which] => which is { } n && n >= 0 && n < _all.Count ? _all[n] : null;

    internal bool TryAdd(Card card)
    {
        if (IsFull) return false;
        _all.Add(card);
        Changes++;
        return true;
    }

    internal bool TryDiscard(int which)
    {
        if (which <= 0 || which >= _all.Count) return false;
        _all.RemoveAt(which);
        Changes++;
        return true;
    }

    /// <summary>Puts back what a save or a server says they had taken. False if it can't be true.</summary>
    internal bool Restore(IReadOnlyList<Card> taken)
    {
        if (taken.Count >= Most || taken.Any(c => !c.IsSound)) return false;
        _all.RemoveRange(1, _all.Count - 1);
        _all.AddRange(taken);
        Changes++;
        return true;
    }
}
