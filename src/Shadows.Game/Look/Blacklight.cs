using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Game.Look;

/// <summary>
/// Everything the darkness looks like: the corruption over whichever pieces of the land it has, the sky if it has that, its
/// heart, and the lightning it throws. Nearly all of it is done by shaders. On a computer that can't run them it is drawn plainly, so that whatever can
/// hurt anyone can always be seen.
/// </summary>
internal sealed class Blacklight(GraphicsDevice device, SpriteBatch batch, Sheet sheet, Art art) : IDisposable
{
    private const int U = Sheet.Unit;
    /// <summary>Rock no further than this from the open air is part of the cliffs, and not of what lies under them.</summary>
    private const int Cliffs = 14;
    /// <summary>Columns from the edge of the corruption to where it is at its worst.</summary>
    private const float Edge = 26;
    /// <summary>Squares from the middle of the heart to where its light is at its strongest, and to where there is none left.</summary>
    private const float Full = 5, Dim = 26;
    /// <summary>Squares over the ground that the corruption stands up to.</summary>
    private const int Rises = 9;
    /// <summary>Squares from the middle of anybody in which none of that stands, so that nobody is hidden by it, and over which it comes back.</summary>
    private const double Clear = 0.9, Clears = 1.6;
    /// <summary>Seconds that lightning can be seen for. It is over sooner, but it stays on the eye.</summary>
    private const double Lingers = 0.42;
    private const int HeartSize = 200, BoltWide = 64;

    private readonly Shader? _blight = Shader.TryMake(device, batch, "blight", ["Land", "Light", "Map"], ["Size", "Grid", "When"]);
    private readonly Shader? _sky = Shader.TryMake(device, batch, "sky", ["Picture", "Map"], ["Size", "Grid", "When"]);
    private readonly Shader? _heart = Shader.TryMake(device, batch, "heart", ["Picture"], ["Ball", "State"]);
    private readonly Shader? _bolt = Shader.TryMake(device, batch, "bolt", ["Picture"], ["Bolt", "Stage"]);
    private readonly Texture2D _blank = Blank(device);

    /// <summary>How far gone each piece of each column in view is, all of one piece after the other. Then what that comes to for a column, and for each square.</summary>
    private float[] _gone = [], _share = [], _black = [];
    private float[] _glow = [];
    private readonly HashSet<Spot> _leaves = [];
    private readonly List<Spot> _lamps = [], _beside = [];
    private Color[] _texels = [];
    private Texture2D? _map;
    private Rectangle _at;
    private Heart? _now;
    private double _moodAt, _hurtAt = double.NegativeInfinity;
    private IReadOnlyList<int> _struck = [];
    private double _struckAt = double.NegativeInfinity, _struckFrom;

    /// <summary>There is something of the darkness to be seen, in the part of the world last looked at.</summary>
    public bool IsNear { get; private set; }

    /// <summary>It is lighting the land just now, in place of whatever does otherwise.</summary>
    public bool LightsLand => IsNear && HasShaders;

    private bool HasShaders => _blight is not null && _sky is not null && _heart is not null && _bolt is not null;

