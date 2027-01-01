using System.Collections;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;

namespace Shadows.Core.Worlds;

/// <summary>
/// One vertical slice of one dimension, sky to bedrock. Land is made and stored in columns and not in square chunks
/// because a walker in shadow sees neighbouring columns from different dimensions side by side.
/// </summary>
public sealed class Column(DimensionId dimension, int x)
{
    /// <summary>Squares from sky to bedrock. Row 0 is the top. There are three folds of a thousand and twenty-four rows.</summary>
    public const int Height = Folds.Count * Folds.Height;

    private readonly Tile[] _tiles = new Tile[Height];
    // Most columns have neither, so most columns don't pay for them.
    private BitArray? _echo;
    private BitArray? _indoors;
    private BitArray? _placed;
    private BitArray? _carried;
    private BitArray? _worn;
    private Fitting[]? _fittings;

    public DimensionId Dimension { get; } = dimension;
    public int X { get; } = x;

    /// <summary>First row of ground, before anyone dug here. Below it, open space is a cave and not sky.</summary>
    public int Surface { get; internal set; }

    /// <summary>What kind of country it is part of.</summary>
    public Ground Ground { get; internal set; }

    /// <summary>Which kind of under-country the first fold has in this column.</summary>
    public DeepBiome Deep0 { get; internal set; }
    /// <summary>Which kind of under-country the second fold has in this column. The bottom fold is always lava.</summary>
    public DeepBiome Deep1 { get; internal set; }

    /// <summary>Which of the <see cref="Trees"/> grows here, if one does.</summary>
    public byte TreeKind { get; internal set; }

    /// <summary>The top of a tree that still stands, and is tall enough to have any leaves.</summary>
    public bool HasCrownAt(int row)
    {
        if (TreeKind == Town.NoTree || row > Surface - 3 || this[row] != Tile.Trunk || this[row - 1] == Tile.Trunk) return false;
        for (var under = row + 1; under < Surface; under++) if (this[under] != Tile.Trunk) return false;
        return true;
    }

    internal Span<Tile> Raw => _tiles;

    /// <summary>Above the sky is air; below the bedrock is more bedrock.</summary>
    public Tile this[int row] => row < 0 ? Tile.Air : row >= Height ? Tile.Bedrock : _tiles[row];

    /// <summary>This square is here only because of something built in a dimension nearby. It is worth nothing dug up.</summary>
    public bool IsEcho(int row) => _echo is not null && row is >= 0 and < Height && _echo[row];

    /// <summary>Part of the land itself, and not something anybody put here or built nearby.</summary>
    public bool IsNatural(int row) => !IsEcho(row) && !(_placed is not null && row is >= 0 and < Height && _placed[row]);

    /// <summary>Under someone's roof, so there is a wall behind it and not the sky.</summary>
    public bool IsIndoors(int row) => _indoors is not null && row is >= 0 and < Height && _indoors[row];

    /// <summary>What is on the wall here, or on the ground, behind whatever fills the square.</summary>
    public Fitting FittingAt(int row) => _fittings is not null && row is >= 0 and < Height ? _fittings[row] : default;

    /// <summary>There is something behind this square to put things on: the back of a cave, the inside of a house, or a wall somebody put up.</summary>
    public bool HasWall(int row) => row > Surface || IsIndoors(row) || FittingAt(row).HasWall;

    /// <summary>What fills this square belongs to something that can move, and is only resting here.</summary>
    public bool IsCarried(int row) => _carried is not null && row is >= 0 and < Height && _carried[row];

    /// <summary>The corruption has had what somebody put here. It still stands, but it won't a second time.</summary>
    public bool IsWorn(int row) => _worn is not null && row is >= 0 and < Height && _worn[row];

    internal void SetWorn(int row)
    {
        if (row is >= 0 and < Height) (_worn ??= new BitArray(Height))[row] = true;
    }

    /// <summary>Puts down something real.</summary>
    internal void Set(int row, Tile tile)
    {
        _tiles[row] = tile;
        if (_worn is not null) _worn[row] = false;
        if (_echo is not null) _echo[row] = false;
    }

    /// <summary>Puts down something that somebody did.</summary>
    internal void SetPlaced(int row, Tile tile)
    {
        Set(row, tile);
        (_placed ??= new BitArray(Height))[row] = true;
    }

    internal void SetEcho(int row, Tile tile)
    {
        if (row is < 1 or >= Height - 6) return;
        _tiles[row] = tile;
        (_echo ??= new BitArray(Height))[row] = true;
    }

    /// <summary>Puts a piece of a machine at rest over whatever is here.</summary>
    internal void SetCarried(int row, Tile tile)
    {
        if (row is < 0 or >= Height) return;
        SetPlaced(row, tile);
        (_carried ??= new BitArray(Height))[row] = true;
    }

    internal void Fit(int row, Fitting fitting)
    {
        if (_fittings is null && fitting.IsNothing) return;
        (_fittings ??= new Fitting[Height])[row] = fitting;
    }

    internal void SetIndoors(int row, bool indoors = true)
    {
        if (row is < 0 or >= Height || (!indoors && _indoors is null)) return;
        (_indoors ??= new BitArray(Height))[row] = indoors;
    }

    internal bool IsSameAs(Column other) => _tiles.AsSpan().SequenceEqual(other._tiles) && Surface == other.Surface;

    /// <summary>A column that can be changed without changing this one.</summary>
    internal Column Copy()
    {
        var copy = new Column(Dimension, X) { Surface = Surface, TreeKind = TreeKind, Ground = Ground, Deep0 = Deep0, Deep1 = Deep1 };
        _tiles.CopyTo(copy._tiles, 0);
        return copy;
    }
}
