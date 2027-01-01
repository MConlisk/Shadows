using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>
/// What someone keeps to hand: four rows of ten places, arranged however they like. A place is for a kind of thing and not
/// for so many of it, so it goes on meaning the same when that runs out. Nothing has two places.
/// </summary>
public sealed class Belt : IEquatable<Belt>
{
    public const int Rows = 4, Across = 10, Places = Rows * Across;
    /// <summary>The one that is in reach without holding any key. The others come before it.</summary>
    public const int UsualRow = Rows - 1;

    public static readonly Belt Empty = new(new Item[Places]);

    private readonly Item[] _places;

    private Belt(Item[] places) => _places = places;

    /// <summary>What a place is for, or nothing.</summary>
    public Item this[int place] => _places[place];

    public bool IsEmpty => Array.TrueForAll(_places, i => i.IsNothing);

    /// <summary>All of them in order, to be kept or sent.</summary>
    public IReadOnlyList<Item> List => _places;

    public int? PlaceOf(Item item) => !item.IsNothing && Array.IndexOf(_places, item) is >= 0 and var at ? at : null;

    /// <summary>Gives something a place. Whatever had it goes where that came from, or if it came from nowhere, has none.</summary>
    public Belt With(int place, Item item)
    {
        var places = (Item[])_places.Clone();
        if (PlaceOf(item) is { } from) places[from] = places[place];
        places[place] = item;
        return new(places);
    }

    public Belt Without(Item item) => PlaceOf(item) is { } place ? With(place, default) : this;

    /// <summary>Makes one from what a save or a stranger says. Null if nobody could have arranged it.</summary>
    internal static Belt? From(IReadOnlyCollection<Item> places) =>
        places.Count == Places && places.Where(i => !i.IsNothing).ToArray() is var things && things.Distinct().Count() == things.Length ? new([.. places]) : null;

    public bool Equals(Belt? other) => other is not null && _places.AsSpan().SequenceEqual(other._places);
    public override bool Equals(object? obj) => Equals(obj as Belt);
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var item in _places) hash.Add(item);
        return hash.ToHashCode();
    }
}

/// <summary>
/// Looks after someone's belt: finds a place for whatever useful thing they come by, and never touches what they have
/// arranged for themselves.
/// </summary>
public sealed class BeltKeeper
{
    /// <summary>The first of the usual row is left for empty hands, and the last is where a claim stone begins.</summary>
    private const int Hands = Belt.UsualRow * Belt.Across, Stone = Belt.Places - 1;

    /// <summary>The usual row first, and then the others from the top.</summary>
    private static readonly int[] InTurn = [.. Enumerable.Range(Hands + 1, Belt.Across - 1), .. Enumerable.Range(0, Hands)];

    private readonly HashSet<Item> _placed = [], _refused = [];
    private HashSet<Item> _known = [];
    private (int Pack, int Character, Item Held)? _seen;

    /// <param name="belt">As it was last arranged. With nothing on it, everything there is finds a place.</param>
    public BeltKeeper(Belt? belt = null) => Belt = belt ?? Belt.Empty;

    public Belt Belt { get; private set; }

    /// <summary>Takes someone's word for how they want it. What they have taken off it stays off.</summary>
    public void Arrange(Belt belt)
    {
        foreach (var item in Belt.List)
            if (!item.IsNothing && belt.PlaceOf(item) is null)
            {
                _placed.Remove(item);
                _refused.Add(item);
            }
        for (var place = 0; place < Belt.Places; place++)
        {
            if (belt[place] == Belt[place]) continue;
            _placed.Remove(belt[place]);
            _refused.Remove(belt[place]);
        }
        Belt = belt;
    }

    /// <summary>Finds places for whatever is new.</summary>
    /// <param name="held">What is in hand keeps its place even once it has run out.</param>
    public void Look(Pack pack, Character who, Item held)
    {
        if (_seen == (pack.Changes, who.Changes, held)) return;
        var useful = pack.Counts.Keys.Where(i => IsUseful(i, who)).ToHashSet();
        if (_seen is null && !Belt.IsEmpty) _known = useful;
        else if (_seen is null) Belt = Belt.With(Stone, Tile.ClaimStone);
        _seen = (pack.Changes, who.Changes, held);
        // Weapons come first, where they can be found in a hurry.
        foreach (var item in useful.Except(_known).OrderBy(i => i.AsGear is null).ThenBy(i => i)) Place(item, pack);
        _known = useful;
        // A bench is set down once, and then it is off your hands. So is a part, but for what there is always more of to lay.
        foreach (var item in _placed.Where(i => pack[i] == 0 && i != held && (i.AsTile?.IsFurniture() == true || i.AsPart is { } part && !part.IsTrack() && part != Part.BackWall)).ToArray())
        {
            Belt = Belt.Without(item);
            _placed.Remove(item);
        }
    }

    private void Place(Item item, Pack pack)
    {
        if (Belt.PlaceOf(item) is not null) return;
        if (item.AsGear is var (gear, grade))
        {
            // A better one of the same kind has the place of the one before it.
            foreach (var other in Belt.List)
            {
                if (other.AsGear is not var (kind, its) || kind != gear || (its > grade && pack[other] == 0)) continue;
                if (its < grade) Put(Belt.PlaceOf(other)!.Value);
                return;
            }
            // The best tool for whatever is dug is used without asking, so none of them needs a place.
            if (gear is Gear.Pick or Gear.Axe or Gear.Shovel) return;
        }
        if (_refused.Contains(item)) return;
        var free = Array.FindIndex(InTurn, p => Belt[p].IsNothing);
        if (free < 0) free = Array.FindIndex(InTurn, p => _placed.Contains(Belt[p]) && pack[Belt[p]] == 0);
        if (free >= 0) Put(InTurn[free]);

        void Put(int place)
        {
            var was = Belt[place];
            Belt = Belt.With(place, item);
            // One the player put where it is hands that on too.
            if (was.IsNothing || _placed.Remove(was)) _placed.Add(item);
        }
    }

    /// <summary>Whether someone would want something in their hand.</summary>
    private static bool IsUseful(Item item, Character who) => item switch
    {
        // Coal and crystal can be built with, but they are worth more at a bench.
        { AsTile: { } tile } => tile.IsPlaceable() && tile is not (Tile.Coal or Tile.Crystal or Tile.Umbrite) && (who.IsBuilder || tile is not (Tile.Platform or Tile.Cart)),
        // Wire is laid with the cutter.
        { AsPart: { } part } => part != Part.Wire && (who.IsBuilder || !part.IsForBuilders()),
        { AsGear: var (gear, _) } => gear is not (Gear.Helm or Gear.Mail or Gear.Boots) && who.CanUse(item),
        _ => false,
    };
}
