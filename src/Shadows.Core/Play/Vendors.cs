using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>What somebody who wanders from place to place deals in. Sent and saved as a byte: add new ones at the end.</summary>
public enum VendorKind : byte
{
    /// <summary>The only one who can seal a card, so that it can be given to somebody else.</summary>
    Cryptographer,
    Prospector,
    Trapper,
    Gardener,
    Tinker,
}

/// <summary>One thing for another. Nobody in shadow has any use for money.</summary>
public sealed record Deal(Item Gives, int Count, Item Takes, int Price);

/// <summary>Somebody who has come to stay for a while, or is only passing.</summary>
public sealed class Vendor
{
    private readonly Deal[] _deals;
    private readonly int[] _left;

    internal Vendor(ulong seed, VendorKind kind, int visit, DimensionId id, Spot at, double stays, IReadOnlyList<int>? left = null)
    {
        (Kind, Visit, Dimension, At, Stays) = (kind, visit, id, at, stays);
        _deals = Wares.Of(seed, kind, visit);
        _left = left is null ? [.. _deals.Select((_, n) => 2 + (int)(Noise.Hash(seed, visit, n, 603) % 4))] : [.. left];
        (Name, Fee) = (Wares.NameOf(seed, visit), Wares.FeeOf(seed, visit));
    }

    /// <summary>Which of all the visits there have been this is. No two have the same.</summary>
    public int Visit { get; }
    public VendorKind Kind { get; }
    public string Name { get; }
    public DimensionId Dimension { get; }
    /// <summary>The square their feet are in.</summary>
    public Spot At { get; }
    /// <summary>Seconds of play before they go.</summary>
    public double Stays { get; internal set; }
    public IReadOnlyList<Deal> Deals => _deals;
    /// <summary>How many times over they can still do each deal.</summary>
    public IReadOnlyList<int> Left => _left;
    /// <summary>What a cryptographer asks for sealing a card.</summary>
    public (Item What, int Count) Fee { get; }
    /// <summary>Goes up whenever they have less of something.</summary>
    internal int Changes { get; private set; }

    internal void Sell(int which)
    {
        _left[which]--;
        Changes++;
    }

    /// <summary>What somebody who talks to them is told. They don't say to the minute when they will be off.</summary>
    public Stall Stall => new(Visit, Kind, Name, (int)Math.Ceiling(Stays / Stall.Part), [.. _deals.Zip(_left)], Fee);
}

/// <summary>What somebody finds out by talking to a vendor.</summary>
/// <param name="Stays">Quarters of an hour before they go, the one that has begun too.</param>
/// <param name="Deals">What they have, and how many times over.</param>
/// <param name="Fee">What sealing a card costs, for a cryptographer.</param>
public sealed record Stall(int Visit, VendorKind Kind, string Name, int Stays, IReadOnlyList<(Deal Deal, int Left)> Deals, (Item What, int Count) Fee)
{
    /// <summary>Seconds in a quarter of an hour.</summary>
    internal const double Part = 15 * 60;
    public const int MostDeals = 8;

    public bool Seals => Kind == VendorKind.Cryptographer;
}

/// <summary>What each kind of vendor might have with them, what they ask for it, and who they are. All of it follows from the seed of the world and which visit it is.</summary>
internal static class Wares
{
    private const int DealsEach = 4;

    private static readonly string[] Names =
    [
        "Quill", "Sorrel", "Bramble", "Teasel", "Flint", "Juniper", "Pepper", "Rook", "Saffron", "Tarn", "Umber", "Vesper", "Wren", "Yarrow", "Zephyr", "Ember",
        "Cinder", "Larch", "Moth", "Nettle", "Onyx", "Pike", "Reed", "Slate", "Thistle", "Sable", "Bell", "Cobble", "Dapple", "Fern", "Gale", "Hollow",
    ];

    /// <summary>Things that are some trouble to come by, but that anybody can.</summary>
    private static readonly (Item What, int Count)[] Fees = [(Good.Dust, 3), (Tile.Silver, 3), (Good.Shell, 5), (Good.Hide, 8), (Tile.Iron, 6), (Tile.Copper, 14)];

