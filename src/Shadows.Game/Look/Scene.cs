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
/// <param name="You">Where to draw you, if that is on the way to where you are.</param>
internal readonly record struct Sights(Journey Journey, ClaimBook Claims, Lands Lands, IReadOnlyList<(Sighting Who, float Clarity)> Others,
    Spot? Aim, (float Way, float Share)? Swing, IReadOnlyCollection<Trade> Ready, Trade? Beside, bool Hurt, double Time, Stronghold? WouldBe = null, bool Joins = false, bool IsPicture = false, Recollection? Seen = null, Heart? Heart = null, bool IsEmpty = false, int? Vendor = null, bool HasNames = true, bool HasKeys = true,
    IReadOnlyList<Flight>? Flights = null, IReadOnlyList<Snare>? Snares = null, Stance? You = null);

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
    private static readonly Color Indoors = new(214, 204, 200), PutUp = new(150, 116, 86);
    /// <summary>The squares round one, going round from the one above.</summary>
    private static readonly (int X, int Row)[] Round = [(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1)];

    private static readonly BlendState Multiply = new()
    {
        ColorSourceBlend = Microsoft.Xna.Framework.Graphics.Blend.DestinationColor, ColorDestinationBlend = Microsoft.Xna.Framework.Graphics.Blend.Zero,
        AlphaSourceBlend = Microsoft.Xna.Framework.Graphics.Blend.Zero, AlphaDestinationBlend = Microsoft.Xna.Framework.Graphics.Blend.One,
    };

    /// <summary>Keeps of what is there as much as there is of something else.</summary>
    private static readonly BlendState Within = new()
    {
        ColorSourceBlend = Microsoft.Xna.Framework.Graphics.Blend.Zero, ColorDestinationBlend = Microsoft.Xna.Framework.Graphics.Blend.SourceAlpha,
        AlphaSourceBlend = Microsoft.Xna.Framework.Graphics.Blend.Zero, AlphaDestinationBlend = Microsoft.Xna.Framework.Graphics.Blend.SourceAlpha,
    };

    private readonly GraphicsDevice _device;
    private readonly SpriteBatch _batch;
    private readonly Sheet _sheet;
    private readonly Art _art;
    private readonly Sky _sky;
    private readonly Tags _tags = new();
    private readonly People _people;
    private readonly Herds _herds;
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
    private (DimensionId, Biome, Biome)[] _kinds = [];
    private int _coloursFrom;
    private Palette[] _soft = [];
    private readonly Dictionary<int, (float Health, double At)> _hurt = [];
    private readonly List<(int X, int Row, Tile Tile)> _benches = [];
    private readonly List<(int X, int Row, int Tall, bool IsAjar)> _doors = [];
    private readonly List<(Sighting Who, float Clarity)> _others = [];
    private readonly List<Spot> _shades = [], _sails = [];
    private readonly List<(int X, int Row, System.Numerics.Vector3 Glow)> _lights = [];
    private readonly List<double> _living = [];
    private readonly List<Sighting> _heaps = [];
    private static readonly int[] Sideways = [-1, 1];
    /// <summary>The land by itself, and what lies over whatever of it can't be seen.</summary>
    private RenderTarget2D? _land, _veil;

    public Scene(GraphicsDevice device, SpriteBatch batch, Sheet sheet, Art art, People people, Herds herds)
    {
        (_device, _batch, _sheet, _art, _people, _herds) = (device, batch, sheet, art, people, herds);
        (_lighting, _vision, _blocks, _sky) = (new Lighting(device), new Vision(device), new Blocks(batch, sheet, art), new Sky(batch, sheet, art));
        _works = new Works(batch, sheet, _blocks, _vision);
        _fog = new Fog(device, batch, sheet, art, _blocks, _vision, _lighting);
        _black = new Blacklight(device, batch, sheet, art);
        _perils = new Perils(batch, sheet, _vision, herds);
        _menagerie = new Menagerie(device);
    }

    public void Draw(RenderTarget2D to, View view, in Sights sights)
    {
        var (journey, time, moment, lens) = (sights.Journey, sights.Time, sights, view.Lens);
        _blocks.Time = time;
        _tags.Clear();
        // Whoever is out of sight isn't drawn at all, nor anything that would show where they are.
        _others.Clear();
        var others = _others;
        var (left, top) = (View.FloorTile(view.Corner.X) - 1, View.FloorTile(view.Corner.Y) - 1);
        var (wide, tall) = (view.Size.X / U + 3, view.Size.Y / U + 3);
        if (_land is null || _veil is null || _land.Bounds.Size != view.Pixels)
        {
            _land?.Dispose();
            _veil?.Dispose();
            (_land, _veil) = (new RenderTarget2D(_device, view.Pixels.X, view.Pixels.Y), new RenderTarget2D(_device, view.Pixels.X, view.Pixels.Y));
        }
        if (_palettes.Count > 1200) _palettes.Clear();
        var from = left - Aside;
        var count = wide + 2 * Aside;
        if (_colours.Length != count) (_colours, _kinds) = (new Palette[count], new (DimensionId, Biome, Biome)[count]);
        _coloursFrom = from;
        for (var n = 0; n < count; n++)
        {
            var column = journey.ColumnAt(from + n);
            _colours[n] = PaletteOf(column);
            _kinds[n] = (column.Dimension, column.Ground.Biome, column.Ground.Beside);
        }
        if (_soft.Length != wide) _soft = new Palette[wide];
        for (var n = 0; n < wide; n++) _soft[n] = SoftPalette(left + n);
        var soft = _soft;
        var body = journey.Body;

        var carried = _works.Find(journey, sights.Lands, left, wide);
        _shades.Clear();
        _sails.Clear();
        foreach (var c in carried)
        {
            if (!c.IsResting && c.Machine.RunsOnTrack && c.Tile.IsDark()) _shades.Add(c.Square);
            if (c.Machine.Spins) _sails.Add(c.Square);
        }
        // Not as black as a cave with no light in it, so that what is dark and what is out of sight can be told apart.
        var here = PaletteAt(body.Column);
        _vision.Look(journey, new Rectangle(left, top, wide, tall), IsStoodIn, _shades, _sails, Color.Lerp(Unseen, here.SkyTop, 0.07f), time, sights.IsPicture);
        _perils.Find(journey, sights.Snares);
        _lights.Clear();
        _lights.Add((body.Column, (int)Math.Floor(body.Feet - 1.4), Lighting.LanternAt(1.9f)));
        foreach (var (who, clarity) in sights.Others)
        {
            var x = (int)Math.Floor(who.X);
            if (who.Kind == BeastKind.Wisp) _lights.Add((x, (int)Math.Floor(who.Feet - 1), Perils.Cold * (1.4f * clarity)));
            if (who.Kind?.IsBandit() == true) _lights.Add((x, (int)Math.Floor(who.Feet - 1.4), (who.IsCorrupted ? new System.Numerics.Vector3(0.5f, 0.26f, 0.78f) : Lighting.LanternAt(0.8f)) * clarity));
            if (who.Kind == BeastKind.Ghast) _lights.Add((x, (int)Math.Floor(who.Feet - 1.5), Perils.Cold * (0.7f * clarity)));
            if (who.Kind?.IsSmall() == true && who.IsCorrupted) _lights.Add((x, (int)Math.Floor(who.Feet - 0.4), new System.Numerics.Vector3(0.3f, 0.14f, 0.46f) * clarity));
            if (who.IsPerson()) _lights.Add((x, (int)Math.Floor(who.Feet - 1.4), Lighting.LanternAt(1.5f * clarity)));
        }
        _lights.AddRange(_perils.Lights);
        _lights.AddRange(_perils.LightsOf(journey, sights.Flights ?? []));
        foreach (var c in carried)
            if (!c.IsResting && Lighting.GlowOf(c.Tile) is { } glow) _lights.Add((c.Square.X, c.Square.Row, glow));
        _lighting.Shine(journey, left, top, wide, tall, PaletteAt, _lights, _shades);
        foreach (var (who, clarity) in sights.Others)
            if (_vision.Of(who.X, who.Feet, TallOf(who)) is > 0 and var share) others.Add((who, clarity * share));
        var villagers = Sight.Between(journey.Here, Town.Dimension) is > 0 and var near
            ? sights.Lands.Town.Villagers.Select(v => (Who: v, X: body.X + Land.Between(body.X, v.X + 0.5), Clarity: near)).Where(v => Math.Abs(v.X - body.X) < Curtain.Reach && _vision.Of(v.X, v.Who.Row, Build.Person.Height) > 0).ToArray() : [];
        // Into whatever dimension it can be seen from, it shows as anybody there would.
        var lands = sights.Lands;
        var dread = sights.Heart is null ? 0 : Sight.Between(journey.Here, DimensionId.Bottom);
        _living.Clear();
        _living.Add(body.X);
        foreach (var (who, _) in others) _living.Add(who.X);
        foreach (var v in villagers) _living.Add(v.X);
        _black.Look(journey, sights.Lands.Blight, sights.Heart, dread, new Rectangle(left, top, wide, tall), time,
            _living, x => HasSiteGone(journey, lands, x), (x, row) => _vision.At(x, row).How == Showing.Itself);
        _black.Reveal(_lighting);
        if (sights.Seen is { } seen)
        {
            _fog.Remember(seen, journey, new Rectangle(left, top, wide, tall), carried);
            _fog.Paint(seen, journey, new Rectangle(left, top, wide, tall), PaletteAt, _black.GoneAt, _black.SkyGoneAt);
        }

        _device.SetRenderTarget(_land);
        _device.Clear(Color.Transparent);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, transformMatrix: lens);
        _benches.Clear();
        _doors.Clear();
        for (var x = left - Leaves; x < left + wide + Leaves; x++) DrawTree(view, journey.ColumnAt(x), x);
        for (var x = left; x < left + wide; x++) DrawColumn(sights, view, x, top, tall);
        if (journey.Here == Town.Dimension || journey.Curtain.At(left) == Town.Dimension || journey.Curtain.At(left + wide) == Town.Dimension) DrawTown(journey, sights.Lands.Town, view, body.X, time);
        // Wider than its square, so the squares either side have to be there first.
        foreach (var (x, row, bench) in _benches) _blocks.Draw(bench, x, row, default, MiddleOf(view, x, row), new Pose());
        foreach (var (x, row, doors, isAjar) in _doors) DrawDoor(view, x, row, doors, isAjar);
        _works.DrawParts(journey, view, left, top, wide, tall, time);
        _works.DrawMachines(journey, view, PaletteAt, IsStoodIn);
        _perils.DrawTraps(view, time);
        foreach (var (who, x, clarity) in villagers)
            DrawPerson(view, Cast.Of(who.Trade), new Doing(Act.Stand, (int)(time * 5 + x)), x, who.Row, body.X < x ? -1 : 1, clarity);
        foreach (var (who, clarity) in others) DrawOther(who, clarity, view, time);
        if (!sights.IsEmpty) DrawYou(sights, view);
        _perils.DrawFlights(journey, sights.Flights ?? [], view);
        if (journey.Digging is { } dig) Put(view, Sheet.Cracks(dig.Share), dig.Spot.X, dig.Spot.Row, Color.White);
        _batch.End();

        if (!_black.LightsLand)
        {
            _batch.Begin(SpriteSortMode.Deferred, Multiply, SamplerState.LinearClamp, transformMatrix: lens);
            _batch.Draw(_lighting.Picture, new Rectangle(left * U - view.Corner.X, top * U - view.Corner.Y, wide * U, tall * U), Color.White);
            _batch.End();
        }

        // The sky can always be seen, so what lies over the rest lies only where there is something.
        _device.SetRenderTarget(_veil);
        _device.Clear(Color.Transparent);
        var whole = new Rectangle(left * U - view.Corner.X, top * U - view.Corner.Y, wide * U, tall * U);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, transformMatrix: lens);
        _batch.Draw(_vision.Picture, whole, Color.White);
        if (sights.Seen is not null) _batch.Draw(_fog.Picture, whole, Fog.Ink);
        _batch.End();
        _batch.Begin(SpriteSortMode.Deferred, Within, SamplerState.PointClamp);
        _batch.Draw(_land, Vector2.Zero, Color.White);
        _batch.End();

        _device.SetRenderTarget(to);
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, transformMatrix: View.Flat);
        _sky.Draw(view, soft, left, time);
        _batch.End();
        if (!_black.LightsLand) Whole(_land);
        if (_black.LightsLand)
        {
            _black.DrawSky(view, time);
            _black.DrawLand(_land, _lighting.Picture, view, time);
        }

        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, transformMatrix: lens);
        for (var n = 0; n < wide; n++)
        {
            var p = soft[n];
            // Mist pools on the ground and thins with height. None of it gets below.
            var ground = journey.ColumnAt(left + n).Surface * U - view.Corner.Y;
            if (p.HazeDepth > 0) _batch.Draw(_sheet.Texture, new Rectangle((left + n) * U - view.Corner.X, ground - 260, U, 260), Sheet.Fade, p.Haze * (p.HazeDepth * 0.7f));
        }
        _batch.End();
        _black.DrawHeart(view, journey.ColumnAt, dread, time);

        Whole(_veil);

        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, transformMatrix: lens);
        _works.DrawGlow(journey, view, left, top, wide, tall, time);
        _perils.DrawFire(view, time);
        _perils.DrawColdFire(journey, sights.Flights ?? [], view, time);
        for (var x = left; x < left + wide; x++) DrawBorder(sights, view, x);
        _heaps.Clear();
        var (heaps, canPickUp) = (_heaps, false);
        foreach (var (who, clarity) in others)
        {
            if (who.IsBundle)
            {
                // Something worth finding should be found.
                DrawAura(who, 0.99f * clarity, view, time);
                if (Math.Abs(who.X - body.X) >= 8) continue;
                // One name above another where two people's things lie together.
                var over = 14 + 9 * heaps.Count(h => Math.Abs(h.X - who.X) < 9 && Math.Abs(h.Feet - who.Feet) < 2);
                heaps.Add(who);
                if (sights.HasNames) _tags.Say(PlaceOf(view, who.X, who.Feet - 1), over, $"{who.Name}'s things", Pen.Lit * clarity);
                canPickUp |= journey.Fallen <= 0 && journey.IsBeside(who.Dimension, who.X, who.Feet);
                continue;
            }
            if (who.Kind is null) DrawAura(who, clarity, view, time);
            else DrawEye(who, clarity, view, time);
            Label(who, clarity, view, who.IsPerson() && journey.Team.Contains(who.Name), sights.HasNames);
            if (sights.HasKeys && who.Vendor is not null && who.Id == sights.Vendor) _tags.Hang(HeadOf(view, who.X, who.Feet), sights.HasNames ? 34 : 18, "V");
        }
        if (canPickUp && sights.HasKeys) _tags.Hang(HeadOf(view, body.X, body.Feet), 18 + 9 * heaps.Count(h => Math.Abs(h.Feet - body.Feet) < 2.5), "Z");
        foreach (var (who, x, clarity) in villagers)
        {
            var head = HeadOf(view, x, who.Row);
            if (sights.HasNames) _tags.Say(head, 11, who.Name, Pen.Lit * clarity);
            if (!sights.HasKeys) continue;
            if (sights.Beside == who.Trade) _tags.Hang(head, 26, "V");
            else if (sights.Ready.Contains(who.Trade)) _tags.Say(head, 24 - (int)(Math.Sin(time * 4) * 2), "!", Pen.Good * clarity);
        }
        if (journey.IsWiring) _works.DrawWires(journey, sights.Lands, view, left, top, wide, tall, time);
        if (sights.Aim is { } spot) DrawAim(view, spot, sights);
        _batch.End();

        bool IsStoodIn(Spot door) => IsAjar(moment, door);

        void Whole(Texture2D what)
        {
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
            _batch.Draw(what, Vector2.Zero, Color.White);
            _batch.End();
        }
    }

    /// <summary>What hangs over everybody's heads, on the glass.</summary>
    public void DrawTags(Glass glass, Pen pen, View view) => _tags.Draw(glass, pen, view);

    /// <summary>How far to either side of its trunk the leaves of any tree go, in squares.</summary>
    internal const int Leaves = 9;

    /// <summary>In units of the picture.</summary>
    private static Vector2 PlaceOf(View view, double x, double row) => new Vector2((float)(x * U), (float)(row * U)) - view.From;

    private static Vector2 HeadOf(View view, double x, double feet) => PlaceOf(view, x, feet - Build.Person.Height);

    /// <summary>The colours at one column, among those last drawn or a little way past them.</summary>
    public Palette PaletteAt(int x) => _colours[Kept(x)];

    /// <summary>Where two kinds of country meet, the colours of one run into those of the other.</summary>
    private Palette PaletteOf(Column column)
    {
        var ground = column.Ground;
        var own = Of(column.Dimension, ground.Biome);
        return ground.Share <= 0 ? own : Palette.Mix(own, Of(column.Dimension, ground.Beside), ground.Share);
    }

    private Palette Of(DimensionId dimension, Biome biome)
    {
        if (!_palettes.TryGetValue((dimension, biome), out var p)) _palettes[(dimension, biome)] = p = Palette.Of(dimension, biome);
        return p;
    }

    public void Dispose()
    {
        _lighting.Dispose();
        _vision.Dispose();
        _fog.Dispose();
        _black.Dispose();
        _menagerie.Dispose();
        _land?.Dispose();
        _veil?.Dispose();
    }

    /// <summary>The colours of the sky at one column. The land may change from one square to the next, but the air over it doesn't.</summary>
    private Palette SoftPalette(int x)
    {
        var mixed = PaletteAt(x);
        // Most of the time there is nothing to do: all of it is the same country of the same dimension, as far as it eases.
        var isAlike = true;
        for (var off = -Blend; off < Blend && isAlike; off++) isAlike = _kinds[Kept(x + off)] == _kinds[Kept(x + off + 1)];
        if (isAlike) return mixed;
        var n = 1;
        for (var off = -Blend; off <= Blend; off++) if (off != 0) mixed = Palette.Mix(mixed, PaletteAt(x + off), 1f / ++n);
        return mixed;
    }

    private int Kept(int x) => Math.Clamp(x - _coloursFrom, 0, _colours.Length - 1);

    /// <summary>A tree stands behind everything, with its foot in the ground.</summary>
    private void DrawTree(View view, Column column, int x)
    {
        for (var row = column.Surface - 1; column[row] == Tile.Trunk; row--)
            if (column.HasCrownAt(row)) _blocks.DrawTree(column.TreeKind, x, row, column.Surface, PaletteAt(x), view.Corner);
    }

    private void DrawColumn(in Sights sights, View view, int x, int top, int tall)
    {
        var (journey, time) = (sights.Journey, sights.Time);
        var (before, column, after) = (journey.ColumnAt(x - 1), journey.ColumnAt(x), journey.ColumnAt(x + 1));
        var (p, at) = (PaletteAt(x), Land.Around(x));
        // What there is behind anything that isn't dug out of the side of a hill.
        var (cave, abyss) = (Blocks.Dim(Color.Lerp(Blocks.Lift(p.Earth, 1.2f), p.Rock, 0.4f), 0.44f), Blocks.Dim(p.DeepRock, 0.72f));
        var (roofs, slope) = (new Roofs(journey.ColumnAt), default(Roofs.Slope?));
        for (var row = Math.Max(0, top); row < top + tall; row++)
        {
            var depth = row - column.Surface;
            var (how, more) = _vision.At(x, row);
            if (row < column.Surface && Roofs.Has(column, row))
            {
                if (row == top || !Roofs.Has(column, row - 1))
                {
                    var from = row;
                    while (Roofs.Has(column, from - 1)) from--;
                    slope = roofs.At(x, from);
                    if (slope is { } falls) DrawRoof(column, view, x, from, falls);
                }
                if (slope is not null) continue;
            }
            // What belongs to a machine is drawn with the rest of it, over whatever is behind.
            var tile = Beyond(column, row);
            var isSolid = IsGround(tile);
            var (open, isUnder) = isSolid || tile.IsSolid() ? OpenRound(row) : default;
            var isOut = Roofs.IsOutside(column, row);
            if (how != Showing.Itself && !isOut && !IsOnSkyline(row))
            {
                if (how == Showing.More && !column.IsIndoors(row)) _blocks.Draw(Vision.Plain(column[row]) ?? more, x, row, p, MiddleOf(view, x, row), new Pose { IsDeep = depth > 270 });
                // That there is a wall there is no secret. What stands in front of it is.
                else if (column.IsIndoors(row)) DrawWall(view, before, column, after, x, row);
                // Earth and rock go on until it is too dark to tell. If there is ore in there, or a cave, this doesn't say so.
                else if (depth <= Vision.Skin && (Vision.Plain(column[row]) ?? Vision.Plain(column[column.Surface])) is { } cover) _blocks.Draw(cover, x, row, p, MiddleOf(view, x, row), new Pose());
                else Fill(view, x, row, Unseen);
                continue;
            }
            if (!tile.IsSolid() || tile is Tile.Door or Tile.Glass or Tile.Platform)
            {
                if (column.IsIndoors(row) || column.FittingAt(row).HasWall) DrawWall(view, before, column, after, x, row);
                else if (depth >= 0 && tile != Tile.Water && tile != Tile.Lava) Lay(view, _art.Back(x, row), x, row, Color.Lerp(cave, abyss, Math.Clamp(depth / 60f, 0, 1)));
            }
            // The edge of it doesn't fill its square, and it isn't the sky that is behind that.
            else if (isUnder) Lay(view, _art.Back(x, row), x, row, Color.Lerp(cave, abyss, Math.Clamp(depth / 60f, 0, 1)));
            var middle = MiddleOf(view, x, row);
            switch (tile)
            {
                case Tile.Air: break;
                case Tile.Water:
                    var isTop = column[row - 1] != Tile.Water;
                    Lay(view, _art.Water(isTop ? (int)(time * 4) % 3 : null, x, row), x, row, Blocks.Lift(p.Water, 1.35f) * 0.86f);
                    break;
                case Tile.Trunk:
                    if (column.TreeKind == Town.NoTree || !IsTree(column, row)) _blocks.DrawPost(row, middle - new Vector2(U / 2), Color.White);
                    break;
                case Tile.ClaimStone:
                    _blocks.Draw(tile, x, row, p, middle, new Pose());
                    DrawTies(sights, view, x, row);
                    break;
                case Tile.Lamp: _blocks.Draw(tile, x, row, p, middle, new Pose { IsOther = !journey.IsLit(new Spot(x, row)) }); break;
                case Tile.Door:
                    // All of one that is several squares tall is drawn at once.
                    if (column[row - 1] == Tile.Door && row > top) break;
                    var doors = 1;
                    while (column[row + doors] == Tile.Door) doors++;
                    _doors.Add((x, row, doors, IsAjar(sights, new Spot(x, row))));
                    break;
                default:
                    if (tile.IsBench()) _benches.Add((x, row, tile));
                    else _blocks.Draw(tile, x, row, p, middle, new Pose { Open = open, IsDeep = depth > 270, IsLaid = !column.IsNatural(row) || row < column.Surface });
                    break;
            }
            // The corruption has been here, and it hasn't been seen to since.
            if (column.IsWorn(row) && tile != Tile.Air)
            {
                var roll = Noise.Hash(9, at, row);
                Fill(view, x, row, new Color(12, 6, 18) * (0.2f + 0.16f * Noise.Unit(11, at, row)));
                if ((roll >> 9) % 3 > 0) Put(view, Sheet.Cracks((roll >> 5 & 3) / 4.0), x, row, Color.White * 0.62f);
            }
            if (isSolid) DrawFace(tile, row, open, middle);
            else if (tile.IsSolid() && tile is not (Tile.Door or Tile.Platform or Tile.Glass or Tile.Cart or Tile.ClaimStone)) DrawEdges(open, middle);
        }
        DrawSprig();

        // Whether ground is as it grew, so that it is drawn as one piece and not in blocks.
        bool IsGround(Tile tile) => tile.IsSolid() && tile is Tile.Turf or Tile.Dirt or Tile.Stone or Tile.Deepstone or Tile.Bedrock or Tile.Obsidian || tile.IsLoose() || tile.IsOre();

        Column Of(int off) => off < 0 ? before : off > 0 ? after : column;

        // Where there is an opening that can't be seen, nothing says so.
        bool IsOpen(int off, int row) => Beyond(Of(off), row) is var tile && (!tile.IsSolid() || tile == Tile.Platform) && (Roofs.IsOutside(Of(off), row) || _vision[x + off, row] > 0);

        (int Open, bool IsUnder) OpenRound(int row)
        {
            var (open, isUnder) = (0, false);
            for (var n = 0; n < Round.Length; n++)
            {
                var (off, down) = Round[n];
                if (!IsOpen(off, row + down)) continue;
                open |= 1 << n;
                isUnder |= !Roofs.IsOutside(Of(off), row + down);
            }
            return (open, isUnder);
        }

        // The shape of the land against the sky is there for anyone to see.
        bool IsOnSkyline(int row)
        {
            foreach (var (off, down) in Round) if (Roofs.IsOutside(Of(off), row + down) && !Beyond(Of(off), row + down).IsSolid()) return true;
            return false;
        }

        // What runs over onto a square of ground from those beside it.
        void DrawFace(Tile tile, int row, int open, Vector2 middle)
        {
            if (!Art.IsEarth(tile) && column.IsNatural(row))
                for (var side = 0; side < 4; side++)
                {
                    var (off, down) = side switch { 0 => (-1, 0), 1 => (0, -1), 2 => (1, 0), _ => (0, 1) };
                    if (Beyond(Of(off), row + down) is (Tile.Dirt or Tile.Turf or Tile.Ash) and var earth && (open & (1 << (side switch { 0 => 6, 1 => 0, 2 => 2, _ => 4 }))) == 0) Lay(view, _art.Fray(side), x, row, Blocks.InkOf(earth, p, false));
                }
            if (tile == Tile.Snow && (open & 1) != 0) _blocks.DrawCover(tile, x, open, p, middle, new Pose());
            if ((open & 1) != 0 && tile is Tile.Turf or Tile.Snow) return;
            foreach (var off in Sideways)
                if (Beyond(Of(off), row) is (Tile.Turf or Tile.Snow) and var cover && !Beyond(Of(off), row - 1).IsSolid() && IsOpen(off, row - 1)) Lay(view, _art.Overhang(cover == Tile.Snow, off < 0), x, row, Blocks.CoverInk(cover, p));
        }

        // Lit above, dark below and beside.
        void DrawEdges(int open, Vector2 middle)
        {
            var (pose, dark) = (new Pose(), Color.Black * 0.62f);
            if ((open & 1) != 0) _blocks.DrawEdge(middle, pose, (0, -1), Color.White * 0.3f);
            if ((open & 4) != 0) _blocks.DrawEdge(middle, pose, (1, 0), dark);
            if ((open & 16) != 0) _blocks.DrawEdge(middle, pose, (0, 1), dark);
            if ((open & 64) != 0) _blocks.DrawEdge(middle, pose, (-1, 0), dark);
        }

        void DrawSprig()
        {
            var ground = column.Surface;
            if (column[ground - 1] != Tile.Air || !column.IsNatural(ground) || column.IsIndoors(ground - 1) || !column.FittingAt(ground - 1).IsNothing || column.IsCarried(ground - 1)) return;
            if (Undergrowth.At(x, column.Ground.Biome, column[ground]) is not { } sprig || !(column[ground] == Tile.Turf || column[ground].IsLoose())) return;
            var from = _art[sprig.Name];
            // Something wide wants as wide a piece of level ground.
            for (var off = 1; off <= (from.Width - Art.Unit / 2) / (2 * Art.Unit); off++)
                if (IsTaken(journey.ColumnAt(x - off)) || IsTaken(journey.ColumnAt(x + off))) return;
            var sways = sprig.IsLeafy && from.Width < 20;
            var foot = new Vector2(x * U + U / 2 - view.Corner.X + (sways ? MathF.Round(MathF.Sin((float)time * 1.7f + x * 0.45f)) / 2 : 0), ground * U - view.Corner.Y + 0.5f);
            var ink = sprig.IsLeafy ? Blocks.Lift(p.Grass, 1.18f) : sprig.IsStone ? Blocks.Lift(p.Rock, 1.2f) : Color.White;
            var flip = (at & 1) == 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
            if (_art.LeafOf(sprig.Name) is { } leaf) _batch.Draw(_art.Texture, foot, leaf, Blocks.Lift(p.Grass, 1.18f), 0, new Vector2(leaf.Width / 2, leaf.Height), Art.Scale, flip, 0);
            _batch.Draw(_art.Texture, foot, from, ink, 0, new Vector2(from.Width / 2, from.Height), Art.Scale, flip, 0);

            bool IsTaken(Column beside) => beside.Surface != ground || beside[ground - 1] != Tile.Air || !beside.IsNatural(ground);
        }
    }

    /// <summary>What the town is furnished with, as far as the town reaches in shadow.</summary>
    private void DrawTown(Journey journey, Town town, View view, double middle, double time)
    {
        foreach (var (name, x, row, isFlipped) in Dressing.In(town))
        {
            var near = middle + Land.Between(middle, x);
            if (Math.Abs(near - middle) > Curtain.Reach || journey.Curtain.At((int)Math.Floor(near)) != Town.Dimension) continue;
            var foot = FootOf(view, near, row);
            if (name.EndsWith("/idle", StringComparison.Ordinal))
            {
                _herds.DrawPet(name, foot, isFlipped, Color.White, time);
                continue;
            }
            var from = _art[name];
            var flip = isFlipped ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
            if (_art.LeafOf(name) is { } leaf) _batch.Draw(_art.Texture, foot, leaf, Blocks.Lift(PaletteAt((int)near).Grass, 1.18f), 0, new Vector2(leaf.Width / 2, leaf.Height), Art.Scale, flip, 0);
            _batch.Draw(_art.Texture, foot, from, name.StartsWith("bush", StringComparison.Ordinal) ? Blocks.Lift(PaletteAt((int)near).Grass, 1.18f) : Color.White, 0, new Vector2(from.Width / 2, from.Height), Art.Scale, flip, 0);
        }
    }

    /// <summary>One column of a roof.</summary>
    /// <param name="top">The highest row of it there.</param>
    private void DrawRoof(Column column, View view, int x, int top, Roofs.Slope slope)
    {
        var low = top;
        while (Roofs.Has(column, low + 1)) low++;
        var isRoom = column.IsIndoors(low + 1) || column[low + 1].IsSolid();
        var (roof, wall) = (_art["roof"], _art["wall/loft"]);
        for (var n = 0; n < Art.Unit; n++)
        {
            var at = x + (n + 0.5f) / Art.Unit - slope.Middle;
            var line = slope.Top + at * (at < 0 ? slope.ToWest : slope.ToEast);
            var (px, py) = (x * U + n * Art.Scale - view.Corner.X, MathF.Round(line * Art.Unit) / View.Fine - view.Corner.Y);
            var foot = (low + 1) * U - view.Corner.Y;
            if (isRoom && foot > py + 2)
            {
                // The gable, brick by brick, so that it doesn't move with the line over it.
                for (var row = (int)Math.Floor((py + 2 + view.Corner.Y) / U); row <= low; row++)
                {
                    var (from, above) = (_art.Wall("wall/loft", x, row), Math.Max(0, (int)MathF.Ceiling((py + 2 + view.Corner.Y - row * U) * View.Fine)));
                    if (above < Art.Unit) _batch.Draw(_art.Texture, new Vector2(px, row * U - view.Corner.Y + above * Art.Scale), new Rectangle(from.X + n, from.Y + above, 1, Art.Unit - above), Color.White, 0, Vector2.Zero, Art.Scale, SpriteEffects.None, 0);
                }
            }
            _batch.Draw(_art.Texture, new Vector2(px, py), new Rectangle(roof.X + (at < 0 ? n : Art.Unit - 1 - n), roof.Y, 1, roof.Height), at < 0 ? Color.White : new Color(214, 206, 214), 0, Vector2.Zero, Art.Scale, SpriteEffects.None, 0);
        }
    }

    /// <summary>Whether a square of trunk is part of a tree that is all there.</summary>
    private static bool IsTree(Column column, int row)
    {
        while (column[row - 1] == Tile.Trunk) row--;
        return column.HasCrownAt(row);
    }

    private void DrawDoor(View view, int x, int row, int tall, bool isAjar)
    {
        var from = _art["door"];
        // It opens away from whoever looks at it, and then there is only the edge of it to be seen.
        var wide = isAjar ? 3.5f : from.Width * Art.Scale;
        var where = new Vector2(x * U - view.Corner.X + (isAjar ? -1 : (U - wide) / 2), row * U - view.Corner.Y);
        _batch.Draw(_art.Texture, where, from, isAjar ? new Color(150, 140, 140) : Color.White, 0, Vector2.Zero, new Vector2(wide / from.Width, tall * U / (float)from.Height), SpriteEffects.None, 0);
    }

    private void Fill(View view, int x, int row, Color ink) => _batch.Draw(_sheet.Texture, new Rectangle(x * U - view.Corner.X, row * U - view.Corner.Y, U, U), Sheet.White, ink);

    /// <summary>What is in a square apart from any machine that is resting there.</summary>
    private static Tile Beyond(Column column, int row) => column.IsCarried(row) ? Tile.Air : column[row];

    /// <summary>The boards behind an open square, with an edge wherever a wall that somebody put up comes to an end.</summary>
    private void DrawWall(View view, Column before, Column column, Column after, int x, int row)
    {
        var isPutUp = !column.IsIndoors(row);
        Lay(view, _art.Wall(isPutUp ? "wall/boards" : "wall/inner", x, row), x, row, BoardsOf(!isPutUp));
        if (!isPutUp) return;
        var (middle, dark) = (MiddleOf(view, x, row), Color.Black * 0.5f);
        if (IsEnd(before, row)) _blocks.DrawEdge(middle, new Pose(), (-1, 0), dark);
        if (IsEnd(after, row)) _blocks.DrawEdge(middle, new Pose(), (1, 0), dark);
        if (IsEnd(column, row - 1)) _blocks.DrawEdge(middle, new Pose(), (0, -1), dark);
        if (IsEnd(column, row + 1)) _blocks.DrawEdge(middle, new Pose(), (0, 1), dark);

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
        var column = journey.ColumnAt(x);
        var (px, ground) = (x * U - view.Corner.X + (Land.Around(x - land.First) == 0 ? 0 : U - 1), column.Surface * U - view.Corner.Y);
        bool IsEdge(Stronghold land) => Land.Around(x - land.First) is var into && (into == 0 || into == land.Wide - 1);
        for (var n = 1; n <= High; n++) _batch.Draw(_sheet.Texture, new Rectangle(px, ground - n * U, 1, U), new Rectangle(Sheet.Fade.X, Sheet.Fade.Y + (High - n) * Sheet.Fade.Height / High, 1, Sheet.Fade.Height / High), ink * (0.7f * SeenAt(n * U - 1)));
        for (var n = 0; n < 4; n++)
        {
            var rise = (float)((time * 0.22 + n * 0.25) % 1);
            _batch.Draw(_sheet.Texture, new Rectangle(px - 1 + n % 3, ground - (int)(rise * 80), 1, 2), Sheet.White, ink * (0.9f * (1 - rise) * SeenAt((int)(rise * 80))));
        }

        float SeenAt(int up) => _vision[x, column.Surface - 1 - up / U];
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
        var id = IdOf(who);
        if (_hurt.Count > 500) _hurt.Clear();
        var before = _hurt.GetValueOrDefault(id, (who.Health, -1));
        if (who.Health < before.Item1) before.Item2 = time;
        _hurt[id] = (who.Health, before.Item2);
        var stung = time - before.Item2 < 0.14;

        var (ink, foot) = ((stung ? Hurt : Color.White) * clarity, GroundOf(who, view));
        if (Cast.Of(who) is var (guise, metal))
        {
            var doing = DoingOf(who, time);
            if (who.IsCorrupted) _people.DrawTainted(guise, doing.Act, doing.Frame, foot, who.Facing, ink);
            else _people.Draw(guise, doing.Act, doing.Frame, foot, who.Facing, ink, metal: metal);
            if (who.Outfit.IsHoldingCard && who.Health > 0) _people.DrawCard(guise.Looks, foot, who.Facing, clarity);
        }
        else if (Herds.Has(who.Kind!.Value)) _herds.Draw(who, _gaits.SpeedOf(id, who.X, who.Feet, time).Across, foot, ink, time);
        else _menagerie.Draw(_batch, who, Menagerie.FrameOf(who, IsMoving(who, time), time), foot, ink);
    }

    /// <summary>You, with whatever is in your hand, or what you dig with while you are digging.</summary>
    private void DrawYou(in Sights sights, View view)
    {
        var (journey, body, time) = (sights.Journey, sights.Journey.Body, sights.Time);
        var (outfit, facing, swing) = (Outfit.Of(journey), body.Facing, 1f);
        if (sights.Swing is { } blow) (swing, facing) = (blow.Share, MathF.Cos(blow.Way) < 0 ? -1 : 1);
        else if (journey.Digging is { } dig)
        {
            // Over and over, with the best there is for it.
            (swing, facing) = ((float)(time * 1.9 % 1) * 0.75f, dig.Spot.X + 0.5 < body.X ? -1 : 1);
            var gear = Tools.For(journey.ColumnAt(dig.Spot.X)[dig.Spot.Row]) is var (tool, _) ? tool : Gear.Pick;
            outfit = outfit with { Held = journey.Best(gear) is { } grade ? new Item(gear, grade) : default };
        }
        var at = sights.You ?? Stance.Of(body);
        var doing = _gaits.Of(0, body.X, body.Feet, facing, body.Grounded, journey.Fallen > 0, swing, time);
        DrawPerson(view, new Guise(journey.Character.Looks, outfit, HasLantern: true), doing, at.X, at.Feet, facing, 1, sights.Hurt);
    }

    /// <summary>Whoever is a player has a number that some beast may have too.</summary>
    private static int IdOf(Sighting who) => who.Kind is null ? -who.Id - 1 : who.Id + 1;

    private Doing DoingOf(Sighting who, double time) =>
        // A ghast doesn't walk. It hangs there, or holds up its arms and comes.
        who.Kind == BeastKind.Ghast ? new(who.Id % 2 == 0 ? Act.Fall : Act.Stand, (int)(time * 5 + who.Id)) : _gaits.Of(IdOf(who), who.X, who.Feet, who.Facing, who.Grounded, who.Health <= 0, who.Swing, time);

    private bool IsMoving(Sighting who, double time) => _gaits.SpeedOf(IdOf(who), who.X, who.Feet, time) is var (across, down) && Math.Abs(across) + Math.Abs(down) > 0.6;

    /// <summary>The middle of somebody's feet.</summary>
    private static Vector2 GroundOf(Sighting who, View view) => FootOf(view, who.X, who.Feet);

    /// <summary>To the nearest pixel, of which there are two to a unit.</summary>
    private static Vector2 FootOf(View view, double x, double feet) =>
        new((float)Math.Floor(x * U * View.Fine) / View.Fine - view.Corner.X, (float)Math.Round(feet * U * View.Fine) / View.Fine - view.Corner.Y);

    /// <summary>Whether a column is part of a ruin that the corruption has, or of a hold. All of that is black, whichever pieces of the land are.</summary>
    private static bool HasSiteGone(Journey journey, Lands lands, int x) => lands.Sites.At(journey.Curtain.At(x), x) is { } site && site.IsAtDepth((int)journey.Body.Feet, 90) && lands.HasGone(site);

    /// <summary>Vendors wait where they are, and look round now and then.</summary>
    private void DrawVendor(Sighting who, VendorKind trade, float clarity, View view, double time) =>
        DrawPerson(view, Cast.Of(trade, who.Looks), new Doing(Act.Stand, (int)(time * 4 + who.Id)), who.X, who.Feet, who.Facing, clarity);

    public static Color VendorColour(VendorKind trade) => trade switch
    {
        VendorKind.Cryptographer => new Color(126, 92, 196),
        VendorKind.Prospector => new Color(196, 142, 62),
        VendorKind.Trapper => new Color(142, 92, 62),
        VendorKind.Gardener => new Color(84, 148, 78),
        VendorKind.Appraiser => new Color(60, 150, 140),
        VendorKind.Salesman => new Color(190, 150, 50),
        _ => new Color(84, 142, 176),
    };

    private readonly Gaits _gaits = new();

    /// <summary>Drawn after the dark is, so that it is what you see first.</summary>
    private void DrawEye(Sighting who, float clarity, View view, double time)
    {
        if (who.Kind is not { } kind) return;
        // It never burns quite as bright from one moment to the next.
        var flicker = clarity * (0.8f + 0.2f * MathF.Sin((float)time * 7 + who.Id));
        var (ink, foot) = (Color.White * flicker, GroundOf(who, view));
        if (Cast.Of(who) is var (guise, _))
        {
            if (who.Health <= 0) return;
            var doing = DoingOf(who, time);
            if (who.IsCorrupted) _people.DrawTainted(guise, doing.Act, doing.Frame, foot, who.Facing, ink, shines: true);
            // A ghast is a light of a kind, all of it, though not much of one.
            if (kind == BeastKind.Ghast) _people.Draw(guise, doing.Act, doing.Frame, foot, who.Facing, ink * 0.4f);
            if (Cast.EyesOf(kind) is { } eyes) _people.DrawEyes(guise.Looks, doing.Act, doing.Frame, foot, who.Facing, eyes * flicker);
        }
        else if (Herds.Has(kind)) _herds.Draw(who, _gaits.SpeedOf(IdOf(who), who.X, who.Feet, time).Across, foot, ink, time, shines: true);
        else _menagerie.Draw(_batch, who, Menagerie.FrameOf(who, IsMoving(who, time), time), foot, ink, shines: true);
        if (who.IsCorrupted || kind == BeastKind.Ghast) DrawMotes(who, (int)(TallOf(who) * U), clarity, view, time);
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
    private static double TallOf(Sighting who) => who.IsBundle ? 1 : who.Kind is { } kind ? Bestiary.Of(kind).Build.Height : Build.Person.Height;

    private void Label(Sighting who, float clarity, View view, bool isTeammate, bool hasName)
    {
        var head = PlaceOf(view, who.X, who.Feet - TallOf(who));
        // Over the bar, if there is one.
        if (who.Kind is null && hasName) _tags.Say(head, who.Vendor is not null ? 19 : who.Health is < 1 and > 0 ? 15 : 11, who.Name, (isTeammate ? Pen.Good : who.Vendor is null ? Pen.Ink : Pen.Lit) * clarity);
        if (who.Kind == BeastKind.BanditChief && hasName) _tags.Say(head, 15, Words.Of(BeastKind.BanditChief), Pen.Bad * clarity);
        if (who.Vendor is { } trade && hasName) _tags.Say(head, 11, Words.Of(trade), Pen.Quiet * clarity);
        if (who.Health is < 1 and > 0) _tags.Show(head, who.Health, clarity);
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

    private void DrawPerson(View view, in Guise guise, Doing doing, double x, double feet, int facing, float alpha, bool isStung = false)
    {
        var foot = FootOf(view, x, feet);
        _people.Draw(guise, doing.Act, doing.Frame, foot, facing, (isStung ? Hurt : Color.White) * alpha);
        if (guise.Worn.IsHoldingCard && doing.Act is not (Act.Die or Act.Strike)) _people.DrawCard(guise.Looks, foot, facing, alpha);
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

    private void Put(View view, Rectangle from, int x, int row, Color ink) =>
        _batch.Draw(_sheet.Texture, new Vector2(x * U - view.Corner.X, row * U - view.Corner.Y), from, ink);

    private void Lay(View view, Rectangle from, int x, int row, Color ink) =>
        _batch.Draw(_art.Texture, new Vector2(x * U - view.Corner.X, row * U - view.Corner.Y), from, ink, 0, Vector2.Zero, Art.Scale, SpriteEffects.None, 0);

    private static Vector2 MiddleOf(View view, int x, int row) => new(x * U + U / 2 - view.Corner.X, row * U + U / 2 - view.Corner.Y);
}

file static class Sightings
{
    /// <summary>One of the players, and not a beast, a vendor or what somebody dropped.</summary>
    public static bool IsPerson(this Sighting who) => who is { Kind: null, Vendor: null, IsBundle: false };
}