    /// <summary>Works out how far gone everything in view is, and how much black light falls on each square.</summary>
    /// <param name="clarity">How plainly the heart can be seen from the dimension they are in.</param>
    /// <param name="living">Where everyone is who can be seen, beasts too.</param>
    /// <param name="hasSiteGone">Whether a column is part of a ruin or a hold that the corruption has.</param>
    /// <param name="isSeen">Whether what is really in a square is drawn there.</param>
    public void Look(Journey journey, Blight blight, Heart? heart, float clarity, Rectangle at, double time, IReadOnlyList<double> living, Func<int, bool> hasSiteGone, Func<int, int, bool> isSeen)
    {
        Follow(heart, time);
        _at = at;
        IsNear = Measure(journey, blight, at) | (_now is not null && clarity > 0);
        if (!IsNear) return;

        var squares = at.Width * at.Height;
        if (_glow.Length != squares) (_glow, _black, _texels) = (new float[squares], new float[squares], new Color[squares]);
        FindLeaves(journey, at);
        FindLamps(journey, at);
        for (var cx = 0; cx < at.Width; cx++)
        {
            var column = journey.ColumnAt(at.X + cx);
            _beside.Clear();
            foreach (var lamp in _lamps) if (Math.Abs(lamp.X - at.X - cx) <= Journey.LampReach) _beside.Add(lamp);
            var over = Rises;
            var nearest = double.MaxValue;
            foreach (var one in living) nearest = Math.Min(nearest, Math.Abs(one - (at.X + cx + 0.5)));
            var room = (float)Math.Clamp((nearest - Clear) / Clears, 0, 1);
            var (air, hills, isSite) = (Of(Dial.Air, cx), Of(Dial.Hills, cx), hasSiteGone(at.X + cx));
            for (var cy = at.Height - 1; cy >= 0; cy--)
            {
                var (row, n) = (at.Y + cy, cy * at.Width + cx);
                var (tile, isLeaf) = (column[row], _leaves.Contains(new Spot(at.X + cx, row)));
                // An ore, a trap or a cave that can't be seen doesn't shine through the rock, or that would tell where it is.
                if (row >= column.Surface && !column.IsIndoors(row) && !isSeen(at.X + cx, row)) tile = Vision.Plain(tile) ?? Tile.Stone;
                var isSolid = tile.IsSolid();
                over = isSolid ? 0 : over + 1;
                _glow[n] = LightAt(at.X + cx + 0.5, row + 0.5, clarity, time);
                // How black it can go. What somebody built is not eaten through as the land is, and nobody is to be lost to sight behind a tree.
                // Nor is the ore that has turned, which shines through it, and a trap has to be there to be seen.
                var body = isSolid ? tile == Tile.Umbrite ? 0.1f : tile.IsTrap() ? 0.35f : column.IsNatural(row) ? 1 : 0.3f : tile == Tile.Trunk || isLeaf ? 0.9f * room : tile == Tile.Water ? 0.7f * room : 0;
                var (gone, near) = (0f, isSolid ? 1f : 0);
                if (isSolid || isLeaf || tile is Tile.Trunk or Tile.Water || row >= column.Surface || column.IsIndoors(row)) 
                    gone = Math.Max(isSite && column.IsNatural(row) ? isSolid ? 1 : 0.55f : 0, OfWhat(column, row, tile, isLeaf) is { } piece ? Of(piece, cx) : _share[cx]);
                else
                {
                    // Over the ground there is only the air, with a mist in it, and whatever stands up out of the hills.
                    var low = Math.Max(0, 1 - (over - 1) / (float)Rises);
                    (gone, near) = (Math.Max(air, low > 0 ? hills : 0), room * low * (hills > 0 ? 1 : 0.4f));
                }
                // The top row is just out of view, and is where the sky looks. No lamp shines on that.
                _black[n] = cy == 0 ? Of(Dial.Light, cx) : gone * (1 - Kept(_beside, at.X + cx, row));
                _texels[n] = new Color(_black[n], body, _glow[n], near);
            }
        }
        if (_map is null || _map.Width != at.Width || _map.Height != at.Height)
        {
            _map?.Dispose();
            _map = new Texture2D(device, at.Width, at.Height);
        }
        _map.SetData(_texels);
    }

    /// <summary>Finds out how far gone every piece of every column in view is. Returns whether any of them is at all.</summary>
    private bool Measure(Journey journey, Blight blight, Rectangle at)
    {
        const int spread = (int)Edge / 4;
        if (_share.Length != at.Width) (_gone, _share) = (new float[DimensionId.Dials * at.Width], new float[at.Width]);
        Array.Clear(_gone);
        Array.Clear(_share);
        if (blight.Reach <= 0) return false;
        var isAny = false;
        Span<float> raw = stackalloc float[at.Width + 2 * spread];
        for (var piece = 0; piece < DimensionId.Dials; piece++)
        {
            for (var n = 0; n < raw.Length; n++)
            {
                var x = at.X - spread + n;
                raw[n] = blight.GoneBy(journey.Curtain.At(x), (Dial)piece, x) is > 0 and var by ? (float)Math.Clamp(by / Edge, 0.12, 1) : 0;
                isAny |= raw[n] > 0;
            }
            for (var n = 0; n < at.Width; n++)
            {
                var sum = 0f;
                foreach (var one in raw.Slice(n, 2 * spread + 1)) sum += one;
                _gone[piece * at.Width + n] = sum / (2 * spread + 1);
                _share[n] += sum / (2 * spread + 1) / DimensionId.Dials;
            }
        }
        return isAny;
    }

    private float Of(Dial piece, int cx) => _gone[(int)piece * _at.Width + cx];