    /// <summary>
    /// Every deal leaves the vendor a little better off than before. A test goes round all of them to see that nobody can
    /// trade their way to more of something than they began with.
    /// </summary>
    private static Deal[] All(VendorKind kind) => kind switch
    {
        VendorKind.Cryptographer => [],
        VendorKind.Prospector =>
        [
            new(Tile.Coal, 20, Good.Fiber, 14), new(Tile.Copper, 12, Good.Hide, 5), new(Tile.Iron, 8, Good.Shell, 4), new(Tile.Silver, 6, Good.Dust, 5),
            new(Tile.Gold, 5, Tile.Silver, 13), new(Tile.Crystal, 2, Tile.Gold, 7), new(Tile.Iron, 10, Tile.Copper, 21),
        ],
        VendorKind.Trapper =>
        [
            new(Good.Hide, 6, Tile.Copper, 17), new(Good.Hide, 5, Tile.Coal, 21), new(Good.Shell, 4, Tile.Iron, 10), new(Good.Shell, 6, Tile.Silver, 6),
            new(Good.Dust, 4, Good.Shell, 6), new(new Item(Gear.Spear, Grade.Iron), 1, Tile.Silver, 8), new(new Item(Gear.Boots, Grade.EnhancedHide), 1, Tile.Iron, 10),
        ],
        VendorKind.Gardener =>
        [
            new(Tile.Lamp, 8, Tile.Coal, 10), new(Good.Fiber, 12, Tile.Wood, 40), new(Good.Dust, 4, Tile.Silver, 6), new(Tile.Wood, 60, Tile.Stone, 64),
            new(Tile.Glass, 20, Tile.Sand, 30), new(Tile.Snow, 40, Tile.Dirt, 40), new(Tile.Clay, 40, Tile.Dirt, 50),
        ],
        VendorKind.Tinker =>
        [
            new(Part.Wire, 20, Tile.Copper, 8), new(Part.Button, 2, Tile.Iron, 2), new(Tile.Door, 3, Tile.Wood, 20), new(Tile.Ladder, 30, Tile.Wood, 15),
            new(Tile.Brick, 30, Tile.Clay, 30), new(Part.BackWall, 40, Tile.Stone, 25), new(new Item(Gear.Pick, Grade.Iron), 1, Tile.Silver, 8),
        ],
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static Deal[] Of(ulong seed, VendorKind kind, int visit) =>
        [.. All(kind).Select((deal, n) => (Deal: deal, Order: Noise.Hash(seed, visit, n, 601))).OrderBy(d => d.Order).Take(DealsEach).Select(d => d.Deal)];

    public static string NameOf(ulong seed, int visit) => Names[Noise.Hash(seed, visit, 0, 602) % (uint)Names.Length];

    public static (Item What, int Count) FeeOf(ulong seed, int visit) => Fees[Noise.Hash(seed, visit, 0, 604) % (uint)Fees.Length];
}

/// <summary>What is kept of a vendor who is somewhere.</summary>
internal sealed record VendorState(VendorKind Kind, int Visit, DimensionId Dimension, Spot At, double Stays, IReadOnlyList<int> Left);

/// <summary>What is kept of all of them.</summary>
/// <param name="Visits">How many there have been.</param>
/// <param name="Looks">How many times they have looked for somewhere to stay.</param>
/// <param name="Passing">Seconds until the next one passes through the town.</param>
internal sealed record VendorsState(int Visits, int Looks, double Passing, IReadOnlyList<VendorState> Here);

/// <summary>
/// People who wander through shadow with things to trade. Anybody with a room for one (<see cref="Lodging"/>) will have
/// one come to stay sooner or later, and a couple of hours after that they are off again. Nobody is told either time, so
/// it is worth looking in. Now and then one passes through the town as well, and is gone again in minutes.
/// </summary>
internal sealed class Vendors(ulong seed, Lands lands, EditBook edits, ClaimBook claims)
{
    /// <summary>Seconds one stays, more or less a sixth.</summary>
    public const double Stay = 2 * 60 * 60;
    /// <summary>Seconds until one finds a room that is waiting for them, on the whole.</summary>
    public const double Search = 20 * 60;
    /// <summary>Seconds one spends in the town, and between one who does and the next.</summary>
    public const double Pause = 8 * 60, Between = 35 * 60;
    /// <summary>Seconds between one look at which rooms there are and the next.</summary>
    public const double Glance = 20;
    /// <summary>How near you must stand to talk to one.</summary>
    public const double EarShot = Town.EarShot;

    private readonly List<Vendor> _here = [];
    private int _visits, _looks;
    private double _glance = Glance, _passing = 5 * 60;

    public IReadOnlyList<Vendor> Here => _here;

