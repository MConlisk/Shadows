using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Light = System.Numerics.Vector3;

namespace Shadows.Game.Look;

/// <summary>
/// One light value a square, spread through the land by sweeping it in four directions: daylight from the open sky,
/// a lantern, and whatever glows. Drawn as a small picture stretched smooth over the land.
/// </summary>
internal sealed class Lighting(GraphicsDevice device) : IDisposable
{
    /// <summary>Squares past the edge of the picture that are lit too, so light arrives from outside it.</summary>
    private const int Margin = 14;
    private const float ThroughAir = 0.915f, ThroughWater = 0.86f, ThroughRock = 0.86f;
    private static readonly Light Lantern = new(1.05f, 0.84f, 0.56f);

    private Light[] _light = [];
    private float[] _keep = [];
    private Color[] _texels = [];
    private Texture2D? _picture;
    private (int Left, int Top, int Wide) _at;

    public Texture2D Picture => _picture ?? throw new InvalidOperationException("Nothing has been lit yet.");

    /// <summary>How bright it is in a square of what was last lit, 1 being daylight. The strongest of the colours counts.</summary>
    public float this[int x, int row] => _light[(row - _at.Top) * _at.Wide + x - _at.Left] is var l ? Math.Max(l.X, Math.Max(l.Y, l.Z)) : 0;

    /// <param name="lamps">Lights that are no part of the land: people's, beasts', and any on the move.</param>
    /// <param name="shades">Squares that are dark because of something moving through them.</param>
    public void Shine(Journey journey, int left, int top, int wide, int tall, Func<int, Palette> paletteAt, IEnumerable<(int X, int Row, Light Glow)> lamps, IEnumerable<Spot> shades)
    {
        var (w, h) = (wide + 2 * Margin, tall + 2 * Margin);
        _at = (left - Margin, top - Margin, w);
        if (_light.Length != w * h) (_light, _keep) = (new Light[w * h], new float[w * h]);
        Array.Clear(_light);

        for (var cx = 0; cx < w; cx++)
        {
            var x = left - Margin + cx;
            var column = journey.ColumnAt(x);
            var day = paletteAt(x).Daylight.ToVector3();
            var sun = new Light(day.X, day.Y, day.Z);
            // Open sky runs down to the ground, and on down any shaft dug beneath it.
            var sky = column.Surface;
            while (sky < Column.Height && !column[sky].IsDark() && !column.IsIndoors(sky)) sky++;
            for (var cy = 0; cy < h; cy++)
            {
                var row = top - Margin + cy;
                var tile = column[row];
                var at = cy * w + cx;
                _keep[at] = tile.IsDark() ? ThroughRock : tile == Tile.Water ? ThroughWater : ThroughAir;
                if ((row < column.Surface && !column.IsIndoors(row)) || (row < sky && row < column.Surface + 24)) _light[at] = row < column.Surface ? sun : sun * MathF.Pow(0.96f, row - column.Surface);
                if (GlowOf(tile) is { } glow && (tile != Tile.Lamp || journey.IsLit(new Spot(x, row)))) _light[at] = Light.Max(_light[at], glow);
                if (column.FittingAt(row) is { Part: Part.Burner, IsOn: true } && tile.IsOpen()) _light[at] = Light.Max(_light[at], LanternAt(0.85f));
            }
        }
        foreach (var (x, row) in shades)
        {
            var (cx, cy) = (x - left + Margin, row - top + Margin);
            if (cx >= 0 && cx < w && cy >= 0 && cy < h) _keep[cy * w + cx] = ThroughRock;
        }
        foreach (var (x, row, glow) in lamps)
        {
            var (cx, cy) = (x - left + Margin, row - top + Margin);
            if (cx >= 0 && cx < w && cy >= 0 && cy < h) _light[cy * w + cx] = Light.Max(_light[cy * w + cx], glow);
        }

        for (var pass = 0; pass < 2; pass++)
        {
            for (var y = 0; y < h; y++)
            {
                for (var x = 1; x < w; x++) Pass(y * w + x, y * w + x - 1);
                for (var x = w - 2; x >= 0; x--) Pass(y * w + x, y * w + x + 1);
            }
            for (var y = 1; y < h; y++) for (var x = 0; x < w; x++) Pass(y * w + x, (y - 1) * w + x);
            for (var y = h - 2; y >= 0; y--) for (var x = 0; x < w; x++) Pass(y * w + x, (y + 1) * w + x);
        }

        if (_picture is null || _picture.Width != wide || _picture.Height != tall)
        {
            _picture?.Dispose();
            _picture = new Texture2D(device, wide, tall);
            _texels = new Color[wide * tall];
        }
        for (var y = 0; y < tall; y++)
            for (var x = 0; x < wide; x++)
            {
                var l = _light[(y + Margin) * w + x + Margin];
                _texels[y * wide + x] = new Color(l.X, l.Y, l.Z);
            }
        _picture.SetData(_texels);
    }

    /// <summary>
    /// Has a square count as at least this bright, for whoever asks how much can be made out there: it shines by some other
    /// light than what was spread. The picture stays as it is.
    /// </summary>
    public void Brighten(int x, int row, float light)
    {
        ref var at = ref _light[(row - _at.Top) * _at.Wide + x - _at.Left];
        at = Light.Max(at, new Light(light));
    }

    /// <summary>What a block gives off by itself.</summary>
    public static Light? GlowOf(Tile tile) => tile switch
    {
        Tile.ClaimStone => new Light(1.3f, 1.05f, 0.62f),
        Tile.Crystal => new Light(0.55f, 0.3f, 0.8f),
        Tile.Lava => new Light(1.05f, 0.45f, 0.15f),
        Tile.Umbrite => new Light(0.2f, 0.62f, 0.28f),
        Tile.Lamp => LanternAt(1.35f),
        // A fire is always lit in it.
        _ when tile.Bench() is (Station.AdvancedBench, _) => LanternAt(0.7f),
        _ => null,
    };

    public static Light LanternAt(float strength) => Lantern * strength;

    public void Dispose() => _picture?.Dispose();

    private void Pass(int to, int from) => _light[to] = Light.Max(_light[to], _light[from] * _keep[to]);
}
