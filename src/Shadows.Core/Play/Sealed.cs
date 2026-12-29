namespace Shadows.Core.Play;

/// <summary>A copy of somebody's card that anyone can use, made by a cryptographer.</summary>
/// <param name="Maker">Whose card it was made from.</param>
public sealed record SealedCard(Card Card, string Maker);

/// <summary>
/// What is on every sealed card there is. A card in a deck is nobody else's to use, so to give one away its owner has it
/// sealed, and that is a thing like any other (<see cref="Item.Sealed"/>): it can be carried, dropped, or put in a chest,
/// and whoever ends up with it can put it in their own deck. The thing is only a number, and this is what the number means.
/// </summary>
public sealed class SealedBook
{
    /// <summary>As many as there are numbers for.</summary>
    public const int Most = Item.MostSealed;

    private readonly SortedDictionary<int, SealedCard> _all = [];
    private int _next;

    internal IReadOnlyDictionary<int, SealedCard> All => _all;

    /// <summary>What is on a card, if it is one that anybody has said anything about.</summary>
    public SealedCard? this[Item item] => item.AsSealed is { } number ? _all.GetValueOrDefault(number) : null;

    /// <summary>Makes another. Null if there are as many as there can be.</summary>
    internal Item? Make(SealedCard card)
    {
        if (_all.Count >= Most) return null;
        while (_all.ContainsKey(_next)) _next = (_next + 1) % Most;
        var item = Item.Sealed(_next);
        _all[_next] = card;
        _next = (_next + 1) % Most;
        return item;
    }

    /// <summary>It has been used, and isn't anything any more.</summary>
    internal void Spend(Item item)
    {
        if (item.AsSealed is { } number) _all.Remove(number);
    }

    /// <summary>Takes a save's or a host's word for what is on one.</summary>
    internal bool Restore(int number, SealedCard card)
    {
        if (number is < 0 or >= Most || !card.Card.IsSound || card.Maker.Length > Realm.LongestName) return false;
        _all[number] = card;
        return true;
    }
}
