using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Game.Look;

/// <summary>What to draw in a square, for the soft edge between what can be seen and what can't to lie over.</summary>
internal enum Showing : byte
{
    /// <summary>Nothing. The edge is nowhere near.</summary>
    Nothing,
    /// <summary>What is there.</summary>
    Itself,
    /// <summary>More of the rock or earth that can be seen beside it, whatever is really there.</summary>
    More,
    /// <summary>Something plain and dark, or the sky would shine through from behind.</summary>
    Blank,
}

/// <summary>
/// What your own character can see. The rest is not dark, it isn't drawn: a picture as plain as a wall lies over it, and
/// anything drawn on top asks here first. What comes into sight or goes out of it does so in a moment and not at once, and
/// for that moment it is still drawn.
/// </summary>
internal sealed class Vision(GraphicsDevice device) : IDisposable
{
    private const float Haste = 13;
    /// <summary>After this long with nothing drawn, or this far away, there is nothing to ease from.</summary>
    private const double Lately = 0.3;
    /// <summary>How much shows of the rock behind the face of it, one square in and on from there.</summary>
    private static readonly float[] Rims = [0.95f, 0.88f, 0.78f, 0.66f, 0.53f, 0.4f, 0.28f, 0.18f, 0.1f, 0.04f];
    /// <summary>Squares down from the sky that the shape of the land can be made out for, if nothing else of it can.</summary>
    public const int Skin = 8;
    /// <summary>How much shows of the land against the sky whoever can see it, from the face of it down. Its shape is no secret, only who is there.</summary>
    private static readonly float[] Outlines = [0.7f, 0.6f, 0.48f, 0.36f, 0.26f, 0.18f, 0.11f, 0.05f];
    /// <summary>How much shows of the wall at the back of a room over the ground, but not of what stands in front of it.</summary>
    private const float Within = 0.4f;
    private static readonly (int X, int Row)[] Sides = [(0, -1), (1, 0), (0, 1), (-1, 0)];

    private readonly Eyeshot _eyes = new();
    private readonly HashSet<Spot> _passing = [], _sails = [];
    private float[] _seen = [], _last = [], _rim = [], _outline = [];
    private bool[] _dark = [];
    private Showing[] _showing = [];
    private Tile[] _behind = [];
    private Color[] _texels = [];
    private Rectangle _at, _was;
    private double _time = double.NegativeInfinity;
    private Texture2D? _picture;

    /// <summary>Lies over everything, one point a square, to be stretched smooth.</summary>
    public Texture2D Picture => _picture ?? throw new InvalidOperationException("Nobody has looked yet.");

    /// <summary>Whether any of a square can be seen now, whatever is still on its way out of sight.</summary>
    public bool Reaches(int x, int row) => _eyes[x, row] > 0;

    /// <summary>How much of a square can be seen, or could a moment ago.</summary>
    public float this[int x, int row] => _at.Contains(x, row) ? _seen[(row - _at.Y) * _at.Width + x - _at.X] : 0;

    /// <summary>
    /// What to draw in a square, and what of. The light goes on a little way into the ground behind the face of it, and must
    /// not give away ore or a cave.
    /// </summary>
    public (Showing How, Tile More) At(int x, int row) => _at.Contains(x, row) ? (_showing[(row - _at.Y) * _at.Width + x - _at.X], _behind[(row - _at.Y) * _at.Width + x - _at.X]) : default;

    /// <summary>How much of somebody can be seen: as much as of the best of them.</summary>
    public float Of(double x, double feet, double tall)
    {
        var most = 0f;
        for (var row = (int)Math.Floor(feet - tall + 0.2); row <= (int)Math.Floor(feet - 0.2); row++)
            for (var column = (int)Math.Floor(x - 0.45); column <= (int)Math.Floor(x + 0.45); column++) most = Math.Max(most, this[column, row]);
        return most;
    }

