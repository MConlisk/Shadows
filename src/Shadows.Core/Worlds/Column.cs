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

    public DimensionId Dimension { get; } = dimension;
    public int X { get; } = x;

    /// <summary>First row of ground as nature left it. Below it, open space is a cave and not sky.</summary>
    public int Surface { get; internal set; }

    /// <summary>Which of the five kinds of tree grows here, if one does.</summary>
    public byte TreeKind { get; internal set; }

    internal Span<Tile> Raw => _tiles;

    /// <summary>Above the sky is air; below the bedrock is more bedrock.</summary>
    public Tile this[int row] => row < 0 ? Tile.Air : row >= Height ? Tile.Bedrock : _tiles[row];

    internal void Set(int row, Tile tile) => _tiles[row] = tile;
}