    /// <summary>Which piece of a dimension something is part of. Null for what somebody built, which is no part of it.</summary>
    private static Dial? OfWhat(Column column, int row, Tile tile, bool isLeaf) => tile switch
    {
        _ when isLeaf => Dial.Trees,
        Tile.Trunk => Dial.Growth,
        Tile.Water => Dial.Water,
        _ when !tile.IsSolid() => column.IsIndoors(row) ? null : Dial.Caves,
        _ when !column.IsNatural(row) => null,
        Tile.Turf => Dial.Grass,
        Tile.Dirt => Dial.Soil,
        _ when tile.IsLoose() => Dial.Soil,
        _ when tile.IsOre() => Dial.Ore,
        Tile.Stone when row < column.Surface + Cliffs => Dial.Crags,
        _ => Dial.Stone,
    };

    /// <summary>Marks every square with any of the leaves of a tree in it.</summary>
    private void FindLeaves(Journey journey, Rectangle at)
    {
        const int half = Scene.Leaves;
        _leaves.Clear();
        for (var x = at.X - half; x < at.Right + half; x++)
        {
            var column = journey.ColumnAt(x);
            for (var row = column.Surface - 1; column[row] == Tile.Trunk; row--)
                if (column.HasCrownAt(row))
                {
                    // Every one of them is rounder than its picture, and starts some way up the trunk.
                    var tree = art.Tree(column.TreeKind, column.Surface - row, Noise.Hash(10, Land.Around(x), 0));
                    var (wide, tall, foot) = (tree.Wide / U / 2, tree.Tall / U, column.Surface - tree.Tall / U * 0.3f);
                    for (var dx = -half; dx <= half; dx++)
                        for (var up = (int)(tall * 0.72f); up >= 0; up--)
                            if (Math.Pow(dx / wide, 2) + Math.Pow((up - tall * 0.35f) / (tall * 0.4f), 2) <= 1) _leaves.Add(new Spot(x + dx, (int)foot - up));
                }
        }
        // A trunk goes with the leaves for as far as they hide it.
        _leaves.RemoveWhere(s => journey.ColumnAt(s.X) is var column && (column[s.Row] is not (Tile.Air or Tile.Trunk) || s.Row >= column.Surface));
    }

    /// <summary>Every lamp that is lit and shines on some of what is in view.</summary>
    private void FindLamps(Journey journey, Rectangle at)
    {
        _lamps.Clear();
        for (var x = at.X - Journey.LampReach; x < at.Right + Journey.LampReach; x++)
        {
            var column = journey.ColumnAt(x);
            for (var row = Math.Max(0, at.Y - Journey.LampReach); row < Math.Min(Column.Height, at.Bottom + Journey.LampReach); row++)
                if (column[row] == Tile.Lamp && journey.IsLit(new Spot(x, row))) _lamps.Add(new Spot(x, row));
        }
    }

    /// <summary>How far lamps keep the corruption off a square, 0 to 1. It is as far as they keep whoever stands there from harm, so that it can be seen.</summary>
    private static float Kept(List<Spot> lamps, int x, int row)
    {
        if (lamps.Count == 0) return 0;
        var least = float.MaxValue;
        foreach (var lamp in lamps) least = Math.Min(least, (lamp.X - x) * (lamp.X - x) + (lamp.Row - row) * (lamp.Row - row));
        return Math.Clamp((Journey.LampReach + 0.5f - MathF.Sqrt(least)) / 1.5f, 0, 1);
    }

    /// <summary>How much of a column in view is gone, 0 to 1.</summary>
    public float GoneAt(int x) => IsNear ? _share[x - _at.X] : 0;

    /// <summary>How much of the sky over it is.</summary>
    public float SkyGoneAt(int x) => IsNear ? Of(Dial.Light, x - _at.X) : 0;

    /// <summary>Whatever black light falls on can be made out, however dark the night.</summary>
    public void Reveal(Lighting lighting)
    {
        if (!IsNear) return;
        for (var cx = 0; cx < _at.Width; cx++)
            for (var cy = 0; cy < _at.Height; cy++)
                if (cy > 0 && Math.Max(_black[cy * _at.Width + cx], _glow[cy * _at.Width + cx]) is > 0.05f and var light) lighting.Brighten(_at.X + cx, _at.Y + cy, light);
    }