    /// <param name="isAjar">Whether a door stands open.</param>
    /// <param name="passing">Squares that something dark is moving through.</param>
    /// <param name="sails">Squares with sails in them. Those are seen past while they turn, and so they are at rest.</param>
    /// <param name="veil">What is over whatever can't be seen.</param>
    /// <param name="isWhole">There is nobody whose eyes these are, so all of it can be seen.</param>
    public void Look(Journey journey, Rectangle at, Func<Spot, bool> isAjar, IEnumerable<Spot> passing, IEnumerable<Spot> sails, Color veil, double time, bool isWhole)
    {
        var size = at.Width * at.Height;
        (_seen, _last) = (_last, _seen);
        (_was, _at) = (_at, at);
        if (_seen.Length != size) _seen = new float[size];
        if (_rim.Length != size) (_rim, _outline, _dark, _showing, _behind, _texels) = (new float[size], new float[size], new bool[size], new Showing[size], new Tile[size], new Color[size]);
        _passing.Clear();
        _passing.UnionWith(passing);
        _sails.Clear();
        _sails.UnionWith(sails);
        for (var cx = 0; cx < at.Width; cx++)
        {
            var column = journey.ColumnAt(at.X + cx);
            // The first solid thing under the open sky, whether that is the ground or a roof.
            var deep = -1;
            for (var row = at.Y - 40; row < at.Y; row++)
                if (deep >= 0 || column[row].IsSolid() || column.IsIndoors(row) || column.FittingAt(row).HasWall || row >= column.Surface) deep++;
            for (var cy = 0; cy < at.Height; cy++)
            {
                var (tile, spot) = (column[at.Y + cy], new Spot(at.X + cx, at.Y + cy));
                if (deep >= 0 || column[spot.Row].IsSolid() || column.IsIndoors(spot.Row) || column.FittingAt(spot.Row).HasWall || spot.Row >= column.Surface) deep++;
                _outline[cy * at.Width + cx] = deep < 0 ? Outlines[0] : column.IsIndoors(spot.Row) && spot.Row < column.Surface ? Within : deep < Outlines.Length ? Outlines[deep] : 0;
                _dark[cy * at.Width + cx] = (tile.IsDark() && !(tile == Tile.Door && isAjar(spot)) && !_sails.Contains(spot)) || _passing.Contains(spot);
            }
        }
        _eyes.Look(journey.Body.X, journey.Body.Eyes, at.X, at.Y, at.Width, at.Height, _dark);

        var passed = time - _time;
        _time = time;
        var ease = passed is < 0 or > Lately ? 1 : 1 - MathF.Exp(-(float)passed * Haste);
        for (var n = 0; n < size; n++)
        {
            var (x, row) = (at.X + n % at.Width, at.Y + n / at.Width);
            var now = isWhole ? 1 : _eyes[x, row];
            var before = _was.Contains(x, row) ? _last[(row - _was.Y) * _was.Width + x - _was.X] : now;
            var next = before + (now - before) * ease;
            _seen[n] = Math.Abs(now - next) < 0.02f ? now : next;
        }

        Array.Clear(_rim);
        for (var deep = 0; deep < Rims.Length; deep++)
            for (var n = 0; n < size; n++)
            {
                // The first goes on from what can be seen, and the next from the first.
                var isFrom = deep == 0 ? _dark[n] && _seen[n] > 0 : _rim[n] > 0 && _seen[n] <= 0 && _rim[n] > Rims[deep];
                if (!isFrom || (deep == 0 ? Plain(journey.ColumnAt(at.X + n % at.Width)[at.Y + n / at.Width]) : _behind[n]) is not { } plain) continue;
                var share = deep == 0 ? _seen[n] * Rims[0] : Rims[deep] / Rims[deep - 1] * _rim[n];
                foreach (var (dx, dy) in Sides)
                {
                    var (cx, cy) = (n % at.Width + dx, n / at.Width + dy);
                    if (cx < 0 || cx >= at.Width || cy < 0 || cy >= at.Height || cy * at.Width + cx is var to && (_seen[to] > 0 || _rim[to] >= share)) continue;
                    (_rim[to], _behind[to]) = (share, plain);
                }
            }

        for (var n = 0; n < size; n++) _showing[n] = _seen[n] > 0 ? Showing.Itself : AtEdge(n % at.Width, n / at.Width);

        if (_picture is null || _picture.Width != at.Width || _picture.Height != at.Height)
        {
            _picture?.Dispose();
            _picture = new Texture2D(device, at.Width, at.Height);
        }
        for (var n = 0; n < size; n++) _texels[n] = veil * (1 - Math.Max(_seen[n], Math.Max(_rim[n], _outline[n])));
        _picture.SetData(_texels);
    }

    /// <summary>For a square that can't be seen. Open ground goes on into it, and the dark comes over that by degrees.</summary>
    private Showing AtEdge(int cx, int cy)
    {
        var how = _rim[cy * _at.Width + cx] > 0 ? Showing.More : Showing.Nothing;
        for (var ny = Math.Max(0, cy - 1); ny <= Math.Min(_at.Height - 1, cy + 1); ny++)
            for (var nx = Math.Max(0, cx - 1); nx <= Math.Min(_at.Width - 1, cx + 1); nx++)
            {
                var beside = ny * _at.Width + nx;
                if (_seen[beside] > 0 && !_dark[beside] && !_dark[cy * _at.Width + cx]) return Showing.Itself;
                if (how == Showing.Nothing && (_seen[beside] > 0 || _rim[beside] > 0)) how = Showing.Blank;
            }
        return how;
    }

    public void Dispose() => _picture?.Dispose();

    /// <summary>What rock or earth is more of. Behind anything that somebody built there is no telling.</summary>
    public static Tile? Plain(Tile face) => face switch
    {
        Tile.Turf or Tile.Dirt or Tile.Snow or Tile.Ash => Tile.Dirt,
        Tile.Sand or Tile.Clay or Tile.Stone or Tile.Deepstone or Tile.Bedrock or Tile.Obsidian => face,
        _ when face.IsOre() => Tile.Stone,
        _ => null,
    };
}
