using System.Numerics;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;

namespace Shadows.Core.Worlds;

/// <summary>
/// The corruption, which is the reach of the one darkness there is for the whole world.
///
/// It has twelve dials of its own, one beside each of those that open a dimension. In a new world each of them covers one
/// notch, the one at the bottom. Every so often one of them turns a click, and covers a notch more on either side. Whatever
/// a dial decides in a dimension, its grass or its trees or its water, is corrupted once that dimension's own dial stands on
/// a notch that is covered. So it takes every dimension there is at once, one piece at a time, and those furthest from the
/// town have lost nearly all of theirs before those near it have lost any. The town's own pieces are the last twelve to go.
///
/// The dials turn in an order that is different in every world, but none ever gets more than a click ahead of another. While
/// one is turning, what it takes in a dimension goes from one place in it both ways round the world, so whoever stands
/// in its way can watch it come.
///
/// It never has them for good. Once it has the town, or its heart is beaten, it draws back to where it came from and begins
/// again, and that is a round. What it had got to at its furthest is worse for it: see <see cref="Building.Wear"/>. And
/// when it was the town that fell, the land itself is laid waste, and takes the first hours of the next round to grow back.
///
/// All of that follows from the seed and a few numbers (<see cref="BlightState"/>), so they are all there is to keep or to
/// send. Players are told none of it. They see that the grass has gone black.
/// </summary>
public sealed class Blight
{
    /// <summary>As far as it can reach, in clicks. Then it has the town.</summary>
    public const int Most = DimensionId.Furthest;
    /// <summary>Its reach when its heart has only just been beaten. There is none of it anywhere until it is back up to 0.</summary>
    public const double Cleared = -1;
    /// <summary>Pieces a dimension can lose before it is any harm to be there.</summary>
    public const int Harmless = 2;
    /// <summary>And before nobody can claim any of it.</summary>
    public const int Claimable = 5;
    /// <summary>How far it has come again by the time that land it laid waste has all grown back, in clicks.</summary>
    public const double Regrowth = 24;
    /// <summary>How much of what grows is left standing on land that has just been laid waste.</summary>
    private const double Spared = 0.2;
    /// <summary>Columns side by side that are bare together, or aren't.</summary>
    private const int Patch = 6;

    /// <summary>What it covers when it reaches so far.</summary>
    private sealed class Extent(Dial[] order)
    {
        /// <summary>Clicks that each dial has turned.</summary>
        private readonly int[] _turned = new int[DimensionId.Dials];

        public double Reach
        {
            get;
            set
            {
                field = value;
                Array.Clear(_turned);
                for (var n = 0; n < (int)field; n++) _turned[(int)order[n]]++;
            }
        } = double.NaN;

        /// <summary>The one that is turning now.</summary>
        public Dial? Taking => Reach is >= 0 and < Most ? order[(int)Reach] : null;

        /// <summary>How many squares the click it is turning now has gone from the root, both ways round the world.</summary>
        public double Gone => (Reach - Math.Floor(Reach)) * (Land.Width / 2.0);

        public int this[Dial dial] => _turned[(int)dial];

        public int Whole => _turned.Count(t => t >= DimensionId.HalfWay);
    }

    /// <summary>The dials in the order they turn, a round of all twelve at a time.</summary>
    private readonly Dial[] _order;
    private readonly Extent _now, _worst;
    private readonly ulong _seed;

    internal Blight(Land land)
    {
        (_seed, Root) = (land.Seed, Land.Around(land.Town.Middle + Land.Width / 2));
        _order = [.. Enumerable.Range(0, DimensionId.HalfWay).SelectMany(round => Enum.GetValues<Dial>().OrderBy(d => Noise.Hash(land.Seed, round, (int)d, 9001)))];
        (_now, _worst) = (new(_order) { Reach = 0 }, new(_order) { Reach = 0 });
    }

    /// <summary>The column it spreads from in every dimension, half way round the world from the town.</summary>
    public int Root { get; }

    /// <summary>How far it reaches: how many clicks its dials have turned between them, and how much of the next.</summary>
    public double Reach
    {
        get => _now.Reach;
        internal set
        {
            _now.Reach = Math.Clamp(value, Cleared, Most);
            if (Reach > Peak) _worst.Reach = Reach;
            if (Peak >= Regrowth && !IsEbbing) IsWaste = false;
            Look();
        }
    }

    /// <summary>The furthest it has reached since it last began.</summary>
    public double Peak => _worst.Reach;

    /// <summary>It is drawing back to where it came from, and spreads nowhere until it is there.</summary>
    public bool IsEbbing { get; private set; }

    /// <summary>It had the town, and what it did to the land hasn't all grown back.</summary>
    public bool IsWaste { get; private set; }

    /// <summary>All there is to know of it, to keep or to send.</summary>
    public BlightState State
    {
        get => new(Reach, Peak, IsEbbing, IsWaste);
        internal set
        {
            (_worst.Reach, IsEbbing, IsWaste) = (value.Peak, value.IsEbbing, value.IsWaste);
            Reach = value.Reach;
        }
    }

