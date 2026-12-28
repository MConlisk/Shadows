using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>Someone else, wherever in shadow they are.</summary>
public sealed record Stranger(string Name, DimensionId Dimension, double X, double Feet, int Facing);

/// <summary>One player walking the dimensions: where they are, what they see, what they carry and what they do.</summary>
public sealed class Journey
{
    /// <summary>How far away someone can dig or build, in squares.</summary>
    public const double ArmsLength = 6;
    /// <summary>The longest step worth simulating at once. Longer, and a fall could pass through a floor.</summary>
    public const double LongestStep = 1 / 45.0;

    private readonly Lands _lands;
    private readonly ClaimBook _claims;
    private double _dug;

    public Journey(string name, Lands lands, ClaimBook claims, DimensionId start, int x)
        : this(name, lands, claims, start, x + 0.5, StandingAt(lands, start, x), new Pack()) { }

    internal Journey(string name, Lands lands, ClaimBook claims, DimensionId start, double x, double feet, Pack pack)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        (Name, _lands, _claims, Pack) = (name, lands, claims, pack);
        Body = new Body(x, feet);
        Curtain = new Curtain(start, Body.Column);
        Body.LiftClear(TileAt);
    }

    public string Name { get; }
    public Body Body { get; }
    public Curtain Curtain { get; }
    public Pack Pack { get; }

    /// <summary>The dimension underfoot. In mid-shadow this is not yet <see cref="Curtain.Heading"/>.</summary>
    public DimensionId Here => Curtain.At(Body.Column);

    /// <summary>The square being dug and how far along it is, 0 to 1.</summary>
    public (Spot Spot, double Share)? Digging { get; private set; }

    public Column ColumnAt(int x) => _lands.At(Curtain.At(x), x);

    public Tile TileAt(int x, int row) => ColumnAt(x)[row];

    public void Step(Intent want, double dt)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dt);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(dt, LongestStep);
        Body.Step(TileAt, want.Walk, want.Run, want.Jump, dt);
        Curtain.Follow(Body.Column, want.Turning);
        Dig(want.Dig, dt);
        if (want.Place is { } spot) TryPlace(spot, want.Holding);
    }

    /// <summary>Claims the dimension underfoot, once it is all you can see. You can't claim a place you are only passing through.</summary>
    public ClaimOutcome? Claim() => Curtain.IsWhole ? _claims.Claim(Name, Here) : null;

    public bool CanPlace(Spot spot, Tile tile) =>
        tile.IsSolid() && tile != Tile.Bedrock && Pack[tile] > 0
        && spot.Row is > 0 and < Column.Height && Near(spot) && !Body.Covers(spot)
        && TileAt(spot.X, spot.Row).IsOpen() && Leans(spot)
        && _claims.MayChange(Name, Curtain.At(spot.X));

    public bool CanDig(Spot spot) =>
        spot.Row is >= 0 and < Column.Height && Near(spot) && TileAt(spot.X, spot.Row).DigTime() is not null
        && _claims.MayChange(Name, Curtain.At(spot.X));

    /// <summary>Everyone near enough in shadow to be seen, and how clearly.</summary>
    public IEnumerable<(Stranger Who, float Clarity)> InSight(IEnumerable<Stranger> strangers) =>
        from who in strangers
        let clarity = Sight.Between(Here, who.Dimension)
        where clarity > 0
        select (who, clarity);

    private void TryPlace(Spot spot, Tile tile)
    {
        if (CanPlace(spot, tile) && Pack.TryTake(tile)) Change(spot, tile);
    }

    private void Dig(Spot? target, double dt)
    {
        if (target is not { } spot || !CanDig(spot))
        {
            (_dug, Digging) = (0, null);
            return;
        }
        if (Digging?.Spot != spot) _dug = 0;
        _dug += dt;
        var tile = TileAt(spot.X, spot.Row);
        var whole = tile.DigTime()!.Value;
        Digging = (spot, Math.Min(1, _dug / whole));
        if (_dug < whole) return;

        (_dug, Digging) = (0, null);
        if (tile == Tile.Trunk) Fell(spot);
        else Take(spot);
    }

    /// <summary>Cut a trunk and all of it above the cut comes down.</summary>
    private void Fell(Spot cut)
    {
        for (var row = cut.Row; row >= 0 && TileAt(cut.X, row) == Tile.Trunk; row--) Take(cut with { Row = row });
    }

    private void Take(Spot spot)
    {
        Pack.Add(TileAt(spot.X, spot.Row).Yield());
        // Digging into a lake lets the lake in. Water doesn't flow any further than this yet.
        Change(spot, TileAt(spot.X, spot.Row - 1) == Tile.Water ? Tile.Water : Tile.Air);
        // Nothing holds up a tree whose ground is gone.
        if (TileAt(spot.X, spot.Row - 1) == Tile.Trunk && TileAt(spot.X, spot.Row).IsOpen()) Fell(spot with { Row = spot.Row - 1 });
    }

    /// <summary>A change belongs to the dimension of the column it was made in, even when the next column is somewhere else.</summary>
    private void Change(Spot spot, Tile tile) => _lands.Change(Curtain.At(spot.X), spot.X, spot.Row, tile);

    private bool Near(Spot s)
    {
        var (dx, dy) = (s.X + 0.5 - Body.X, s.Row + 0.5 - (Body.Feet - Body.Height / 2));
        return dx * dx + dy * dy <= ArmsLength * ArmsLength;
    }

    /// <summary>Things are built against something: a neighbour, or the back wall of a cave.</summary>
    private bool Leans(Spot s) =>
        s.Row > ColumnAt(s.X).Surface
        || TileAt(s.X, s.Row + 1).IsSolid() || TileAt(s.X, s.Row - 1).IsSolid()
        || TileAt(s.X - 1, s.Row).IsSolid() || TileAt(s.X + 1, s.Row).IsSolid();

    private static double StandingAt(Lands lands, DimensionId id, int x)
    {
        var row = Column.Height;
        for (var c = x - 1; c <= x + 1; c++) row = Math.Min(row, lands.At(id, c).Surface);
        return row;
    }
}
