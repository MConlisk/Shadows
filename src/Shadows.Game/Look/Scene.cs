using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Game.Look;

/// <summary>What there is to draw this moment.</summary>
/// <param name="Swing">The way your blade is going, and how far through its swing it is.</param>
/// <param name="Ready">Villagers you have something finished for.</param>
/// <param name="Beside">The villager near enough to talk to.</param>
/// <param name="Vendor">Or the vendor, by the number of their visit.</param>
/// <param name="WouldBe">All the land there would be if the claim stone in hand were set down where you are pointing.</param>
/// <param name="Joins">What is in hand would be part of something that moves, if it were put where you are pointing.</param>
/// <param name="IsPicture">Nobody is playing, so there is nobody who couldn't see all of it.</param>
/// <param name="IsEmpty">Nor is anybody there to be drawn.</param>
/// <param name="Seen">What whoever is playing remembers of the land.</param>
/// <param name="Heart">The heart of the darkness, if it is near.</param>
/// <param name="HasNames">Whether anybody's name is to be over their head.</param>
/// <param name="HasKeys">Whether a key that would do something is to be shown over whatever it would do it with.</param>
/// <param name="Flights">Whatever is in the air.</param>
/// <param name="Snares">Traps that are at anything.</param>
internal readonly record struct Sights(Journey Journey, ClaimBook Claims, Lands Lands, IReadOnlyList<(Sighting Who, float Clarity)> Others,
    Spot? Aim, (float Way, float Share)? Swing, IReadOnlyCollection<Trade> Ready, Trade? Beside, bool Hurt, double Time, Stronghold? WouldBe = null, bool Joins = false, bool IsPicture = false, Recollection? Seen = null, Heart? Heart = null, bool IsEmpty = false, int? Vendor = null, bool HasNames = true, bool HasKeys = true,
    IReadOnlyList<Flight>? Flights = null, IReadOnlyList<Snare>? Snares = null);

/// <summary>
/// Draws the land, as far as your character can see it. Every column wears the colours of its own dimension and of its own
/// kind of country, so shadow is visible as you cross it.
/// </summary>
internal sealed class Scene : IDisposable
{
    /// <summary>Columns over which the sky eases from one dimension's to the next.</summary>
    private const int Blend = 7;
    /// <summary>Columns past either side of the picture that light can come in from.</summary>
    private const int Aside = 14;
    /// <summary>Squares from the ground to the top of a border.</summary>
    private const int High = 9;
    private const int U = Sheet.Unit;
    private static readonly Color Hurt = new(255, 130, 120), Unseen = new(9, 9, 15);
    private static readonly Color Indoors = new(96, 88, 92), PutUp = new(116, 104, 104);

    private static readonly BlendState Multiply = new()
    {
        ColorSourceBlend = Microsoft.Xna.Framework.Graphics.Blend.DestinationColor, ColorDestinationBlend = Microsoft.Xna.Framework.Graphics.Blend.Zero,
        AlphaSourceBlend = Microsoft.Xna.Framework.Graphics.Blend.Zero, AlphaDestinationBlend = Microsoft.Xna.Framework.Graphics.Blend.One,
    };

    private readonly GraphicsDevice _device;
    private readonly SpriteBatch _batch;
    private readonly Sheet _sheet;
    private readonly Pen _pen;
    private readonly People _people;
    private readonly Lighting _lighting;
    private readonly Vision _vision;
    private readonly Fog _fog;
    private readonly Blocks _blocks;
    private readonly Works _works;
    private readonly Blacklight _black;
    private readonly Perils _perils;
    private readonly Menagerie _menagerie;
    private readonly Dictionary<(DimensionId Id, Biome Biome), Palette> _palettes = [];
    /// <summary>The colours of every column in view and some way past it, from one column on.</summary>
    private Palette[] _colours = [];
    private int _coloursFrom;
    private readonly Dictionary<int, (float Health, double At)> _hurt = [];
    private readonly List<(int X, int Row, Tile Tile)> _benches = [];
    private RenderTarget2D? _land;

    public Scene(GraphicsDevice device, SpriteBatch batch, Sheet sheet, Pen pen, People people)
    {
        (_device, _batch, _sheet, _pen, _people) = (device, batch, sheet, pen, people);
        (_lighting, _vision, _blocks) = (new Lighting(device), new Vision(device), new Blocks(batch, sheet));
        _works = new Works(batch, sheet, _blocks, _vision);
        _fog = new Fog(device, batch, sheet, _blocks, _vision, _lighting);
        _black = new Blacklight(device, batch, sheet);
        _perils = new Perils(batch, sheet, _vision);
        _menagerie = new Menagerie(device);
    }