    /// <summary>Has it begin to draw back.</summary>
    /// <param name="laysWaste">It had the town. Whoever beats its heart saves the land as well.</param>
    internal void TurnBack(bool laysWaste)
    {
        (IsEbbing, IsWaste) = (true, laysWaste);
        Look();
    }

    /// <summary>Has it draw back so much further, and no further than to some reach. Returns whether it has got there, and so begins again.</summary>
    internal bool Ebb(double by, double to)
    {
        Reach = Math.Max(to, Reach - by);
        if (Reach > to) return false;
        (_worst.Reach, IsEbbing) = (0, false);
        Look();
        return true;
    }

    /// <summary>Notices when there is any column it has changed.</summary>
    private void Look()
    {
        var edge = (IsCleared, _now[Dial.Ore], Taking == Dial.Ore ? (int)Math.Ceiling(_now.Gone) : -1, IsWaste ? (int)(4 * Regrown) : -1);
        if (edge == _edge) return;
        _edge = edge;
        Changes++;
    }

    /// <summary>Where the edge of what it does to ore was, and how much had grown back, as far as any column could tell the difference.</summary>
    private (bool IsCleared, int Turned, int Gone, int Regrown) _edge;

    /// <summary>Goes up whenever there is a column anywhere whose ore it has just taken, or let go of, or that has just been laid waste or grown back.</summary>
    internal int Changes { get; private set; }

    /// <summary>Clicks that land laid waste has had to grow back in.</summary>
    private double Regrown => IsEbbing ? 0 : Math.Min(Regrowth, Peak);

    /// <summary>Nothing much grows in a column, because the land has been laid waste and that much of it hasn't grown back. It is the same columns in every dimension.</summary>
    internal bool IsBare(int x) => IsWaste && Noise.Unit(_seed, Land.Around(x) / Patch, 9002) >= Spared + (1 - Spared) * (int)(4 * Regrown) / (4 * Regrowth);

    /// <summary>There is none of it anywhere, for now.</summary>
    public bool IsCleared => Reach < 0;

    /// <summary>It has the town, and all of it.</summary>
    public bool HasTown => Reach >= Most;

    /// <summary>How much of all it could have it has, from 0 to 1.</summary>
    public double Share => Math.Max(0, Reach) / Most;

    /// <summary>What it is taking a little more of just now.</summary>
    public Dial? Taking => _now.Taking;

    /// <summary>How many whole pieces of the town it has.</summary>
    public int OfTown => _now.Whole;

    /// <summary>What its last whole click took.</summary>
    internal Dial? Last => Reach >= 1 ? _order[(int)Reach - 1] : null;

    /// <summary>How many squares past its edge a column is, for one piece of a dimension. Less than 0 is short of it, and without end is nowhere near it.</summary>
    public double GoneBy(DimensionId id, Dial dial, int x) => GoneBy(_now, id, dial, x);

    private double GoneBy(Extent extent, DimensionId id, Dial dial, int x)
    {
        if (extent.Reach < 0) return double.NegativeInfinity;
        var ahead = Math.Abs(id.WayTo(DimensionId.Bottom, dial)) - extent[dial];
        if (ahead <= 0) return double.PositiveInfinity;
        return ahead == 1 && extent.Taking == dial ? extent.Gone - Math.Abs(Land.Between(Root, x)) : double.NegativeInfinity;
    }

    /// <summary>Whether it has one piece of a dimension, as far as one column goes.</summary>
    public bool Has(DimensionId id, Dial dial, int x) => GoneBy(id, dial, x) > 0;

    /// <summary>Everything it has in one column, a bit for each dial.</summary>
    public int PiecesAt(DimensionId id, int x) => PiecesAt(_now, id, x);

    private int PiecesAt(Extent extent, DimensionId id, int x)
    {
        var pieces = 0;
        for (var d = 0; d < DimensionId.Dials; d++) if (GoneBy(extent, id, (Dial)d, x) > 0) pieces |= 1 << d;
        return pieces;
    }

    /// <summary>How bad it is to be somewhere, from 0 where it does no harm to 1 where there is nothing else left.</summary>
    public double HarmAt(DimensionId id, int x) => Math.Max(0, BitOperations.PopCount((uint)PiecesAt(id, x)) - Harmless) / (double)(DimensionId.Dials - Harmless);

    /// <summary>It did harm somewhere at its furthest, whether or not it still does. Whatever was built there is the worse for it.</summary>
    public bool Overtook(DimensionId id, int x) => BitOperations.PopCount((uint)PiecesAt(_worst, id, x)) > Harmless;

    /// <summary>It has so much of a place that nobody can call it theirs.</summary>
    public bool IsLost(DimensionId id, int x) => BitOperations.PopCount((uint)PiecesAt(id, x)) > Claimable;
}

/// <summary>Everything about the corruption that changes.</summary>
/// <param name="Reach">How far it reaches.</param>
/// <param name="Peak">The furthest it has reached since it last began.</param>
public readonly record struct BlightState(double Reach, double Peak, bool IsEbbing = false, bool IsWaste = false)
{
    internal bool IsSound => Reach is >= Blight.Cleared and <= Blight.Most && Peak is >= 0 and <= Blight.Most && Reach <= Peak && (!IsWaste || IsEbbing || Peak < Blight.Regrowth);
}