    public VendorsState State
    {
        get => new(_visits, _looks, _passing, [.. _here.Select(v => new VendorState(v.Kind, v.Visit, v.Dimension, v.At, v.Stays, v.Left))]);
        set
        {
            (_visits, _looks, _passing) = (value.Visits, value.Looks, value.Passing);
            _here.Clear();
            _here.AddRange(value.Here.Select(v => new Vendor(seed, v.Kind, v.Visit, v.Dimension, v.At, v.Stays, v.Left)));
        }
    }

    /// <summary>Whether what a save says of them can be so.</summary>
    public bool IsSound(VendorsState state) =>
        state.Visits >= 0 && state.Looks >= 0 && state.Passing is >= 0 and <= 2 * Between && state.Here.Select(v => v.Visit).Distinct().Count() == state.Here.Count
        && state.Here.All(v => Enum.IsDefined(v.Kind) && v.Visit >= 0 && v.Visit < state.Visits && v.At is { X: >= 0 and < Land.Width, Row: > 0 and < Column.Height } && v.Stays is >= 0 and <= 2 * Stay
            && v.Left.Count == Wares.Of(seed, v.Kind, v.Visit).Length && v.Left.All(n => n is >= 0 and <= 5));

    public void Step(double dt)
    {
        foreach (var vendor in _here) vendor.Stays -= dt;
        _here.RemoveAll(v => v.Stays <= 0);
        if ((_passing -= dt) <= 0)
        {
            _passing = Between * (0.7 + 0.6 * Chance(_visits, 611));
            Come(Kind(_ => true), Town.Dimension, new Spot(Land.Around(lands.Town.Middle - 6), lands.Town.Level - 1), Pause);
        }
        if ((_glance -= dt) > 0) return;
        _glance += Glance;
        Look();
    }

    /// <summary>Whoever is close enough to somebody to talk to.</summary>
    public Vendor? Beside(DimensionId id, double x, double feet) =>
        _here.Where(v => v.Dimension == id && Math.Abs(Land.Between(v.At.X + 0.5, x)) <= EarShot && Math.Abs(v.At.Row + 1 - feet) <= EarShot).MinBy(v => Math.Abs(Land.Between(v.At.X + 0.5, x)));

    /// <summary>Has one come to a room at once, for setting a scene. Null if there is no such room.</summary>
    internal Vendor? Invite(VendorKind kind, DimensionId id) =>
        claims.Strongholds.Where(l => l.Dimension == id).SelectMany(l => Lodging.On(l, lands, edits)).FirstOrDefault(r => !_here.Exists(v => v.Dimension == id && r.Holds(v.At))) is { } room ? Come(kind, id, room.Stand, Stay) : null;

    /// <summary>Whoever has no room any more is off, and whichever rooms are empty may have somebody come.</summary>
    private void Look()
    {
        _looks++;
        // Whoever is in the town is only passing through. Anywhere else in that land is as good as any.
        var staying = _here.Where(v => !lands.Town.Covers(v.Dimension, v.At.X)).ToHashSet();
        foreach (var land in claims.Strongholds)
        {
            var rooms = Lodging.On(land, lands, edits).ToArray();
            var guests = staying.Where(v => v.Dimension == land.Dimension && land.Covers(v.At.X) && Array.Exists(rooms, r => r.Holds(v.At))).ToList();
            foreach (var guest in guests) staying.Remove(guest);
            foreach (var room in rooms.Where(r => !guests.Exists(g => r.Holds(g.At))))
            {
                if (Chance(_looks, room.Stand.X * Column.Height + room.Stand.Row) >= Glance / Search) continue;
                // Never two of a kind in one place, so somebody with several rooms has several sorts of thing to look at.
                if (guests.Count < Enum.GetValues<VendorKind>().Length) guests.Add(Come(Kind(k => !guests.Exists(g => g.Kind == k)), land.Dimension, room.Stand, Stay * (5 / 6.0 + Chance(_visits, 612) / 3)));
            }
        }
        _here.RemoveAll(staying.Contains);
    }

    private Vendor Come(VendorKind kind, DimensionId id, Spot at, double stays)
    {
        var vendor = new Vendor(seed, kind, _visits++, id, at, stays);
        _here.Add(vendor);
        return vendor;
    }

    /// <summary>One of those who would, with cryptographers twice as likely as any other, since there is no doing without them.</summary>
    private VendorKind Kind(Func<VendorKind, bool> would)
    {
        VendorKind[] all = [.. Enum.GetValues<VendorKind>().Prepend(VendorKind.Cryptographer).Where(would)];
        return all[(int)(Chance(_visits, 613) * all.Length)];
    }

    private float Chance(int what, int which) => Noise.Unit(seed, what, which, 610);
}
