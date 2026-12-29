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
/// All of that follows from the seed and how far it reaches, so one number is all there is to keep or to send. Players are
/// told none of it. They see that the grass has gone black.
/// </summary>
public sealed class Blight
{
    /// <summary>As far as it can reach, in clicks. Then it has the town.</summary>
    public const int Most = DimensionId.Furthest;
    /// <summary>Its reach once the darkness is beaten, and there is none of it anywhere.</summary>
    public const double Cleared = -1;
    /// <summary>Pieces a dimension can lose before it is any harm to be there.</summary>
    public const int Harmless = 2;
    /// <summary>And before nobody can claim any of it.</summary>
    public const int Claimable = 5;

    private readonly ClaimBook _claims;
    /// <summary>The dials in the order they turn, a round of all twelve at a time.</summary>
    private readonly Dial[] _order;
    /// <summary>Clicks that each has turned.</summary>
    private readonly int[] _turned = new int[DimensionId.Dials];

    internal Blight(ClaimBook claims, Land land)
    {
        (_claims, Root) = (claims, Land.Around(land.Town.Middle + Land.Width / 2));
        _order = [.. Enumerable.Range(0, DimensionId.HalfWay).SelectMany(round => Enum.GetValues<Dial>().OrderBy(d => Noise.Hash(land.Seed, round, (int)d, 9001)))];
    }

    /// <summary>The column it spreads from in every dimension, half way round the world from the town.</summary>
    public int Root { get; }

    /// <summary>How far it reaches: how many clicks its dials have turned between them, and how much of the next.</summary>
    public double Reach
    {
        get;
        internal set
        {
            field = Math.Clamp(value, Cleared, Most);
            Array.Clear(_turned);
            for (var n = 0; n < (int)field; n++) _turned[(int)_order[n]]++;
            var edge = (IsCleared, _turned[(int)Dial.Ore], Taking == Dial.Ore ? (int)Math.Ceiling(Gone) : -1);
            if (edge == _edge) return;
            _edge = edge;
            OreChanges++;
        }
    }

    /// <summary>Where the edge of what it does to ore was, as far as any column could tell the difference.</summary>
    private (bool IsCleared, int Turned, int Gone) _edge;

    /// <summary>Goes up whenever there is a column anywhere whose ore it has just taken, or let go of.</summary>
    internal int OreChanges { get; private set; }

    /// <summary>How many squares the click it is turning now has gone from <see cref="Root"/>, both ways round the world.</summary>
    private double Gone => (Reach - Math.Floor(Reach)) * (Land.Width / 2.0);

    /// <summary>There is none of it anywhere any more.</summary>
    public bool IsCleared => Reach < 0;

    /// <summary>It has the town, and all of it.</summary>
    public bool HasTown => Reach >= Most;

    /// <summary>How much of all it could have it has, from 0 to 1.</summary>
    public double Share => Math.Max(0, Reach) / Most;

    /// <summary>What it is taking a little more of just now.</summary>
    public Dial? Taking => Reach is >= 0 and < Most ? _order[(int)Reach] : null;

    /// <summary>How many whole pieces of the town it has.</summary>
    public int OfTown => _turned.Count(t => t >= DimensionId.HalfWay);

    /// <summary>What its last whole click took.</summary>
    internal Dial? Last => Reach >= 1 ? _order[(int)Reach - 1] : null;

    /// <summary>How many squares past its edge a column is, for one piece of a dimension. Less than 0 is short of it, and without end is nowhere near it.</summary>
    public double GoneBy(DimensionId id, Dial dial, int x)
    {
        if (IsCleared || IsKeptOff(id, x)) return double.NegativeInfinity;
        var ahead = Math.Abs(id.WayTo(DimensionId.Bottom, dial)) - _turned[(int)dial];
        if (ahead <= 0) return double.PositiveInfinity;
        return ahead == 1 && Taking == dial ? Gone - Math.Abs(Land.Between(Root, x)) : double.NegativeInfinity;
    }

    /// <summary>Whether it has one piece of a dimension, as far as one column goes.</summary>
    public bool Has(DimensionId id, Dial dial, int x) => GoneBy(id, dial, x) > 0;

    /// <summary>Everything it has in one column, a bit for each dial.</summary>
    public int PiecesAt(DimensionId id, int x)
    {
        var pieces = 0;
        for (var d = 0; d < DimensionId.Dials; d++) if (Has(id, (Dial)d, x)) pieces |= 1 << d;
        return pieces;
    }

    /// <summary>How bad it is to be somewhere, from 0 where it does no harm to 1 where there is nothing else left.</summary>
    public double HarmAt(DimensionId id, int x) => Math.Max(0, BitOperations.PopCount((uint)PiecesAt(id, x)) - Harmless) / (double)(DimensionId.Dials - Harmless);

    /// <summary>It has so much of a place that nobody can call it theirs.</summary>
    public bool IsLost(DimensionId id, int x) => BitOperations.PopCount((uint)PiecesAt(id, x)) > Claimable;

    /// <summary>In a normal world a claim stone keeps it off, as it does everything else. In a hardcore one nothing does.</summary>
    private bool IsKeptOff(DimensionId id, int x) => _claims.Mode == Mode.Normal && _claims.At(id, x) is { IsCommon: false };
}
