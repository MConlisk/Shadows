using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Game.Look;

/// <summary>
/// Everything the darkness looks like: the corruption over the land, the sky above it, its heart, and the lightning it
/// throws. Nearly all of it is done by shaders. On a computer that can't run them it is drawn plainly, so that whatever can
/// hurt anyone can always be seen.
/// </summary>
internal sealed class Blacklight(GraphicsDevice device, SpriteBatch batch, Sheet sheet) : IDisposable
{
    private const int U = Sheet.Unit;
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

    private float[] _gone = [], _glow = [];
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

    /// <summary>Works out how far gone each column in view is, and how much black light falls on each square.</summary>
    /// <param name="clarity">How plainly the heart can be seen from the dimension they are in.</param>
    /// <param name="living">Where everyone is who can be seen, beasts too.</param>
    public void Look(Journey journey, Blight blight, Heart? heart, float clarity, Rectangle at, double time, IReadOnlyList<double> living)
    {
        Follow(heart, time);
        _at = at;
        var spread = (int)Edge / 4;
        var raw = new float[at.Width + 2 * spread];
        var isAny = false;
        for (var n = 0; n < raw.Length; n++)
        {
            var x = at.X - spread + n;
            var id = journey.Curtain.At(x);
            if (!blight.IsOn(id, x)) continue;
            isAny = true;
            // In clicks, of which there are so many to half way round the world.
            raw[n] = blight.HasTown ? 1 : Math.Clamp((float)(blight.DepthAt(id, x) * (Land.Width / 2.0 / Blight.Lap)) / Edge, 0.12f, 1);
        }
        IsNear = isAny || (_now is not null && clarity > 0);
        if (!IsNear) return;
        if (_gone.Length != at.Width) _gone = new float[at.Width];
        for (var n = 0; n < _gone.Length; n++) _gone[n] = raw.AsSpan(n, 2 * spread + 1).ToArray().Average();

        if (_glow.Length != at.Width * at.Height) (_glow, _texels) = (new float[at.Width * at.Height], new Color[at.Width * at.Height]);
        var lamps = Lamps(journey, at);
        for (var cx = 0; cx < at.Width; cx++)
        {
            var column = journey.ColumnAt(at.X + cx);
            var beside = lamps.Where(l => Math.Abs(l.X - at.X - cx) <= Journey.LampReach).ToArray();
            var over = Rises;
            var room = (float)Math.Clamp((living.Select(x => Math.Abs(x - (at.X + cx + 0.5))).DefaultIfEmpty(double.MaxValue).Min() - Clear) / Clears, 0, 1);
            for (var cy = at.Height - 1; cy >= 0; cy--)
            {
                var (row, n) = (at.Y + cy, cy * at.Width + cx);
                var isSolid = column[row].IsSolid();
                over = isSolid ? 0 : over + 1;
                _glow[n] = LightAt(at.X + cx + 0.5, row + 0.5, clarity, time);
                // What somebody built is not eaten through as the ground is.
                var ground = !isSolid ? 0 : column.IsNatural(row) ? 1 : 0.3f;
                // The top row is just out of view, and is where the sky looks. No lamp shines on that.
                var kept = cy == 0 ? 0 : Kept(beside, at.X + cx, row);
                _texels[n] = new Color(_gone[cx] * (1 - kept), ground, _glow[n], isSolid ? 1 : room * Math.Max(0, 1 - (over - 1) / (float)Rises));
            }
        }
        if (_map is null || _map.Width != at.Width || _map.Height != at.Height)
        {
            _map?.Dispose();
            _map = new Texture2D(device, at.Width, at.Height);
        }
        _map.SetData(_texels);
    }

    /// <summary>Every lamp that is lit and shines on some of what is in view.</summary>
    private static List<Spot> Lamps(Journey journey, Rectangle at)
    {
        List<Spot> lamps = [];
        for (var x = at.X - Journey.LampReach; x < at.Right + Journey.LampReach; x++)
        {
            var column = journey.ColumnAt(x);
            for (var row = Math.Max(0, at.Y - Journey.LampReach); row < Math.Min(Column.Height, at.Bottom + Journey.LampReach); row++)
                if (column[row] == Tile.Lamp && journey.IsLit(new Spot(x, row))) lamps.Add(new Spot(x, row));
        }
        return lamps;
    }