    /// <summary>The sky wherever that is corrupted, over the sky there would be.</summary>
    public void DrawSky(View view, double time)
    {
        var hasSky = false;
        for (var cx = 0; cx < _at.Width && !hasSky; cx++) hasSky = Of(Dial.Light, cx) > 0;
        if (!hasSky) return;
        Set(_sky!, view, time);
        _sky!.Show("Map", _map!);
        device.SamplerStates[1] = SamplerState.LinearClamp;
        Draw(_sky!, _blank, new Rectangle(0, 0, view.Size.X, view.Size.Y), Color.White, View.Flat);
    }

    /// <summary>The land, lit.</summary>
    public void DrawLand(Texture2D land, Texture2D light, View view, double time)
    {
        Set(_blight!, view, time);
        _blight!.Show("Light", light);
        _blight.Show("Map", _map!);
        device.SamplerStates[1] = device.SamplerStates[2] = SamplerState.LinearClamp;
        Draw(_blight, land, new Rectangle(0, 0, view.Size.X, view.Size.Y), Color.White, View.Flat);
    }

    /// <summary>The heart, and its lightning.</summary>
    /// <param name="columnAt">The land, for where lightning ends.</param>
    public void DrawHeart(View view, Func<int, Column> columnAt, float clarity, double time)
    {
        if (!IsNear) return;
        if (!HasShaders) DrawPlainGround(view, columnAt, time);
        if (_now is not { } heart || clarity <= 0) return;
        var (x, y) = ((float)(heart.X * U) - view.Corner.X, (float)(heart.Row * U) - view.Corner.Y);

        if (heart.Mood == Mood.Gathering)
            foreach (var mark in heart.Marks) DrawBolt(mark, heart.Row, isWarning: true, (float)Math.Clamp((time - _moodAt) / 1.1, 0, 1));
        if (time - _struckAt < Lingers)
            foreach (var mark in _struck) DrawBolt(mark, _struckFrom, isWarning: false, (float)((time - _struckAt) / Lingers));

        var temper = heart.Mood switch { Mood.Gathering => (float)Math.Clamp((time - _moodAt) / 0.8, 0, 1), Mood.Striking => 1, Mood.Stalking => 0.35f, Mood.Spent => 0.1f, _ => 0 };
        var isOpen = heart.Mood == Mood.Spent ? (float)Math.Clamp((time - _moodAt) / 0.5, 0, 1) : 0;
        var hurt = (float)Math.Max(0, 1 - (time - _hurtAt) / 0.22);
        if (HasShaders)
        {
            _heart!["Ball"] = new Vector4(HeartSize, HeartSize, (float)Heart.Radius * U, heart.Health);
            _heart["State"] = new Vector4((float)(time % 4096), temper, isOpen, hurt);
            Draw(_heart, _blank, new Rectangle((int)x - HeartSize / 2, (int)y - HeartSize / 2, HeartSize, HeartSize), Color.White * clarity, view.Lens);
        }
        else
        {
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, transformMatrix: view.Lens);
            Disc(Heart.Radius * 1.5, new Color(96, 24, 190) * (0.45f * clarity));
            Disc(Heart.Radius, (hurt > 0 ? Color.White : isOpen > 0 ? new Color(70, 20, 120) : new Color(8, 2, 14)) * clarity);
            for (var n = 0; n < 5; n++)
            {
                var turn = n * 1.257 + Math.Floor(time * 6) * 0.7;
                for (var out_ = 4; out_ < Heart.Radius * U; out_ += 2) Box((int)(x + Math.Cos(turn + out_ * 0.03) * out_), (int)(y + Math.Sin(turn + out_ * 0.03) * out_), 2, 2, new Color(80, 255, 96) * clarity);
            }
            batch.End();
        }

        void Disc(double radius, Color ink) => batch.Draw(sheet.Texture, new Rectangle((int)(x - radius * U), (int)(y - radius * U), (int)(2 * radius * U), (int)(2 * radius * U)), Sheet.Disc, ink);