    public void Draw(RenderTarget2D to, View view, in Sights sights)
    {
        var (journey, time, moment) = (sights.Journey, sights.Time, sights);
        // Whoever is out of sight isn't drawn at all, nor anything that would show where they are.
        List<(Sighting Who, float Clarity)> others = [];
        var (left, top) = (View.FloorTile(view.Corner.X) - 1, View.FloorTile(view.Corner.Y) - 1);
        var (wide, tall) = (view.Size.X / U + 3, view.Size.Y / U + 3);
        if (_land is null || _land.Bounds.Size != view.Size)
        {
            _land?.Dispose();
            _land = new RenderTarget2D(_device, view.Size.X, view.Size.Y);
        }
        if (_palettes.Count > 1200) _palettes.Clear();
        (_coloursFrom, _colours) = (left - Aside, [.. Enumerable.Range(left - Aside, wide + 2 * Aside).Select(x => PaletteOf(journey.ColumnAt(x)))]);
        var soft = Enumerable.Range(left, wide).Select(x => SoftPalette(journey, x)).ToArray();
        var body = journey.Body;

        var carried = _works.Find(journey, sights.Lands, left, wide);
        Spot[] shades = [.. from c in carried where !c.IsResting && c.Machine.RunsOnTrack && c.Tile.IsDark() select c.Square];
        // Not as black as a cave with no light in it, so that what is dark and what is out of sight can be told apart.
        var here = PaletteAt(body.Column);
        _vision.Look(journey, new Rectangle(left, top, wide, tall), IsStoodIn, shades, from c in carried where c.Machine.Spins select c.Square, Color.Lerp(Unseen, here.SkyTop, 0.07f), time, sights.IsPicture);
        _perils.Find(journey, sights.Snares);
        _lighting.Shine(journey, left, top, wide, tall, PaletteAt,
            [
                (body.Column, (int)Math.Floor(body.Feet - 1.4), Lighting.LanternAt(1.9f)),
                .. from o in sights.Others where o.Who.Kind == BeastKind.Lampmoth select ((int)Math.Floor(o.Who.X), (int)Math.Floor(o.Who.Feet - 1), Lighting.LanternAt(0.9f * o.Clarity)),
                .. from o in sights.Others where o.Who.Kind?.IsBandit() == true select ((int)Math.Floor(o.Who.X), (int)Math.Floor(o.Who.Feet - 1.4), (o.Who.IsCorrupted ? new(0.5f, 0.26f, 0.78f) : Lighting.LanternAt(0.8f)) * o.Clarity),
                .. from o in sights.Others where o.Who.Kind == BeastKind.Ghast select ((int)Math.Floor(o.Who.X), (int)Math.Floor(o.Who.Feet - 1.5), Perils.Cold * (0.7f * o.Clarity)),
                .. from o in sights.Others where o.Who.Kind?.IsSmall() == true && o.Who.IsCorrupted select ((int)Math.Floor(o.Who.X), (int)Math.Floor(o.Who.Feet - 0.4), new System.Numerics.Vector3(0.3f, 0.14f, 0.46f) * o.Clarity),
                .. _perils.Lights,
                .. _perils.LightsOf(journey, sights.Flights ?? []),
                .. from o in sights.Others where o.Who.IsPerson() select ((int)Math.Floor(o.Who.X), (int)Math.Floor(o.Who.Feet - 1.4), Lighting.LanternAt(1.5f * o.Clarity)),
                .. from c in carried where !c.IsResting && Lighting.GlowOf(c.Tile) is not null select (c.Square.X, c.Square.Row, Lighting.GlowOf(c.Tile)!.Value),
            ],
            shades);
        foreach (var (who, clarity) in sights.Others)
            if (_vision.Of(who.X, who.Feet, TallOf(who)) is > 0 and var share) others.Add((who, clarity * share));
        var villagers = Sight.Between(journey.Here, Town.Dimension) is > 0 and var near
            ? sights.Lands.Town.Villagers.Select(v => (Who: v, X: body.X + Land.Between(body.X, v.X + 0.5), Clarity: near)).Where(v => Math.Abs(v.X - body.X) < Curtain.Reach && _vision.Of(v.X, v.Who.Row, Build.Person.Height) > 0).ToArray() : [];
        // Into whatever dimension it can be seen from, it shows as anybody there would.
        var lands = sights.Lands;
        var dread = sights.Heart is null ? 0 : Sight.Between(journey.Here, DimensionId.Bottom);
        _black.Look(journey, sights.Lands.Blight, sights.Heart, dread, new Rectangle(left, top, wide, tall), time,
            [body.X, .. from o in others select o.Who.X, .. from v in villagers select v.X], x => HasSiteGone(journey, lands, x));
        _black.Reveal(_lighting);
        if (sights.Seen is { } seen)
        {
            _fog.Remember(seen, journey, new Rectangle(left, top, wide, tall), carried);
            _fog.Paint(seen, journey, new Rectangle(left, top, wide, tall), PaletteAt, _black.GoneAt, _black.SkyGoneAt);
        }

        _device.SetRenderTarget(_land);
        _device.Clear(Color.Transparent);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        _benches.Clear();
        for (var x = left; x < left + wide; x++) DrawColumn(sights, view, x, top, tall);
        // Wider than its square, so the squares either side have to be there first.
        foreach (var (x, row, bench) in _benches) _blocks.Draw(bench, 0, 0, default, MiddleOf(view, x, row), new Pose());
        _works.DrawParts(journey, view, left, top, wide, tall, time);
        _works.DrawMachines(journey, view, PaletteAt, IsStoodIn);
        _perils.DrawTraps(view, time);
        foreach (var (who, x, clarity) in villagers)
            DrawPerson(view, x, who.Row, body.X < x ? -1 : 1, 0, LooksOf(who.Trade), clarity);
        foreach (var (who, clarity) in others) DrawOther(who, clarity, view, time);
        var looks = journey.Character.Looks;
        if (!sights.IsEmpty) DrawPerson(view, body.X, body.Feet, body.Facing, journey.Fallen > 0 ? -1 : FrameOf(body), looks, 1, Outfit.Of(journey), sights.Swing is not null, sights.Hurt);
        if (sights.Swing is { } swing) DrawSwing(view, body.X, body.Waist, swing.Way, swing.Share, 1, journey.Held, looks);
        _perils.DrawFlights(journey, sights.Flights ?? [], view);
        if (journey.Digging is { } dig) Put(view, Sheet.Cracks(dig.Share), dig.Spot.X, dig.Spot.Row, Color.White);
        _batch.End();

        if (!_black.LightsLand)
        {
            _batch.Begin(SpriteSortMode.Deferred, Multiply, SamplerState.LinearClamp);
            _batch.Draw(_lighting.Picture, new Rectangle(left * U - view.Corner.X, top * U - view.Corner.Y, wide * U, tall * U), Color.White);
            _batch.End();
        }

        _device.SetRenderTarget(to);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        DrawSky(view, soft, left, time);
        if (!_black.LightsLand) _batch.Draw(_land, Vector2.Zero, Color.White);
        _batch.End();
        if (_black.LightsLand)
        {
            _black.DrawSky(view, time);
            _black.DrawLand(_land, _lighting.Picture, view, time);
        }

        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        for (var n = 0; n < wide; n++)
        {
            var p = soft[n];
            // Mist pools on the ground and thins with height. None of it gets below.
            var ground = journey.ColumnAt(left + n).Surface * U - view.Corner.Y;
            if (p.HazeDepth > 0) _batch.Draw(_sheet.Texture, new Rectangle((left + n) * U - view.Corner.X, ground - 260, U, 260), Sheet.Fade, p.Haze * (p.HazeDepth * 0.7f));
        }
        _batch.End();
        _black.DrawHeart(view, journey.ColumnAt, dread, time);

        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);
        _batch.Draw(_vision.Picture, new Rectangle(left * U - view.Corner.X, top * U - view.Corner.Y, wide * U, tall * U), Color.White);
        if (sights.Seen is not null) _batch.Draw(_fog.Picture, new Rectangle(left * U - view.Corner.X, top * U - view.Corner.Y, wide * U, tall * U), Fog.Ink);
        _batch.End();

        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        _works.DrawGlow(journey, view, left, top, wide, tall, time);
        _perils.DrawFire(view, time);
        _perils.DrawColdFire(journey, sights.Flights ?? [], view, time);
        for (var x = left; x < left + wide; x++) DrawBorder(sights, view, x);
        var (heaps, canPickUp) = (new List<Sighting>(), false);
        var keys = new List<(string Key, int Middle, int Y)>();
        foreach (var (who, clarity) in others)
        {
            if (who.IsBundle)
            {
                // Something worth finding should be found.
                DrawAura(who, 0.99f * clarity, view, time);
                if (Math.Abs(who.X - body.X) >= 8) continue;
                // One name above another where two people's things lie together.
                var (mid, over) = ((int)(who.X * U) - view.Corner.X, (int)(who.Feet * U) - view.Corner.Y - 22 - 9 * heaps.Count(h => Math.Abs(h.X - who.X) < 9 && Math.Abs(h.Feet - who.Feet) < 2));
                heaps.Add(who);
                if (sights.HasNames) _pen.Centred($"{who.Name}'s things", mid, over, Pen.Lit * clarity, Pen.Small);
                canPickUp |= journey.Fallen <= 0 && journey.IsBeside(who.Dimension, who.X, who.Feet);
                continue;
            }
            if (who.Kind is null) DrawAura(who, clarity, view, time);
            else DrawEye(who, clarity, view, time);
            DrawLabel(who, clarity, view, who.IsPerson() && journey.Team.Contains(who.Name), sights.HasNames);
            if (sights.HasKeys && who.Vendor is not null && who.Id == sights.Vendor) Hang("V", (int)(who.X * U) - view.Corner.X, (int)(who.Feet * U) - view.Corner.Y - Figure.Tall - (sights.HasNames ? 34 : 18));
        }
        if (canPickUp && sights.HasKeys) Hang("Z", (int)(body.X * U) - view.Corner.X, (int)(body.Feet * U) - view.Corner.Y - Figure.Tall - 18 - 9 * heaps.Count(h => Math.Abs(h.Feet - body.Feet) < 2.5));
        foreach (var (who, x, clarity) in villagers)
        {
            var (px, py) = ((int)(x * U) - view.Corner.X, who.Row * U - view.Corner.Y - Figure.Tall);
            if (sights.HasNames) _pen.Centred(who.Name, px, py - 11, Pen.Lit * clarity, Pen.Small);
            if (!sights.HasKeys) continue;
            if (sights.Beside == who.Trade) Hang("V", px, py - 26);
            else if (sights.Ready.Contains(who.Trade)) _pen.Centred("!", px, py - 28 + (int)(Math.Sin(time * 4) * 2), Pen.Good * clarity);
        }
        foreach (var (key, middle, y) in keys) DrawKey(key, middle, y);
        if (journey.IsWiring) _works.DrawWires(journey, sights.Lands, view, left, top, wide, tall, time);
        if (sights.Aim is { } spot) DrawAim(view, spot, sights);
        _batch.End();