    /// <summary>How far lamps keep the corruption off a square, 0 to 1. It is as far as they keep whoever stands there from harm, so that it can be seen.</summary>
    private static float Kept(Spot[] lamps, int x, int row)
    {
        var least = float.MaxValue;
        foreach (var lamp in lamps) least = Math.Min(least, (lamp.X - x) * (lamp.X - x) + (lamp.Row - row) * (lamp.Row - row));
        return Math.Clamp((Journey.LampReach + 0.5f - MathF.Sqrt(least)) / 1.5f, 0, 1);
    }

    /// <summary>How far gone a column in view is, 0 to 1.</summary>
    public float GoneAt(int x) => IsNear ? _gone[x - _at.X] : 0;

    /// <summary>Whatever black light falls on can be made out, however dark the night.</summary>
    public void Reveal(Lighting lighting)
    {
        if (!IsNear) return;
        for (var cx = 0; cx < _at.Width; cx++)
            for (var cy = 0; cy < _at.Height; cy++)
                if (Math.Max(_gone[cx], _glow[cy * _at.Width + cx]) is > 0.05f and var light) lighting.Brighten(_at.X + cx, _at.Y + cy, light);
    }

    /// <summary>The sky of land that is corrupted, over the sky there would be.</summary>
    public void DrawSky(View view, double time)
    {
        if (_gone.All(g => g <= 0)) return;
        Set(_sky!, view, time);
        _sky!.Show("Map", _map!);
        device.SamplerStates[1] = SamplerState.LinearClamp;
        Draw(_sky!, _blank, new Rectangle(0, 0, view.Size.X, view.Size.Y), Color.White);
    }

    /// <summary>The land, lit.</summary>
    public void DrawLand(Texture2D land, Texture2D light, View view, double time)
    {
        Set(_blight!, view, time);
        _blight!.Show("Light", light);
        _blight.Show("Map", _map!);
        device.SamplerStates[1] = device.SamplerStates[2] = SamplerState.LinearClamp;
        Draw(_blight, land, new Rectangle(0, 0, view.Size.X, view.Size.Y), Color.White);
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
            Draw(_heart, _blank, new Rectangle((int)x - HeartSize / 2, (int)y - HeartSize / 2, HeartSize, HeartSize), Color.White * clarity);
        }
        else
        {
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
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
                Draw(_bolt, _blank, place, Color.White * clarity);
                return;
            }
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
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
        shader["Size"] = new Vector4(view.Size.X, view.Size.Y, view.Corner.X, view.Corner.Y);
        shader["Grid"] = new Vector4(view.Corner.X - _at.X * U, view.Corner.Y - _at.Y * U, _at.Width * U, _at.Height * U);
        shader["When"] = new Vector4((float)(time % 4096), 0, 0, 0);
    }

    private void Draw(Shader shader, Texture2D what, Rectangle where, Color ink)
    {
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, effect: shader);
        batch.Draw(what, where, ink);
        batch.End();
    }

    /// <summary>Corrupted ground, without shaders.</summary>
    private void DrawPlainGround(View view, Func<int, Column> columnAt, double time)
    {
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        for (var cx = 0; cx < _at.Width; cx++)
        {
            if (_gone[cx] <= 0) continue;
            var (x, column) = (_at.X + cx, columnAt(_at.X + cx));
            for (var row = _at.Top; row < _at.Bottom; row++)
            {
                if (!column[row].IsSolid() || !column.IsNatural(row)) continue;
                var (px, py, roll) = (x * U - view.Corner.X, row * U - view.Corner.Y, Noise.Hash(21, Land.Around(x), row));
                Box(px, py, U, U, new Color(12, 2, 20) * (0.86f * _gone[cx]));
                if ((roll + (ulong)(time * 3)) % 9 == 0) Box(px + (int)(roll % 6), py, 1, U, new Color(80, 255, 96) * _gone[cx]);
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