        void DrawBolt(int mark, double from, bool isWarning, float share)
        {
            var middle = (int)((_now!.X + Land.Between(_now.X, mark + 0.5)) * U) - view.Corner.X;
            var end = Heart.EndOf(columnAt, (int)Math.Floor(_now.X + Land.Between(_now.X, mark + 0.5)), from) * U - view.Corner.Y;
            // It comes from over the top of the picture, or from as far over whatever it hits as would be there.
            var top = Math.Min(0, end - 260);
            var place = new Rectangle(middle - BoltWide / 2, top, BoltWide, end - top);
            if (place.Height <= 0 || place.Right < 0 || place.Left > view.Size.X) return;
            if (HasShaders)
            {
                _bolt!["Bolt"] = new Vector4(place.Width, place.Height, (float)(time % 4096), Land.Around(mark) % 97);
                _bolt["Stage"] = new Vector4(isWarning ? 0 : 1, share, 0, 0);
                Draw(_bolt, _blank, place, Color.White * clarity, view.Lens);
                return;
            }
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, transformMatrix: view.Lens);
            if (isWarning) Box(middle - 8, end - 3, 16, 3, new Color(150, 60, 255) * (0.4f + 0.6f * share));
            else Box(middle - 2, top, 4, end - top, new Color(140, 255, 150) * (1 - share));
            batch.End();
        }
    }

    public void Dispose()
    {
        _blight?.Dispose();
        _sky?.Dispose();
        _heart?.Dispose();
        _bolt?.Dispose();
        _blank.Dispose();
        _map?.Dispose();
    }

    /// <summary>Notes when anything about the heart last changed. Nobody says so; it is seen.</summary>
    private void Follow(Heart? heart, double time)
    {
        var before = _now;
        _now = heart;
        if (heart is null) return;
        if (before?.Mood != heart.Mood) _moodAt = time;
        if (before is not null && heart.Health < before.Health) _hurtAt = time;
        if (heart.Mood == Mood.Striking && before?.Mood != Mood.Striking) (_struck, _struckAt, _struckFrom) = (heart.Marks, time, heart.Row);
    }

    /// <summary>What falls on a square of the light the heart gives off, and of its lightning for as long as that lasts.</summary>
    private float LightAt(double x, double row, float clarity, double time)
    {
        if (_now is not { } heart) return 0;
        var (dx, dy) = (x - heart.X, row - heart.Row);
        var light = 1 - (float)Math.Clamp((Math.Sqrt(dx * dx + dy * dy) - Full) / (Dim - Full), 0, 1);
        light *= light;
        if (time - _struckAt < Lingers)
            foreach (var mark in _struck) light = Math.Max(light, (float)((1 - Math.Abs(Land.Between(mark + 0.5, x)) / 9) * (1 - (time - _struckAt) / Lingers)));
        return light * clarity;
    }

    private void Set(Shader shader, View view, double time)
    {
        shader["Size"] = new Vector4(view.Size.X, view.Size.Y, view.From.X, view.From.Y);
        shader["Grid"] = new Vector4(view.From.X - _at.X * U, view.From.Y - _at.Y * U, _at.Width * U, _at.Height * U);
        shader["When"] = new Vector4((float)(time % 4096), 0, 0, 0);
    }

    private void Draw(Shader shader, Texture2D what, Rectangle where, Color ink, Matrix lens)
    {
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, effect: shader, transformMatrix: lens);
        batch.Draw(what, where, ink);
        batch.End();
    }

    /// <summary>Corrupted ground, without shaders.</summary>
    private void DrawPlainGround(View view, Func<int, Column> columnAt, double time)
    {
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, transformMatrix: view.Lens);
        for (var cx = 0; cx < _at.Width; cx++)
        {
            if (_share[cx] <= 0) continue;
            var (x, column) = (_at.X + cx, columnAt(_at.X + cx));
            for (var row = _at.Top; row < _at.Bottom; row++)
            {
                var gone = _black[(row - _at.Top) * _at.Width + cx];
                if (gone <= 0 || !column[row].IsSolid() || !column.IsNatural(row)) continue;
                var (px, py, roll) = (x * U - view.Corner.X, row * U - view.Corner.Y, Noise.Hash(21, Land.Around(x), row));
                Box(px, py, U, U, new Color(12, 2, 20) * (0.86f * gone));
                if ((roll + (ulong)(time * 3)) % 9 == 0) Box(px + (int)(roll % 6), py, 1, U, new Color(80, 255, 96) * gone);
            }
        }
        batch.End();
    }

    private void Box(int x, int y, int w, int h, Color ink) => batch.Draw(sheet.Texture, new Rectangle(x, y, w, h), Sheet.White, ink);

    private static Texture2D Blank(GraphicsDevice device)
    {
        var blank = new Texture2D(device, 1, 1);
        blank.SetData([Color.White]);
        return blank;
    }
}
