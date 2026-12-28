using System.Collections;
using Shadows.Core.Dimensions;

namespace Shadows.Core.Worlds;

/// <summary>
/// One vertical slice of one dimension, sky to bedrock. Land is made and stored in columns and not in square chunks
/// because a walker in shadow sees neighbouring columns from different dimensions side by side.
/// </summary>
public sealed class Column(DimensionId dimension, int x)
{
    /// <summary>Squares from sky to bedrock. Row 0 is the top.</summary>
    public const int Height = 1024;

    private readonly Tile[] _tiles = new Tile[Height];
    // Most columns have neither, so most columns don't pay for them.
    private BitArray? _echo;
    private BitArray? _indoors;
    private BitArray? _placed;

    public DimensionId Dimension { get; } = dimension;
    public int X { get; } = x;

    /// <summary>First row of ground, before anyone dug here. Below it, open space is a cave and not sky.</summary>
    public int Surface { get; internal set; }

    /// <summary>Which of the five kinds of tree grows here, if one does.</summary>
    public byte TreeKind { get; internal set; }

    internal Span<Tile> Raw => _tiles;

    /// <summary>Above the sky is air; below the bedrock is more bedrock.</summary>
    public Tile this[int row] => row < 0 ? Tile.Air : row >= Height ? Tile.Bedrock : _tiles[row];

    /// <summary>This square is here only because of something built in a dimension nearby. It is worth nothing dug up.</summary>
    public bool IsEcho(int row) => _echo is not null && row is >= 0 and < Height && _echo[row];

    /// <summary>Part of the land itself, and not something anybody put here or built nearby.</summary>
    public bool IsNatural(int row) => !IsEcho(row) && !(_placed is not null && row is >= 0 and < Height && _placed[row]);

    /// <summary>Under someone's roof, so there is a wall behind it and not the sky.</summary>
    public bool IsIndoors(int row) => _indoors is not null && row is >= 0 and < Height && _indoors[row];

    /// <summary>Puts down something real.</summary>
    internal void Set(int row, Tile tile)
    {
        _tiles[row] = tile;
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

    internal void SetIndoors(int row, bool indoors = true)
    {
        if (row is < 0 or >= Height || (!indoors && _indoors is null)) return;
        (_indoors ??= new BitArray(Height))[row] = indoors;
    }

    internal bool IsSameAs(Column other) => _tiles.AsSpan().SequenceEqual(other._tiles) && Surface == other.Surface;

    /// <summary>A column that can be changed without changing this one.</summary>
    internal Column Copy()
    {
        var copy = new Column(Dimension, X) { Surface = Surface, TreeKind = TreeKind };
        _tiles.CopyTo(copy._tiles, 0);
        return copy;
    }
}