        bool IsStoodIn(Spot door) => IsAjar(moment, door);

        // One key above another where two things can be done in the same place.
        void Hang(string key, int middle, int y)
        {
            while (keys.Any(k => Math.Abs(k.Middle - middle) < 13 && Math.Abs(k.Y - y) < 14)) y -= 14;
            keys.Add((key, middle, y));
        }
    }

    /// <summary>A key that does something with whatever it hangs over.</summary>
    private void DrawKey(string key, int middle, int y)
    {
        _pen.Box(middle - 6, y, 12, 13, Pen.Lit);
        _pen.Box(middle - 5, y + 1, 10, 11, Pen.Panel);
        _pen.Centred(key, middle + 1, y + 1, Pen.Lit, Pen.Small);
    }

    /// <summary>The colours at one column, among those last drawn or a little way past them.</summary>
    public Palette PaletteAt(int x) => _colours[Math.Clamp(x - _coloursFrom, 0, _colours.Length - 1)];

    /// <summary>Where two kinds of country meet, the colours of one run into those of the other.</summary>
    private Palette PaletteOf(Column column)
    {
        var ground = column.Ground;
        var own = Of(ground.Biome);
        return ground.Share <= 0 ? own : Palette.Mix(own, Of(ground.Beside), ground.Share);

        Palette Of(Biome biome)
        {
            if (!_palettes.TryGetValue((column.Dimension, biome), out var p)) _palettes[(column.Dimension, biome)] = p = Palette.Of(column.Dimension, biome);
            return p;
        }
    }

    public void Dispose()
    {
        _lighting.Dispose();
        _vision.Dispose();
        _fog.Dispose();
        _black.Dispose();
        _menagerie.Dispose();
        _land?.Dispose();
    }

    private Palette SoftPalette(Journey journey, int x)
    {
        var here = journey.Curtain.At(x);
        var mixed = PaletteAt(x);
        // The far edge of the ease decides whether there is anything to do: most of the time there isn't.
        if (journey.Curtain.At(x - Blend) == here && journey.Curtain.At(x + Blend) == here) return mixed;
        var n = 1;
        for (var off = -Blend; off <= Blend; off++) if (off != 0) mixed = Palette.Mix(mixed, PaletteAt(x + off), 1f / ++n);
        return mixed;
    }

    private void DrawSky(View view, Palette[] soft, int left, double time)
    {
        var (w, h) = (view.Size.X, view.Size.Y);
        // The horizon stays with the ground and not the screen, so climbing shows more sky.
        var horizon = Math.Clamp(384 * U - view.Corner.Y, 0, h * 3);
        for (var n = 0; n < soft.Length; n++)
        {
            var x = (left + n) * U - view.Corner.X;
            _batch.Draw(_sheet.Texture, new Rectangle(x, 0, U, h), Sheet.White, soft[n].SkyTop);
            _batch.Draw(_sheet.Texture, new Rectangle(x, horizon - h, U, h), Sheet.Fade, soft[n].SkyLow);
            if (horizon < h) _batch.Draw(_sheet.Texture, new Rectangle(x, horizon, U, h - horizon), Sheet.White, soft[n].SkyLow);
        }
        Palette At(int x) => soft[Math.Clamp((x + view.Corner.X) / U - left, 0, soft.Length - 1)];

        for (var n = 0; n < 90; n++)
        {
            var (x, y) = ((int)(Noise.Unit(3, n, 0) * w), (int)(Noise.Unit(3, n, 1) * h * 0.7f));
            var glow = At(x).Stars * (0.45f + 0.4f * MathF.Sin((float)time * (0.6f + Noise.Unit(3, n, 2)) + n));
            if (glow > 0) _batch.Draw(_sheet.Texture, new Rectangle(x, y, 1, 1), Sheet.White, Color.White * glow);
        }
        var mid = At(w / 2);
        var sun = new Rectangle(w * 7 / 10, Math.Clamp(horizon - 190, 26, h), 24, 24);
        _batch.Draw(_sheet.Texture, sun, Sheet.Disc, Color.Lerp(new Color(255, 244, 214), new Color(226, 230, 246), mid.Stars) * (0.85f - 0.6f * mid.HazeDepth));

        Range(0.12f, 88, 74, 0.72f, 11);
        Range(0.26f, 50, 58, 0.45f, 12);

        void Range(float follow, int lift, int tall, float fade, ulong seed)
        {
            var shift = (int)MathF.Floor(view.Corner.X * follow);
            var foot = horizon - (int)((horizon - h * 0.62f) * (1 - follow) * 0.6f);
            for (var x = 0; x < w; x += 2)
            {
                var at = (x + shift) / 2 * 2;
                var peak = Noise.At(seed, at / 150f, 0.5f, 4096) * 0.7f + Noise.At(seed + 40, at / 47f, 0.5f, 4096) * 0.3f + Noise.At(seed + 80, at / 13f, 0.5f, 4096) * 0.08f;
                var y = foot - lift - (int)(peak * tall);
                var p = At(x);
                var ink = Color.Lerp(Color.Lerp(p.DeepRock, p.Grass, 0.4f), Color.Lerp(p.SkyLow, p.SkyTop, 0.5f), fade + (1 - fade) * p.HazeDepth * 0.7f);
                _batch.Draw(_sheet.Texture, new Rectangle(x, y, 2, Math.Max(0, h - y)), Sheet.White, new Color(ink.ToVector3() * p.Daylight.ToVector3()));
            }
        }
    }

    private void DrawColumn(in Sights sights, View view, int x, int top, int tall)
    {
        var (journey, time) = (sights.Journey, sights.Time);
        var column = journey.ColumnAt(x);
        var (before, after) = (journey.ColumnAt(x - 1), journey.ColumnAt(x + 1));
        var p = PaletteAt(x);
        var at = Land.Around(x);
        var paleStone = Color.Lerp(p.Rock, Color.White, 0.25f);
        for (var row = Math.Max(0, top); row < top + tall; row++)
        {
            var roll = Noise.Hash(9, at, row);
            var depth = row - column.Surface;
            var (how, more) = _vision.At(x, row);
            if (how == Showing.More) _blocks.Draw(more, roll, x, p, MiddleOf(view, x, row), new Pose(), isDeep: depth > 270);
            if (how == Showing.Blank) _batch.Draw(_sheet.Texture, new Rectangle(x * U - view.Corner.X, row * U - view.Corner.Y, U, U), Sheet.White, Unseen);
            if (how != Showing.Itself) continue;
            // What belongs to a machine is drawn with the rest of it, over whatever is behind.
            var tile = Beyond(column, row);
            if (!tile.IsSolid() && (column.IsIndoors(row) || column.FittingAt(row).HasWall)) DrawWall(view, before, column, after, x, row);
            else if (!tile.IsSolid() && depth >= 0 && tile != Tile.Water) Put(view, Sheet.Rock(roll), x, row, Blocks.Dim(depth < 14 ? p.Earth : p.DeepRock, 0.52f));
            switch (tile)
            {
                case Tile.Air:
                    if (column[row + 1] == Tile.Turf && column.FittingAt(row).IsNothing && !column.IsCarried(row))
                    {
                        var sway = (int)MathF.Round(MathF.Sin((float)time * 1.7f + x * 0.45f) * 0.6f);
                        _batch.Draw(_sheet.Texture, new Vector2(x * U - view.Corner.X + sway, row * U - view.Corner.Y), Sheet.Tuft(roll), p.Grass);
                    }
                    break;
                case Tile.Water:
                    var surface = column[row - 1] != Tile.Water;
                    var lap = surface ? 1 + (int)MathF.Round(MathF.Sin((float)time * 2 + x * 0.6f)) : 0;
                    _batch.Draw(_sheet.Texture, new Rectangle(x * U - view.Corner.X, row * U - view.Corner.Y + lap, U, U - lap), Sheet.White, p.Water * 0.72f);
                    if (surface) _batch.Draw(_sheet.Texture, new Rectangle(x * U - view.Corner.X, row * U - view.Corner.Y + lap, U, 1), Sheet.White, Color.Lerp(p.Water, Color.White, 0.6f));
                    break;
                case Tile.Trunk:
                    _blocks.DrawTrunk(column.TreeKind, roll, new Vector2(x * U - view.Corner.X, row * U - view.Corner.Y));
                    break;
                case Tile.ClaimStone:
                    Put(view, Sheet.ClaimStone, x, row, Color.White);
                    DrawTies(sights, view, x, row);
                    break;
                case Tile.Lamp: _blocks.Draw(tile, roll, x, p, MiddleOf(view, x, row), new Pose { IsOther = !journey.IsLit(new Spot(x, row)) }); break;
                case Tile.Door when IsAjar(sights, new Spot(x, row)):
                    Put(view, Sheet.Planks(x + row / 3), x, row, Indoors);
                    _blocks.Draw(tile, roll, x, p, MiddleOf(view, x, row), new Pose { IsOther = true });
                    continue;
                case Tile.Bedrock: Put(view, Sheet.Bedrock(roll), x, row, Color.White); break;
                default:
                    if (tile.IsBench()) _benches.Add((x, row, tile));
                    else _blocks.Draw(tile, roll, x, p, MiddleOf(view, x, row), new Pose(), isDeep: depth > 270);
                    break;
            }
            // The corruption has been here, and it hasn't been seen to since.
            if (column.IsWorn(row) && tile != Tile.Air)
            {
                _batch.Draw(_sheet.Texture, new Rectangle(x * U - view.Corner.X, row * U - view.Corner.Y, U, U), Sheet.White, new Color(12, 6, 18) * (0.2f + 0.16f * Noise.Unit(11, at, row)));
                if ((roll >> 9) % 3 > 0) Put(view, Sheet.Cracks((roll >> 5 & 3) / 4.0), x, row, Color.White * 0.62f);
            }
            if (!tile.IsSolid()) continue;
            // An edge wherever land meets open space: lit above, dark below and beside.
            var (px, py) = (x * U - view.Corner.X, row * U - view.Corner.Y);
            var dark = Color.Black * 0.34f;
            if (IsOpen(before, x - 1, row)) _batch.Draw(_sheet.Texture, new Rectangle(px, py, 1, U), Sheet.White, dark);
            if (IsOpen(after, x + 1, row)) _batch.Draw(_sheet.Texture, new Rectangle(px + U - 1, py, 1, U), Sheet.White, dark);
            if (IsOpen(column, x, row + 1)) _batch.Draw(_sheet.Texture, new Rectangle(px, py + U - 1, U, 1), Sheet.White, dark);
            if (tile != Tile.Turf && IsOpen(column, x, row - 1)) _batch.Draw(_sheet.Texture, new Rectangle(px, py, U, 1), Sheet.White, paleStone * 0.4f);
        }
        for (var row = column.Surface - 1; column[row] == Tile.Trunk; row--) if (column.HasCrownAt(row)) _blocks.DrawCrown(column.TreeKind, x, row, p, view.Corner);

        // Where there is an opening that can't be seen, nothing says so.
        bool IsOpen(Column beside, int x, int row) => !Beyond(beside, row).IsSolid() && _vision[x, row] > 0;
    }

    /// <summary>What is in a square apart from any machine that is resting there.</summary>
    private static Tile Beyond(Column column, int row) => column.IsCarried(row) ? Tile.Air : column[row];

    /// <summary>The boards behind an open square, with an edge wherever a wall that somebody put up comes to an end.</summary>
    private void DrawWall(View view, Column before, Column column, Column after, int x, int row)
    {
        var isPutUp = !column.IsIndoors(row);
        Put(view, Sheet.Planks(x + row / 3), x, row, BoardsOf(!isPutUp));
        if (!isPutUp) return;
        var (px, py, dark) = (x * U - view.Corner.X, row * U - view.Corner.Y, Color.Black * 0.4f);
        if (IsEnd(before, row)) _batch.Draw(_sheet.Texture, new Rectangle(px, py, 1, U), Sheet.White, dark);
        if (IsEnd(after, row)) _batch.Draw(_sheet.Texture, new Rectangle(px + U - 1, py, 1, U), Sheet.White, dark);
        if (IsEnd(column, row - 1)) _batch.Draw(_sheet.Texture, new Rectangle(px, py, U, 1), Sheet.White, dark);
        if (IsEnd(column, row + 1)) _batch.Draw(_sheet.Texture, new Rectangle(px, py + U - 1, U, 1), Sheet.White, dark);

        static bool IsEnd(Column column, int row) => !Beyond(column, row).IsSolid() && !column.IsIndoors(row) && !column.FittingAt(row).HasWall;
    }

    /// <summary>A door stands open while someone it opens for is in it.</summary>
    private static bool IsAjar(in Sights sights, Spot spot)
    {
        var (journey, id) = (sights.Journey, sights.Journey.Curtain.At(spot.X));
        if (IsIn(journey.Body.X, journey.Body.Feet) && sights.Claims.MayBuild(journey.Name, id, spot.X)) return true;
        // You aren't told who is in anybody else's team, but only someone a door opens for can be standing in it.
        foreach (var (who, _) in sights.Others)
            if (who.IsPerson() && who.Dimension == id && IsIn(who.X, who.Feet) && (sights.Claims.MayBuild(who.Name, id, spot.X) || Math.Abs(who.X - spot.X - 0.5) < 0.7)) return true;
        return false;

        bool IsIn(double x, double feet) => Math.Abs(x - spot.X - 0.5) < 1.9 && spot.Row < feet && spot.Row + 1 > feet - Build.Person.Height - 0.5;
    }

    /// <summary>Light between claim stones that touch, so that it can be seen which of them stand together.</summary>
    private void DrawTies(in Sights sights, View view, int x, int row)
    {
        var id = sights.Journey.Curtain.At(x);
        if (sights.Claims.At(id, x) is not { Claims.Count: > 1 } land || land.StoneAt(x, row) is null) return;
        var ink = (sights.Journey.IsTheirs(land) ? Pen.Lit : Pen.Bad) * (0.75f + 0.25f * MathF.Sin((float)sights.Time * 3));
        var (px, py) = (x * U + U / 2 - view.Corner.X, row * U + U / 2 - view.Corner.Y);
        // The other half of each tie is drawn from the other end of it.
        foreach (var (dx, dy) in Touching)
            if (land.StoneAt(x + dx, row + dy) is not null)
                for (var n = 0; n <= U / 2; n++) _batch.Draw(_sheet.Texture, new Rectangle(px + dx * n - 1, py + dy * n - 1, 2, 2), Sheet.White, ink);
    }

    /// <summary>Boards at the back of a room, which are darker under a roof than where somebody put them up by themselves.</summary>
    internal static Color BoardsOf(bool isIndoors) => isIndoors ? Indoors : PutUp;

    private static readonly (int X, int Y)[] Touching = [(-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (1, -1), (-1, 1), (1, 1)];

    /// <summary>
    /// A thread of light up from the ground wherever claimed land begins: gold for your own and your team's, white for the
    /// town's and red for anyone else's. Green is where it would be if you set your stone down now.
    /// </summary>
    private void DrawBorder(in Sights sights, View view, int x)
    {
        var (journey, id, time) = (sights.Journey, sights.Journey.Curtain.At(x), sights.Time);
        var land = sights.Claims.At(id, x) is { } held && IsEdge(held) ? held : sights.WouldBe is { } next && next.Dimension == id && IsEdge(next) ? next : null;
        if (land is null) return;
        var ink = land == sights.WouldBe ? Pen.Good : land.IsCommon ? new Color(214, 226, 255) : journey.IsTheirs(land) ? Pen.Lit : Pen.Bad;
        var (px, ground) = (x * U - view.Corner.X + (Land.Around(x - land.First) == 0 ? 0 : U - 1), journey.ColumnAt(x).Surface * U - view.Corner.Y);
        bool IsEdge(Stronghold land) => Land.Around(x - land.First) is var into && (into == 0 || into == land.Wide - 1);
        for (var n = 1; n <= High; n++) _batch.Draw(_sheet.Texture, new Rectangle(px, ground - n * U, 1, U), new Rectangle(Sheet.Fade.X, Sheet.Fade.Y + (High - n) * Sheet.Fade.Height / High, 1, Sheet.Fade.Height / High), ink * (0.7f * SeenAt(n * U - 1)));
        for (var n = 0; n < 4; n++)
        {
            var rise = (float)((time * 0.22 + n * 0.25) % 1);
            _batch.Draw(_sheet.Texture, new Rectangle(px - 1 + n % 3, ground - (int)(rise * 80), 1, 2), Sheet.White, ink * (0.9f * (1 - rise) * SeenAt((int)(rise * 80))));
        }

        float SeenAt(int up) => _vision[x, journey.ColumnAt(x).Surface - 1 - up / U];
    }

    private void DrawOther(Sighting who, float clarity, View view, double time)
    {
        if (who.IsBundle)
        {
            _batch.Draw(_sheet.Texture, new Vector2((int)(who.X * U) - Sheet.Bundle.Width / 2 - view.Corner.X, (int)Math.Round(who.Feet * U) - Sheet.Bundle.Height - view.Corner.Y), Sheet.Bundle, Color.White * clarity);
            return;
        }
        if (who.Vendor is { } trade)
        {
            DrawVendor(who, trade, clarity, view, time);
            return;
        }
        var id = who.Kind is null ? -who.Id : who.Id;
        if (_hurt.Count > 500) _hurt.Clear();
        var before = _hurt.GetValueOrDefault(id, (who.Health, -1));
        if (who.Health < before.Item1) before.Item2 = time;
        _hurt[id] = (who.Health, before.Item2);
        var stung = time - before.Item2 < 0.14;

        if (who.Kind is not { } kind || kind.IsBandit())
        {
            var (looks, outfit) = who.Kind is null ? (who.Looks, who.Outfit) : (Rogues.LooksOf(who), Rogues.OutfitOf(who));
            DrawPerson(view, who.X, who.Feet, who.Facing, who.Health <= 0 ? -1 : StepOf(who, time), looks, clarity, outfit, who.Swing < 1, stung, who.IsCorrupted);
            if (who.Kind == BeastKind.BanditArcher) _people.DrawBow(looks, CornerOf(who, view), who.Facing, who.Swing, clarity, who.IsCorrupted);
            else if (who.Swing < 1) DrawSwing(view, who.X, who.Feet - 1.4, who.Facing < 0 ? MathF.PI : 0, who.Swing, clarity, outfit.Held, looks, who.IsCorrupted ? Rogues.BlackBlade : null);
            return;
        }
        if (Menagerie.Has(kind))
        {
            var isArmed = kind == BeastKind.Skeleton;
            if (isArmed && who.Swing >= 1) _people.DrawShouldered(OldSword, CornerOf(who, view), who.Facing, clarity, 1, Rust);
            // Ghasts can be seen through, if not very well.
            _menagerie.Draw(_batch, who, Menagerie.FrameOf(who, Moving(id, who.X, time), time), GroundOf(who, view), (stung ? Hurt : Color.White) * (kind == BeastKind.Ghast ? 0.86f * clarity : clarity));
            if (isArmed && who.Swing < 1) DrawSwing(view, who.X, who.Feet - 1.4, who.Facing < 0 ? MathF.PI : 0, who.Swing, clarity, OldSword, default, Rust);
            return;
        }
        var frame = kind == BeastKind.Lampmoth ? (int)(time * 9) & 1 : !who.Grounded ? 1 : (int)Math.Floor(who.X * 0.9) & 1;
        var from = Sheet.Beast(kind, frame);
        var where = new Vector2((int)Math.Floor(who.X * U) - from.Width / 2 - view.Corner.X, (int)Math.Round(who.Feet * U) - from.Height - view.Corner.Y);
        _batch.Draw(_sheet.Texture, where, from, (stung ? Hurt : Color.White) * clarity, 0, Vector2.Zero, 1, who.Facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
    }

    /// <summary>What a skeleton still has hold of.</summary>
    private static readonly Item OldSword = new(Gear.Sword, Grade.Iron);
    private static readonly Color Rust = new(150, 104, 82);

    private int StepOf(Sighting who, double time) => !who.Grounded ? 5 : Moving(who.Kind is null ? -who.Id : who.Id, who.X, time) ? 1 + (int)((who.X * 0.9 % 4 + 4) % 4) : 0;

    /// <summary>The middle of somebody's feet.</summary>
    private static Vector2 GroundOf(Sighting who, View view) => new((int)Math.Floor(who.X * U) - view.Corner.X, (int)Math.Round(who.Feet * U) - view.Corner.Y);

    /// <summary>The top left of the picture of a person.</summary>
    private static Vector2 CornerOf(Sighting who, View view) => GroundOf(who, view) - new Vector2(Figure.Wide / 2, Figure.Tall);

    /// <summary>Whether a column is part of a ruin that the corruption has, or of a hold. All of that is black, whichever pieces of the land are.</summary>
    private static bool HasSiteGone(Journey journey, Lands lands, int x) => lands.Sites.At(journey.Curtain.At(x), x) is { } site && lands.HasGone(site);

    /// <summary>Somebody with more on their back than anyone should have, all of it for sale. What it is can be told from its colour.</summary>
    private void DrawVendor(Sighting who, VendorKind trade, float clarity, View view, double time)
    {
        var (middle, ground) = ((int)Math.Floor(who.X * U) - view.Corner.X, (int)Math.Round(who.Feet * U) - view.Corner.Y);
        var back = -who.Facing;
        var cloth = VendorColour(trade);
        // They shift from foot to foot, a little out of time with one another.
        var bob = (int)Math.Round(Math.Sin(time * 1.6 + who.Id) * 0.6);
        Box(4, -19 + bob, 7, 11, Blocks.Dim(cloth, 0.72f));
        Box(4, -21 + bob, 7, 3, cloth);
        Box(5, -23 + bob, 5, 2, new Color(214, 196, 160));
        Box(5, -14 + bob, 5, 1, Blocks.Dim(cloth, 0.45f));
        Box(9, -9 + bob, 1, 4, new Color(150, 106, 64));
        DrawPerson(view, who.X, who.Feet, who.Facing, 0, who.Looks, clarity);

        void Box(int from, int up, int wide, int tall, Color ink) => _batch.Draw(_sheet.Texture, new Rectangle(back < 0 ? middle - from - wide : middle + from, ground + up, wide, tall), Sheet.White, ink * clarity);
    }

    public static Color VendorColour(VendorKind trade) => trade switch
    {
        VendorKind.Cryptographer => new Color(126, 92, 196),
        VendorKind.Prospector => new Color(196, 142, 62),
        VendorKind.Trapper => new Color(142, 92, 62),
        VendorKind.Gardener => new Color(84, 148, 78),
        _ => new Color(84, 142, 176),
    };

    private readonly Dictionary<int, (double X, double At, bool Moving)> _steps = [];

    /// <summary>Whether someone has gone anywhere in the last moment. Nobody says so; it is seen.</summary>
    private bool Moving(int id, double x, double time)
    {
        if (_steps.Count > 500) _steps.Clear();
        if (!_steps.TryGetValue(id, out var last)) last = (x, time, false);
        if (time - last.At > 0.08) last = (x, time, Math.Abs(x - last.X) > 0.05);
        return (_steps[id] = last).Moving;
    }

    /// <summary>Whatever is in hand going round from behind the head to in front of the knees. A bare fist does the same.</summary>
    private void DrawSwing(View view, double x, double waist, float way, float share, float alpha, Item held, Looks looks, Color? metal = null)
    {
        if (share >= 0.75f) return;
        var side = MathF.Cos(way) < 0 ? -1 : 1;
        var hand = new Vector2((int)(x * U) - view.Corner.X + side * 2, (int)(waist * U) - view.Corner.Y);
        for (var trail = 0; trail < 3; trail++)
        {
            var at = share / 0.75f - trail * 0.12f;
            if (at < 0) continue;
            _people.DrawWeapon(held, Figure.SkinOf(looks), hand, way + side * (-1.5f + 2.7f * at), alpha * (trail == 0 ? 1 : 0.34f - trail * 0.1f), 1, metal);
        }
    }

    /// <summary>Drawn after the dark is, so that it is what you see first.</summary>
    private void DrawEye(Sighting who, float clarity, View view, double time)
    {
        if (who.Kind is not { } kind) return;
        // It never burns quite as bright from one moment to the next.
        var flicker = clarity * (0.8f + 0.2f * MathF.Sin((float)time * 7 + who.Id));
        if (kind.IsBandit())
        {
            if (!who.IsCorrupted || who.Health <= 0) return;
            _people.DrawTainted(Rogues.LooksOf(who), Rogues.OutfitOf(who), StepOf(who, time), CornerOf(who, view), who.Facing, Color.White * flicker, shines: true);
            DrawMotes(who, Figure.Tall, clarity, view, time);
            return;
        }
        if (Menagerie.Has(kind))
        {
            _menagerie.Draw(_batch, who, Menagerie.FrameOf(who, Moving(who.Id, who.X, time), time), GroundOf(who, view), Color.White * flicker, shines: true);
            if (who.IsCorrupted || kind == BeastKind.Ghast) DrawMotes(who, Menagerie.TallOf(kind), clarity, view, time);
            return;
        }
        var (at, (x, y, wide, glow)) = (Sheet.Beast(kind, 0), Sheet.Eye(kind));
        var left = (int)Math.Floor(who.X * U) - at.Width / 2 - view.Corner.X;
        _pen.Box(left + (who.Facing < 0 ? at.Width - x - wide : x), (int)Math.Round(who.Feet * U) - at.Height - view.Corner.Y + y, wide, 1, glow * clarity);
    }

    /// <summary>What comes off anything that the corruption has got into, like sparks off a fire, only black light and green.</summary>
    private void DrawMotes(Sighting who, int tall, float clarity, View view, double time)
    {
        var (x, y) = GroundOf(who, view).ToPoint();
        for (var n = 0; n < 2 + tall / 5; n++)
        {
            var rise = (float)((time * 0.55 + n * 0.29 + who.Id * 0.13) % 1);
            var side = MathF.Sin((float)time * 1.7f + n * 2.4f + who.Id) * (2 + tall * 0.22f);
            _batch.Draw(_sheet.Texture, new Rectangle(x + (int)side, y - (int)(tall * (0.2f + rise)), 1, n % 3 == 0 ? 2 : 1), Sheet.White, (n % 3 == 0 ? Taint.Lightning : Taint.Edge) * (clarity * (1 - rise)));
        }
    }

    /// <summary>In squares.</summary>
    private static double TallOf(Sighting who) => who.IsBundle ? 1 : who.Kind is { } kind && !kind.IsBandit() ? PixelsOf(kind) / (double)U : Build.Person.Height;

    private static int PixelsOf(BeastKind kind) => Menagerie.Has(kind) ? Menagerie.TallOf(kind) : Sheet.Beast(kind, 0).Height;

    private void DrawLabel(Sighting who, float clarity, View view, bool isTeammate, bool hasName)
    {
        var tall = who.Kind is { } kind && !kind.IsBandit() ? PixelsOf(kind) : Figure.Tall;
        var (x, y) = ((int)(who.X * U) - view.Corner.X, (int)(who.Feet * U) - view.Corner.Y - tall);
        if (who.Kind is null && hasName) _pen.Centred(who.Name, x, y - (who.Vendor is null ? 11 : 19), (isTeammate ? Pen.Good : who.Vendor is null ? Pen.Ink : Pen.Lit) * clarity, Pen.Small);
        if (who.Kind == BeastKind.BanditChief && hasName) _pen.Centred(Words.Of(BeastKind.BanditChief), x, y - 15, Pen.Bad * clarity, Pen.Small);
        if (who.Vendor is { } trade && hasName) _pen.Centred(Words.Of(trade), x, y - 11, Pen.Quiet * clarity, Pen.Small);
        if (who.Health is >= 1 or <= 0) return;
        _pen.Box(x - 9, y - 4, 18, 3, Color.Black * (0.6f * clarity));
        _pen.Box(x - 8, y - 3, (int)Math.Ceiling(16 * who.Health), 1, Pen.Bad * clarity);
    }

    /// <summary>A pale outline of light over anyone in another dimension, so the faintest can still be found.</summary>
    private void DrawAura(Sighting who, float clarity, View view, double time)
    {
        if (clarity >= 1) return;
        var (x, y) = ((int)(who.X * U) - view.Corner.X, (int)(who.Feet * U) - view.Corner.Y);
        for (var n = 0; n < 5; n++)
        {
            var rise = (float)((time * 0.35 + n * 0.21) % 1);
            var drift = (int)(MathF.Sin((float)time + n * 2.1f) * 5);
            _batch.Draw(_sheet.Texture, new Rectangle(x + drift, y - (int)(rise * 26), 1, 1), Sheet.White, new Color(190, 214, 255) * (clarity * (1 - rise)));
        }
    }

    /// <param name="frame">Which of their frames, or less than none if they are lying where they fell.</param>
    private void DrawPerson(View view, double x, double feet, int facing, int frame, Looks looks, float alpha, Outfit outfit = default, bool swinging = false, bool stung = false, bool isTainted = false)
    {
        var (middle, ground) = ((int)Math.Floor(x * U) - view.Corner.X, (int)Math.Round(feet * U) - view.Corner.Y);
        var ink = (stung ? Hurt : Color.White) * alpha;
        if (frame < 0)
        {
            _people.DrawFallen(looks, outfit, new Vector2(middle, ground - 5), facing, ink);
            return;
        }
        var where = new Vector2(middle - Figure.Wide / 2, ground - Figure.Tall);
        if (!swinging) _people.DrawShouldered(outfit.Held, where, facing, alpha, 1, isTainted ? Rogues.BlackBlade : null);
        if (isTainted)
        {
            _people.DrawTainted(looks, outfit, frame, where, facing, ink);
            return;
        }
        _people.Draw(looks, outfit, frame, where, facing, ink);
        if (outfit.IsHoldingCard) _people.DrawCard(looks, where, facing, frame is 2 or 4 ? 1 : 0, alpha);
    }

    private void DrawAim(View view, Spot spot, in Sights sights)
    {
        var (x, y) = (spot.X * U - view.Corner.X, spot.Row * U - view.Corner.Y);
        var ink = sights.Joins ? Pen.Lit : (sights.Journey.CanDig(spot) ? Color.White : new Color(200, 200, 210) * 0.45f) * 0.8f;
        _batch.Draw(_sheet.Texture, new Rectangle(x, y, U, 1), Sheet.White, ink);
        _batch.Draw(_sheet.Texture, new Rectangle(x, y + U - 1, U, 1), Sheet.White, ink);
        _batch.Draw(_sheet.Texture, new Rectangle(x, y + 1, 1, U - 2), Sheet.White, ink);
        _batch.Draw(_sheet.Texture, new Rectangle(x + U - 1, y + 1, 1, U - 2), Sheet.White, ink);
    }

    private static int FrameOf(Body body) =>
        !body.Grounded ? 5 : Math.Abs(body.SpeedX) < 0.5 ? 0 : 1 + (int)((body.X * 0.9 % 4 + 4) % 4);

    private static Looks LooksOf(Trade trade) => trade switch
    {
        Trade.Hunting => Person(3, Hair.Cropped, 7, Beard.Full, Headwear.Hood, Clothes.Cloak, 9, 12, 15),
        Trade.Gathering => Person(1, Hair.Braid, 4, Beard.None, Headwear.Band, Clothes.Tunic, 4, 6, 12),
        _ => Person(2, Hair.Long, 8, Beard.Long, Headwear.Hat, Clothes.Robe, 6, 12, 12),
    };

    private static Looks Person(int skin, Hair hair, int hairColour, Beard beard, Headwear headwear, Clothes clothes, int clothesColour, int trim, int legs) =>
        Looks.Features.Zip([skin, (int)hair, hairColour, (int)beard, (int)headwear, (int)clothes, clothesColour, trim, legs]).Aggregate(default(Looks), (looks, f) => looks.With(f.First, f.Second));

    private void Put(View view, Rectangle from, int x, int row, Color ink) =>
        _batch.Draw(_sheet.Texture, new Vector2(x * U - view.Corner.X, row * U - view.Corner.Y), from, ink);

    private static Vector2 MiddleOf(View view, int x, int row) => new(x * U + U / 2 - view.Corner.X, row * U + U / 2 - view.Corner.Y);
}

file static class Sightings
{
    /// <summary>One of the players, and not a beast, a vendor or what somebody dropped.</summary>
    public static bool IsPerson(this Sighting who) => who is { Kind: null, Vendor: null, IsBundle: false };
}
