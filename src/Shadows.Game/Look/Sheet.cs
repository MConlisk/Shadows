using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Game.Look;

/// <summary>All the art in the game, painted into one texture at start. Most of it is grey, to be tinted by a dimension.</summary>
internal sealed class Sheet : IDisposable
{
    public const int Unit = 8;
    public const int CrownWide = 48, CrownTall = 40;
    public const int SignSize = 12;
    private const int Size = 256, Deep = 336;
    /// <summary>Where the first few kinds of crown are, and where the rest of them are.</summary>
    private const int CrownsAt = 64, MoreCrownsAt = 256, CrownsAcross = 5;

    private readonly Color[] _ink = new Color[Size * Deep];

    public Sheet(GraphicsDevice device)
    {
        PaintTiles();
        PaintCrowns();
        PaintBeasts();
        PaintThings();
        PaintParts();
        PaintEngines();
        for (var y = 0; y < 64; y++) Set(200, 160 + y, Color.White * (y / 63f));
        for (var y = 0; y < 8; y++) for (var x = 0; x < 8; x++) Set(208 + x, 160 + y, Color.White);
        for (var y = 0; y < 24; y++)
            for (var x = 0; x < 24; x++)
                if ((x - 11.5f) * (x - 11.5f) + (y - 11.5f) * (y - 11.5f) < 132) Set(224 + x, 160 + y, Color.White);
        PaintSigns();
        Texture = new Texture2D(device, Size, Deep);
        Texture.SetData(_ink);
    }

    public Texture2D Texture { get; }
    public static Rectangle White => new(210, 162, 2, 2);
    /// <summary>Clear at the top, white at the bottom.</summary>
    public static Rectangle Fade => new(200, 160, 1, 64);
    public static Rectangle Disc => new(224, 160, 24, 24);

    public static Rectangle Rock(uint roll) => Cell(0 + (int)(roll & 3), 0);
    public static Rectangle Earth(uint roll) => Cell(4 + (int)(roll & 3), 0);
    public static Rectangle Sand(uint roll) => Cell(8 + (int)(roll & 3), 0);
    public static Rectangle Bedrock(uint roll) => Cell(12 + (int)(roll & 1), 0);
    public static Rectangle Planks(int row) => Cell(14 + (row & 1), 0);
    public static Rectangle ClaimStone => Cell(12, 1);
    public static Rectangle Lamp(bool lit) => lit ? Cell(13, 1) : Cell(14, 1);
    public static Rectangle Ladder => Cell(16, 1);
    public static Rectangle Door(bool open) => Cell(open ? 18 : 17, 1);
    public static Rectangle Brick(bool bound) => Cell(bound ? 20 : 19, 1);
    public static Rectangle Glass => Cell(21, 1);
    /// <summary>In greys, to be tinted.</summary>
    public static Rectangle OldStone(uint roll) => Cell(22 + (int)(roll & 3) % 3, 1);
    public static Rectangle OldBrick(uint roll) => Cell(25 + (int)(roll & 1), 1);
    /// <summary>A trap that is waiting. Each can be told from the stone around it, by whoever looks.</summary>
    public static Rectangle Trap(Tile kind) => Cell(27 + (kind - Tile.Spikes), 1);
    public static Rectangle LooseStone => Trap(Tile.LooseStone);
    public static Rectangle Spikes => Cell(31, 1);
    public static Rectangle Boulder => Cell(15, 1);

    public static Rectangle Platform => Cell(0, 7);
    public static Rectangle Cart => Cell(1, 7);
    /// <summary>Wall track, from the middle of a square up to its edge. Turned, it goes any way.</summary>
    public static Rectangle TrackArm => Cell(2, 7);
    public static Rectangle TrackHub => Cell(3, 7);
    /// <summary>The middle of a wall rotator, which whatever is on it doesn't cover.</summary>
    public static Rectangle Pin => new(Cell(6, 7).X + 2, Cell(6, 7).Y + 2, 4, 4);

    /// <summary>A part as it is on a wall, and on the belt. Track is drawn on a wall in pieces, to run on from what is beside it.</summary>
    public static Rectangle Of(Part part, bool isOn) => part switch
    {
        Part.Wire => new(32, 144, 16, 16),
        Part.WallTrack => Cell(4, 7),
        Part.GroundTrack => Cell(5, 7),
        Part.WallRotator => Cell(6, 7),
        Part.FloorRotator => Cell(7, 7),
        Part.WallSpinner => Cell(12, 7),
        Part.FloorSpinner => Cell(13, 7),
        Part.Button => Cell(isOn ? 9 : 8, 7),
        Part.BackWall => Cell(11, 7),
        _ => Cell(10, 7),
    };

    /// <summary>Whatever makes power, or takes it from the wind. It stands on one square, and is as wide and as tall as two.</summary>
    public static Rectangle Engine(Part part) => new(64 + (part - Part.Burner) * 16, 144, 16, 16);

    /// <summary>What goes round on one of those, if anything does, and where the middle of it is.</summary>
    public static (Rectangle From, Vector2 Hub)? Rotor(Part part) => part switch
    {
        Part.WindGenerator => (new(144, 144, 16, 16), new(8, 7)),
        Part.WaterWheel => (new(160, 144, 16, 16), new(8, 8)),
        Part.Grinder => (new(176, 144, 16, 16), new(8, 9)),
        _ => null,
    };

    /// <summary>What shines in a button that is in, and in the eye of a detector: gold for anyone, green for friends, red for strangers, violet for beasts.</summary>
    public static Color LensOf(Part part) => part switch
    {
        Part.Button or Part.FriendDetector => new Color(130, 240, 150),
        Part.StrangerDetector => new Color(255, 96, 84),
        Part.BeastDetector => new Color(206, 130, 255),
        _ => new Color(255, 214, 110),
    };

    /// <summary>Gear is painted in two layers: a haft, and a head in greys to be tinted with whatever it is made of.</summary>
    public static Rectangle Tool(Gear gear, bool head) => gear == Gear.Cutter ? new(head ? 16 : 0, 144, 16, 16) : new((int)gear * 16 + (head ? 0 : 128), 216, 16, 16);
    /// <summary>A sword or a spear lying flat, its handle to the left, for swinging.</summary>
    public static Rectangle Blade(bool spear, bool head) => spear ? new(head ? 60 : 32, 44, 26, 5) : new(head ? 16 : 0, 44, 16, 5);
    public static Rectangle Good(Good good) => good >= Core.Play.Good.Fiber ? new(good == Core.Play.Good.Bone ? 192 : 48, 144, 16, 16) : new((int)good * 16, 232, 16, 16);
    /// <summary>Stands on one square and is a little wider than it. The trim shows how far it has been upgraded.</summary>
    public static Rectangle Bench(Station station, bool trim) => new(48 + ((int)station - 1) * 16 + (trim ? 80 : 0), 232, 16, 12);
    public static Rectangle Bundle => new(208, 232, 14, 10);
    /// <summary>A double chest is a little taller than its squares, and is drawn a half at a time.</summary>
    public static Rectangle Chest(Tile chest) => chest == Tile.Chest ? new(48, 247, Unit, Unit) : new(chest == Tile.ChestWest ? 64 : 72, 246, Unit, 9);
    /// <summary>In greys, to be tinted: the hand like a face, and the sleeve like clothes.</summary>
    public static Rectangle Hand(bool fist, bool sleeve) => new((fist ? 16 : 0) + (sleeve ? 32 : 0), 160, 16, 16);

    public static Rectangle Trunk(byte kind, uint roll) => kind == Trees.Cactus ? Cell(2 * CrownWide / Unit + (int)(roll & 1), MoreCrownsAt / Unit) : Cell(16 + (int)(roll & 1), 0);
    public static Rectangle Sod(uint roll) => Cell(18 + (int)(roll & 3), 0);
    public static Rectangle Tuft(uint roll) => Cell(22 + (int)(roll & 3), 0);
    public static Rectangle Ore(uint roll) => Cell((int)(roll & 3), 1);
    public static Rectangle Glint(uint roll) => Cell(4 + (int)(roll & 3), 1);
    public static Rectangle Cracks(double share) => Cell(8 + Math.Clamp((int)(share * 4), 0, 3), 1);

    public static Rectangle Crown(int kind, uint roll) => new(kind % CrownsAcross * CrownWide, (kind < CrownsAcross ? CrownsAt : MoreCrownsAt) + (int)(roll & 1) * CrownTall, CrownWide, CrownTall);

    /// <summary>A small picture, in greys, of whatever one of the settings of the world decides. It is all that is ever shown of them.</summary>
    public static Rectangle Sign(Dial dial) => new(Size - DimensionId.Dials * SignSize + (int)dial * SignSize, MoreCrownsAt, SignSize, SignSize);

    /// <summary>Frames: 0 and 1. All face east, with their feet along the bottom.</summary>
    public static Rectangle Beast(BeastKind kind, int frame)
    {
        var (x, wide, tall) = kind switch
        {
            BeastKind.Tusker => (0, 26, 16),
            BeastKind.Skitter => (52, 16, 9),
            BeastKind.Lampmoth => (84, 20, 12),
            BeastKind.Gloamhound => (124, 24, 14),
            _ => (172, 16, 25),
        };
        return new(x + frame * wide, 18, wide, tall);
    }

    /// <summary>Where a beast's eye is on its picture, and what it looks like in the dark.</summary>
    public static (int X, int Y, int Wide, Color Glow) Eye(BeastKind kind) => kind switch
    {
        BeastKind.Tusker => (20, 6, 1, new Color(255, 110, 70)),
        BeastKind.Skitter => (13, 4, 2, new Color(255, 220, 110)),
        BeastKind.Lampmoth => (8, 5, 2, new Color(255, 240, 190)),
        BeastKind.Gloamhound => (18, 3, 2, new Color(190, 236, 255)),
        _ => (6, 2, 4, new Color(170, 255, 205)),
    };

    public static Color OreColour(Tile ore) => ore switch
    {
        Tile.Coal => new Color(38, 38, 44),
        Tile.Copper => new Color(222, 124, 62),
        Tile.Iron => new Color(216, 184, 160),
        Tile.Silver => new Color(224, 234, 246),
        Tile.Gold => new Color(255, 208, 64),
        // As green as the lightning that made it.
        Tile.Umbrite => new Color(52, 206, 92),
        _ => new Color(190, 120, 255),
    };

    public static Color ColourOf(Grade grade)
    {
        var plain = grade switch
        {
            Grade.Wood => new Color(178, 128, 80),
            Grade.Stone or Grade.EnhancedStone => new Color(152, 154, 164),
            Grade.Hide or Grade.EnhancedHide => new Color(158, 108, 72),
            Grade.Copper or Grade.EnhancedCopper => new Color(226, 128, 70),
            Grade.Iron or Grade.EnhancedIron => new Color(190, 198, 212),
            Grade.Silver or Grade.EnhancedSilver => new Color(232, 242, 255),
            Grade.Gold or Grade.EnhancedGold => new Color(255, 206, 66),
            Grade.Umbrite or Grade.EnhancedUmbrite => new Color(74, 200, 104),
            _ => new Color(196, 126, 255),
        };
        return grade.Making().Enhanced ? Color.Lerp(plain, new Color(176, 236, 255), 0.4f) : plain;
    }

    public void Dispose() => Texture.Dispose();

    private static Rectangle Cell(int x, int y) => new(x * Unit, y * Unit, Unit, Unit);

    private void Set(int x, int y, Color c) => _ink[y * Size + x] = c;

    private static Color Grey(float v) => new(v, v, v);

    private static float Roll(int x, int y, int z = 0) => Noise.Unit(0x5EED, x, y, z);

    private void Fill(int cell, int cellRow, Func<int, int, Color?> at)
    {
        for (var y = 0; y < Unit; y++)
            for (var x = 0; x < Unit; x++)
                if (at(x, y) is { } c) Set(cell * Unit + x, cellRow * Unit + y, c);
    }

    private void PaintTiles()
    {
        for (var v = 0; v < 4; v++)
        {
            var n = v;
            Fill(n, 0, (x, y) => Grey(0.86f + 0.1f * MathF.Round(Roll(x / 3 + n * 9, y / 2, 1) * 2) / 2 - (Roll(x + n * 9, y, 2) > 0.93f ? 0.2f : 0)));
            Fill(4 + n, 0, (x, y) => Grey(0.9f - (Roll(x + n * 9, y, 3) > 0.86f ? 0.16f : 0) + (Roll(x + n * 9, y, 4) > 0.92f ? 0.1f : 0)));
            Fill(8 + n, 0, (x, y) => Grey(0.94f - (Roll(x + n * 9, y, 5) > 0.88f ? 0.08f : 0)));
            Fill(18 + n, 0, (x, y) => y < 3 + (Roll(x + n * 9, 0, 6) > 0.5f ? 1 : 0) ? Grey(y == 0 ? 1.0f : 0.86f) : null);
            Fill(22 + n, 0, (x, y) => Roll(x + n * 9, 0, 7) is var r && r > 0.45f && y >= 8 - (int)((r - 0.45f) * 9) ? Grey(0.8f + 0.2f * (8 - y) / 5f) : null);
            Fill(n, 1, (x, y) => Speck(x, y, n) ? Color.White : null);
            Fill(4 + n, 1, (x, y) => Speck(x, y, n) && !Speck(x, y - 1, n) ? Color.White : null);
            Fill(8 + n, 1, (x, y) => (Math.Abs(x - y) < 1 || Math.Abs(x + y - 7) < 1 || (n > 1 && (x == 4 || y == 3))) && Math.Max(Math.Abs(x - 3.5f), Math.Abs(y - 3.5f)) < n + 1.2f ? Color.Black * 0.55f : null);
        }
        for (var v = 0; v < 2; v++)
        {
            var n = v;
            Fill(12 + n, 0, (x, y) => Grey(0.13f + 0.1f * Roll(x / 2 + n * 9, y / 2, 8)));
            Fill(14 + n, 0, (x, y) => y == 7 || x == (n == 0 ? 7 : 3) ? new Color(104, 70, 42) : y == 0 ? new Color(196, 146, 92) : new Color(170, 122, 74));
            Fill(16 + n, 0, (x, y) => x is < 2 or > 5 ? null : x == 2 ? new Color(134, 100, 72) : x == 5 ? new Color(74, 52, 40) : Roll(x + n * 9, y / 2, 9) > 0.6f ? new Color(88, 62, 46) : new Color(108, 78, 56));
        }

        // A dressed stone with a keyhole of light in it.
        string[] stone = [".gggggg.", "gLLLLLLg", "gLLyyLLd", "gLyyyyLd", "gLLyyLLd", "gLLyyLLd", "gLLLLLLd", ".dddddd."];
        Fill(12, 1, (x, y) => stone[y][x] switch
        {
            'g' => new Color(150, 156, 178), 'L' => new Color(112, 118, 142), 'd' => new Color(74, 78, 100), 'y' => new Color(255, 226, 140), _ => null,
        });

        string[] lamp = ["...dd...", "...dd...", "..dddd..", ".dyyyyd.", ".dywwyd.", ".dyyyyd.", "..dddd..", "........"];
        Fill(13, 1, (x, y) => lamp[y][x] switch { 'd' => new Color(86, 70, 58), 'y' => new Color(255, 204, 104), 'w' => new Color(255, 246, 214), _ => null });
        Fill(14, 1, (x, y) => lamp[y][x] switch { 'd' => new Color(86, 70, 58), 'y' => new Color(94, 98, 116), 'w' => new Color(136, 142, 160), _ => null });

        var (haft, dark) = (new Color(150, 106, 64), new Color(94, 64, 42));
        Fill(16, 1, (x, y) => x is 1 or 6 ? haft : y is 1 or 5 && x is > 1 and < 6 ? haft : y is 2 or 6 && x is > 1 and < 6 ? dark : null);
        Fill(17, 1, (x, y) => x is 0 or 7 ? dark : x == 5 && y == 4 ? new Color(236, 196, 96) : x == 3 ? new Color(122, 84, 50) : new Color(164, 116, 70));
        Fill(18, 1, (x, y) => x == 0 ? dark : x == 1 ? haft : null);
        Color? Bricks(int x, int y) => y is 3 or 7 || x == (y < 3 ? 7 : 3) ? new Color(118, 86, 78) : y is 0 or 4 ? new Color(196, 112, 88) : new Color(172, 92, 74);
        Fill(19, 1, Bricks);
        Fill(20, 1, (x, y) => x is 1 or 6 ? (y is 1 or 5 ? new Color(226, 232, 240) : new Color(138, 146, 160)) : Bricks(x, y));
        Fill(21, 1, (x, y) => x + y is 5 or 6 && x > 0 && y > 0 ? Color.White * 0.62f : new Color(170, 214, 236) * 0.26f);

        // Great blocks, dressed by somebody who meant them to stay. One in three or so has a mark cut in it.
        for (var v = 0; v < 3; v++)
        {
            var n = v;
            Fill(22 + n, 1, (x, y) => Grey(x == 7 || y == 7 ? 0.46f : x == 0 || y == 0 ? 1f : n == 2 && Math.Abs(x - 3) + Math.Abs(y - 3) == 2 ? 0.58f : 0.8f - (Roll(x + n * 9, y, 11) > 0.84f ? 0.12f : 0)));
        }
        Color? OldBricks(int x, int y, int n) => Roll(x / 2 + n * 9, y / 2, 12) > 0.9f ? new Color(84, 104, 66) : y is 3 or 7 || x == ((y < 3) == (n == 0) ? 7 : 3) ? new Color(74, 68, 72) : y is 0 or 4 ? new Color(150, 124, 114) : Roll(x + n * 9, y, 13) > 0.85f ? new Color(104, 86, 84) : new Color(128, 104, 98);
        Fill(25, 1, (x, y) => OldBricks(x, y, 0));
        Fill(26, 1, (x, y) => OldBricks(x, y, 1));
        string[][] traps =
        [
            ["LkLkLkLL", "gkgkgkgd", "gdgdgdgd", "ggggggyd", "ggggggyd", "gggggggd", "gggggggd", "dddddddd"],
            ["LLLLLLLL", "Lggyyggd", "LgykkygD", "LykkkkyD", "LykkkkyD", "LgykkygD", "Lggyyggd", "dddddddd"],
            ["kRkRkRkR", "LkLkLkLk", "gRrRrRrd", "gkkkkkkd", "gggggggd", "gygggygd", "gggggggd", "dddddddd"],
            ["kLLLkLLk", "LggkgggD", "gggkkggd", "ggkggkgd", "gkgggkgd", "ggggkggd", "kggkgggk", ".kd.kdk."],
        ];
        for (var n = 0; n < traps.Length; n++)
        {
            var rows = traps[n];
            Fill(27 + n, 1, (x, y) => rows[y][x] switch
            {
                'L' => new Color(168, 168, 180), 'g' => new Color(128, 128, 142), 'd' or 'D' => new Color(78, 78, 92), 'k' => new Color(30, 28, 36), 'y' => new Color(196, 142, 74), 'R' => new Color(120, 74, 60), 'r' => new Color(74, 46, 42), _ => null,
            });
        }
        string[] spikes = [".w..w..w", ".w..w..w", ".wS.wS.w", ".wS.wS.w", "swSswSsw", "swSswSsw", "swSswSsw", "swSswSsw"];
        Fill(31, 1, (x, y) => spikes[y][x] switch { 'w' => new Color(236, 240, 248), 's' => new Color(178, 184, 198), 'S' => new Color(112, 116, 134), _ => null });
        string[] boulder = ["..LLL...", ".LLggg..", "LLgggggd", "LggkgggD", "Lgggggdd", "gggkggdd", ".gggddd.", "..dddd.."];
        Fill(15, 1, (x, y) => boulder[y][x] switch { 'L' => new Color(176, 174, 182), 'g' => new Color(132, 130, 142), 'd' or 'D' => new Color(84, 82, 96), 'k' => new Color(62, 60, 72), _ => null });

        static bool Speck(int x, int y, int n) => y >= 0 && ((x - 2 - n % 2) * (x - 2 - n % 2) + (y - 2) * (y - 2) < 3 || (x - 5) * (x - 5) + (y - 5 + n / 2) * (y - 5 + n / 2) < 3);
    }

    /// <summary>All of the <see cref="Trees"/>. The foot of the trunk's top is at the middle, 8 up from the bottom.</summary>
    private void PaintCrowns()
    {
        for (var v = 0; v < 2; v++)
        {
            var n = v;
            Fill(2 * CrownWide / Unit + n, MoreCrownsAt / Unit, (x, y) => x is < 1 or > 6 ? null : Rib(x, y, n));
            for (var y = 0; y < CrownTall; y++)
                for (var x = 0; x < CrownWide; x++)
                {
                    var (dx, dy) = (x - 23.5f, y - 20f);
                    var bump = (Roll(x / 3, y / 3, 20 + v) - 0.5f) * 0.42f;
                    var speck = Roll(x / 2, y / 2, 30 + v);

                    var oak = MathF.Min(Blob(dx, dy, 0, -3, 15, 13), MathF.Min(Blob(dx, dy, -11 + v * 2, 4, 10, 8), Blob(dx, dy, 11 - v, 3, 11, 9))) + bump;
                    if (oak < 1) Put(0, Shade(-dx * 0.012f - dy * 0.03f + (speck - 0.5f) * 0.35f));

                    var tier = (y + v * 3) % 11 / 11f;
                    var pine = Math.Abs(dx) - ((y - 1) * 0.2f + tier * (4 + y * 0.12f));
                    if (y is > 0 and < 37 && pine + bump * 4 < 0) Put(1, Shade(0.25f - tier * 0.6f - dx * 0.015f + (speck - 0.5f) * 0.2f));

                    var (cap, top) = (13 + v * 3, 14 - v * 2);
                    if (y >= top && y < top + 12 && dx * dx / (cap * cap) + (y - top - 12f) * (y - top - 12f) / 144f < 1)
                        Put(3, Roll(x / 4, y / 3, 40 + v) > 0.8f && y < top + 9 ? 1f : y >= top + 10 ? 0.45f : Shade(-dx * 0.02f - (y - top - 6) * 0.04f));

                    for (var s = 0; s < 5; s++)
                    {
                        var (lean, tall) = ((s - 2) * (0.42f + v * 0.06f), 30 - Math.Abs(s - 2) * 7 - (s + v) % 2 * 4);
                        var up = 33 - y;
                        if (up < 0 || up > tall) continue;
                        var off = dx - lean * up;
                        var half = up > tall - 5 ? (tall - up) * 0.6f : 2.6f;
                        if (Math.Abs(off) < half) Put(4, off < -0.4f ? 1f : off < 1 ? 0.78f : 0.55f);
                    }

                    // A stem, and two arms that bend up out of it, one higher than the other.
                    var (low, high) = (27 - v * 4, 21 + v * 3);
                    if (Post(23.5f, 13 - v, 40, 3)) Set(Trees.Cactus, Rib(x - 20, y, v));
                    else if (Post(14.5f, low - 11, low + 2, 2.2f) || (y >= low - 2 && y < low + 2 && x is > 13 and < 21)) Set(Trees.Cactus, Rib(x - 11, y, v));
                    else if (Post(32.5f, high - 13, high + 2, 2.2f) || (y >= high - 2 && y < high + 2 && x is > 26 and < 34)) Set(Trees.Cactus, Rib(x - 29, y, v));

                    // A low dome, with long strands hanging out of it nearly to the ground.
                    var strand = Roll(x / 2, 0, 60 + v);
                    if (Blob(dx, dy, 0, -6, 18, 10) + bump * 0.7f < 1) Put(Trees.Willow, Shade(-dx * 0.01f - (dy + 4) * 0.035f + (speck - 0.5f) * 0.35f));
                    else if (Math.Abs(dx) < 20 && strand > 0.22f && y > 12 + Math.Abs(dx) * 0.2f && y < 21 + strand * 18 - Math.Abs(dx) * 0.12f) Put(Trees.Willow, Shade((x % 2 == 0 ? 0.1f : -0.2f) - (y - 18) * 0.012f + (Roll(x, y / 3, 70 + v) - 0.5f) * 0.4f));

                    bool Post(float middle, float top, float foot, float half) => y < foot && y >= top && Math.Abs(x - middle) <= (y - top < 1.5f ? half - 1 : half);

                    void Put(int kind, float shade) => Set(kind, Grey(shade));

                    void Set(int kind, Color ink) => this.Set(Crown(kind, (uint)v).X + x, Crown(kind, (uint)v).Y + y, ink);
                }
            Branch(v, 23.5f, 33, -MathF.PI / 2, 12, 4);
        }

        void Branch(int v, float x, float y, float way, float length, int thick)
        {
            for (var t = 0f; t < length; t += 0.5f)
            {
                var (px, py) = ((int)(x + MathF.Cos(way) * t), (int)(y + MathF.Sin(way) * t));
                for (var w = 0; w < Math.Max(1, thick - 1); w++)
                    if (px + w is >= 0 and < CrownWide && py is >= 0 and < CrownTall) Set(2 * CrownWide + px + w, 64 + v * CrownTall + py, Grey(w == 0 ? 0.95f : 0.65f));
            }
            if (thick <= 0) return;
            var (ex, ey) = (x + MathF.Cos(way) * length, y + MathF.Sin(way) * length);
            var turn = 0.42f + 0.3f * Roll((int)ex, (int)ey, 50 + v);
            Branch(v, ex, ey, way - turn, length * 0.72f, thick - 1);
            Branch(v, ex, ey, way + turn * 0.9f, length * 0.68f, thick - 1);
        }

        static float Blob(float dx, float dy, float cx, float cy, float rx, float ry) => MathF.Sqrt((dx - cx) * (dx - cx) / (rx * rx) + (dy - cy) * (dy - cy) / (ry * ry));
        // Ribs run up it, with a thorn on them here and there.
        static Color Rib(int x, int y, int v) => Grey((x + 6) % 3 == 1 ? Roll(x, y, 80 + v) > 0.8f ? 1f : 0.9f : (x + 6) % 3 == 2 ? 0.82f : 0.62f);
        static float Shade(float v) => v > 0.2f ? 1f : v > -0.05f ? 0.84f : v > -0.3f ? 0.68f : 0.52f;
    }

    /// <summary>Sun, cloud, grass, a tree, a wood, hills, cliffs, a cave, water, earth, stone and ore.</summary>
    private void PaintSigns()
    {
        string[][] signs =
        [
            [".....w", ".w...w...w", "..w.....w", "....www", "...wwwww", "ww.wwwww.ww", "...wwwww", "....www", "..w.....w", ".w...w...w", ".....w"],
            ["", "", "....www", "...wwwww", ".wwwwwwwww", "wwwwwwwwwww", "gggggggggg", "", "..www..ww", ".gggggggggg"],
            ["", ".....w", ".....w...w", ".w...w..ww", ".ww..w..w", "..w.ww.ww", "..ww.w.w..w", "w..w.www.ww", "ww.w.ww.ww", ".w.wwww.w", ".ggggggggg"],
            ["....www", "..wwwwww", ".wwwwwwwww", ".wwwwwwwww", "..gwwwwwg", "...ggggg", ".....g", ".....g", ".....g", "....ggg"],
            ["..w......w", ".www....www", ".www.ww.www", "wwwwwwwwwwww", "gwgwwwwwwgwg", ".g.wwwwww.g", ".g..gwwg..g", ".g...gg...g", ".g...gg...g", "gggggggggggg"],
            ["", "", "", "....ww", "...wwww", "..wwwwww..w", ".wwwwwwwwwww", "wwwwwwwwwwww", "gggggggggggg", "gggggggggggg"],
            ["", "...w", "..www....w", "..www...ww", ".wwwww..www", ".wwwww.wwww", "wwwwww.wwwww", "wwgwwwwwwwgw", "wgggwwwwwggg", "gggggggggggg"],
            ["", "...wwwwww", "..wwwwwwww", ".wwwggggwww", ".wwg....gww", "wwg......gww", "wwg......gww", "wwg......gww", "wwg......gww", "wwg......gww"],
            [".....w", ".....w", "....www", "....www", "...wwwww", "..wwwwwww", "..wwwwwww", "..wwwwwgw", "...wwwgw", "....www"],
            ["", "", "wwwwwwwwwwww", "gggggggggggg", "gg.ggggg.ggg", "gggggggggggg", "ggggg.gggggg", "g.ggggggg.gg", "gggggggggggg"],
            ["", "", "....wwww", "...wwwwww", "..wwwwwwwg", ".wwwwwwwggg", ".wwwwwwgggg", "wwwwwwwggggg", "gwwwwwgggggg", ".gggggggggg"],
            ["", "...wwwwww", "..wwwggwww", ".wwwggggwww", "wwwggggggwww", ".wwwggggwww", "..wwwggwww", "...wwwwww", "....wwww", ".....ww"],
        ];
        for (var n = 0; n < signs.Length; n++)
        {
            var place = Sign((Dial)n);
            for (var y = 0; y < signs[n].Length; y++)
                for (var x = 0; x < signs[n][y].Length; x++)
                    if (signs[n][y][x] != '.') Set(place.X + x, place.Y + y, Grey(signs[n][y][x] == 'w' ? 1 : 0.68f));
        }
    }

    /// <summary>Everything made at a bench, the benches, and what goes into it all.</summary>
    private void PaintThings()
    {
        string[][] gear =
        [
            ["", ".....wwwwww", "....wggggggww", ".....kkkk.ggw", ".........bbgw", "........bbdgw", ".......bbd.ggw", "......bbd..kgw", ".....bbd...kgw", "....bbd....kgw", "...bbd.....kg", "..bbd......k", ".bbd", ".bd"],
            ["", "......www", ".....wwggw", "....wwgggbb", "....wggggbbd", "....wgggbbdgw", "....kggbbdggw", ".....kbbd.gk", ".....bbd..k", "....bbd", "...bbd", "..bbd", ".bbd", ".bd"],
            ["", ".........wwww", "........wwggww", "........wggggw", "........wggggk", "........kgggk", ".......bbkkk", "......bbd", ".....bbd", "....bbd", "...bbd", "..bbd", ".bbd", ".bd"],
            ["", "............www", "...........wwgw", "..........wwgk", ".........wwgk", "........wwgk", ".......wwgk", "......wwgk", "..bb.wwgk", "..bbbwgk", "...bbbk", "...dbbb", "..bbdbbb", ".bbd..bb", ".bd"],
            ["", "............www", "..........wwwgw", "..........wwggw", "..........wggk", ".........bbkk", "........bbd", ".......bbd", "......bbd", ".....bbd", "....bbd", "...bbd", "..bbd", ".bbd", ".bd"],
            ["", "", ".....wwwwww", "....wwwwgggw", "...wwwwggggkk", "...wwwggggggk", "...wwwggggggk", "...wwwkkkkkgk", "...wwk.....kk", "...wgk.....kk", "...wgk.....kk", "...wgk.....kk", "...kk.......k"],
            ["", "", "..www......ggg", ".wwwww....ggggk", ".wwwwwwwggggggk", ".wwwwwwggggggkk", ".ww.wwwggggk.gk", ".ww.wwwggggk.gk", "....wwwggggk", "....wwwggggk", "....wwwggggk", "....wwwgggkk", "....wwggggkk", "....kkkkkkkk"],
            ["", "", "", "..www.....www", "..wwg.....wwg", "..wwg.....wwg", "..wwg.....wwg", "..wwg.....wwg", "..wwgg....wwgg", "..wwgggk..wwgggk", "..wggggk..wggggk", "..kkkkkk..kkkkkk"],
            ["", "......w...g", ".....ww...gg", ".....wwg.ggk", ".....wwg.ggk", "......wwggk", ".......wgk", "......bkkb", ".....bbdddb", "....bbd..bbd", "...bbd....bbd", "...bbd....bbd", "...bbd....bbd", "....bbd..bbd", ".....bd..bd"],
        ];
        for (var n = 0; n < gear.Length; n++) Layered(Tool((Gear)n, true), Tool((Gear)n, false), gear[n]);
        Layered(Blade(false, true), Blade(false, false), ["....b", "bbbbbwwwwwwwwww", "dbdbbwwwwwwwwwww", "bbbbbggggggggggg", "....b"]);
        Layered(Blade(true, true), Blade(true, false), ["...................wwww", "bbbbbbbbbbbbbbbbbbbwwwwww", "bbbbbbbbbbbbbbbbbbbwwwwwww", "dddddddddddddddddddgggggg", "...................gggg"]);

        string[][] goods =
        [
            ["", "..o........oo", "..ooo....oooo", "...ooooooooo", "...oOOOOOOoo", "..ooOOOOOOOoo", ".oooOOOOOOOooo", "..ooOOOOOOOoo", "..ooOOOOOOOo", "..oooOOOOOoo", ".oooooooooooo", ".ooo.....oooo", "..o........oo"],
            ["", "", "......pppp", "....ppPPPPpp", "...pPPqPPqPPp", "..pPPPqPPqPPPp", "..pPPqPPPPqPPp", "..pPPqPPPPqPPp", "..pPqPPPPPPqPp", "...pqPPPPPPqp", "....pppppppp", ".....q....q"],
            ["", ".....y", "..........y", "...y...yy", "......yzzy...y", ".....yzzzzy", "....yzzwwzzy", "...yzzwwwwzzy", "..yyzzzwwzzzyy", ".yyyyzzzzzzyyyy"],
            ["....F....F", "..F.fF..F..f.F", "...fF.f.Ff.fFf", "...fF.ffF.ffF", "....fFfFf.fF", "....ffFffFf", ".....fFfFf", ".....oOOOo", ".....ooooo", ".....fFfFf", "....fFffFff", "....fF.fF.ff", "...fF..fF..ff", "...f...f....f"],
            ["", "..........xx", ".........xxxx", ".........xxxxx", "........xxxxX", ".......xxxXX", "......xxxX", ".....xxxX", "....xxxX", "..xxxxX", ".xxxxX", ".xxxxX", "..xxxX", "...XX"],
        ];
        for (var n = 0; n < goods.Length; n++) Plain(Good((Good)n), goods[n]);

        string[][] benches =
        [
            ["", ".....dd", "..tt.dd...ttt", "bbbbbbbbbbbbbbbb", "bBBBBBBBBBBBBBBb", "dddddddddddddddd", ".tt..........tt", ".bd..........bd", ".bd..bbbbbb..bd", ".bd..bBBBBd..bd", ".bd..dddddd..bd", ".tt..........tt"],
            ["..kkk", "..kKk.....tttttt", "..kKk....tttttt", ".kkKkk.....tt", ".kKKKk....tttt", "kkkkkkkkkkkkkkkk", "kKKyyKKkKKKKKKKk", "kKyzzyKkbbbbbbbk", "kKyzzyKkbBBBBBbk", "kKKyyKKkbbbbbbbk", "kKKKKKKkbd...bdk", "kkkkkkkkbd...bdk"],
            ["...........t..t", "..kkkk.....t..t", ".kKKKKk....t..t", "kKKKKKKk..bbbbbb", "kKKttKKk...t..t", "kKKttKKk...t..t", "kKKKKKKk..bbbbbb", ".kKKKKk....d..d", "bbbbbbbbbbbbbbbb", "dddddddddddddddd", ".bd.bd....bd.bd", ".bd.bd....bd.bd"],
            ["....tttt", "...tttttt", "...tt..tt", "..tttttttt..bbbb", ".tttttttttt.bBBb", ".tt.tttt.tt.bBBb", ".tt.tttt.tt.bbbb", "....tttt.....bd", "....tttt.....bd", ".....bd......bd", ".....bd..bbbbbbb", "...bbbbbbddddddd"],
            ["", ".....tttttttt", ".....ttttttttbb", "bbbbbbbbbbbbbbbb", "bBBBBBBBBBBBBBBb", "dddddddddddddddd", "..bd..rrrr..bd", "..bd..rRrR..bd", ".bbd.rrrrrr.bbd", ".bd..rRrrRr..bd", "bbd.rrrrrrrr.bbd", "bd..rRrrrRrr..bd"],
        ];
        for (var n = 0; n < benches.Length; n++)
        {
            Plain(Bench((Station)(n + 1), false), benches[n]);
            Plain(Bench((Station)(n + 1), true), [.. benches[n].Select(row => new string([.. row.Select(c => c == 't' ? 'T' : '.')]))]);
        }
        Plain(Bundle, [".....oo.oo", "......oo", ".....oyyo", "....oOOOOo", "...oOOOOOOo", "..oOOOOOOOOo", ".oOOOOOOOOOOo", ".oOOOOOOOOOOo", ".ooOOOOOOOOoo", "..oooooooooo"]);

        Plain(Chest(Tile.Chest), [".dddddd.", "dBBBBBBd", "dbbbbbbd", "dddyyddd", "dbbyybbd", "dBbbbbBd", "dbbbbbbd", "dddddddd"]);
        Plain(Chest(Tile.ChestWest), [".dddddddddddddd.", "dBBBBBBBBBBBBBBd", "dBbbbbbbbbbbbbBd", "dbbbbbbbbbbbbbbd", "ddddddyyyydddddd", "dbbbbbyzzybbbbbd", "dBbbbbbyybbbbbBd", "dbbbbbbbbbbbbbbd", "dddddddddddddddd"]);

        string[][] hands =
        [
            ["", ".....ss.ss", "....ss.ss.ss", "....ss.ss.ss", "....ss.ss.ss.s", "....sssssssss", ".s..sssssssss", ".ss.sssssssss", "..sssssssssss", "...ssssssssss", "....ssssssss", ".....CCCCCC", ".....cccccc", ".....cccccc"],
            ["", "", "....ssssssss", "...ssdssdssds", "...ssdssdssds", "...ssdssdssds", "..sssssssssss", "..sssdddsssss", "...ssssssssss", "....ssssssss", ".....CCCCCC", ".....cccccc", ".....cccccc"],
        ];
        foreach (var fist in new[] { false, true })
            Each(hands[fist ? 1 : 0], (x, y, mark) => Set(Hand(fist, mark is 'c' or 'C').X + x, Hand(fist, false).Y + y, Grey(mark is 's' or 'c' ? 1 : 0.6f)));

        void Layered(Rectangle head, Rectangle haft, string[] rows) => Each(rows, (x, y, mark) =>
        {
            if (mark is 'b' or 'd') Set(haft.X + x, haft.Y + y, mark == 'b' ? new Color(142, 100, 62) : new Color(92, 64, 44));
            else Set(head.X + x, head.Y + y, Grey(mark switch { 'w' => 1f, 'g' => 0.8f, _ => 0.56f }));
        });

        void Plain(Rectangle place, string[] rows) => Each(rows, (x, y, mark) =>
        {
            if (mark != 't') Set(place.X + x, place.Y + y, mark switch
            {
                'b' => new Color(142, 100, 62), 'B' => new Color(180, 132, 84), 'd' => new Color(92, 64, 44), 'k' => new Color(70, 70, 82), 'K' => new Color(126, 126, 140),
                'o' => new Color(120, 82, 56), 'O' => new Color(172, 124, 84), 'p' => new Color(74, 68, 96), 'P' => new Color(132, 124, 160), 'q' => new Color(96, 88, 122),
                'f' => new Color(92, 128, 66), 'F' => new Color(158, 192, 106), 'r' => new Color(172, 92, 74), 'R' => new Color(204, 124, 100), 'y' => new Color(255, 176, 72), 'z' => new Color(255, 226, 140), 'x' => new Color(236, 230, 212), 'X' => new Color(176, 168, 146),
                _ => Color.White,
            });
        });

        static void Each(string[] rows, Action<int, int, char> at)
        {
            for (var y = 0; y < rows.Length; y++) for (var x = 0; x < rows[y].Length; x++) if (rows[y][x] != '.') at(x, y, rows[y][x]);
        }
    }

    /// <summary>The parts of buildings that work, in iron and brass, and what runs on them.</summary>
    private void PaintParts()
    {
        string[][] parts =
        [
            ["ssssssss", "SSSSSSSS", "BBBbBBBb", "bbbbbbbb", "dddddddd", "kSSkkSSk", "SkkSSkkS", "kkkkkkkk"],
            ["sSSSSSSk", "kBBbBBbk", "kbbbbbbk", "kBBbBBbk", "kddddddk", "kkkkkkkk", ".sSk.sSk", ".Skk.Skk"],
            ["..skkS..", "..skkS..", "..skkS..", "..skkS.."],
            ["", "", "..sssS..", "..syyS..", "..syyS..", "..SSSS.."],
            ["..skkS..", "..skkS..", "..sssS..", "..syyS..", "..syyS..", "..SSSS..", "..skkS..", "..skkS.."],
            ["", "", "ssssssss", "SSSSSSSS", ".bd..bd.", ".bd..bd.", ".dd..dd."],
            ["..kkkk..", ".ksssSk.", "kskkkkSk", "kskyykSk", "kskyykSk", "kSkkkkSk", ".kSSSSk.", "..kkkk.."],
            ["", "...yy...", "...yy...", "...sS...", "..ksSk..", ".kssSSk.", "ksssSSSk", "kkkkkkkk"],
            ["", ".ssssss.", ".sRRRRS.", ".sRrrrS.", ".sRrrrS.", ".srrrrS.", ".SSSSSS."],
            ["", ".SSSSSS.", ".SkkkkS.", ".SkggkS.", ".SkggkS.", ".SkkkkS.", ".SSSSSS."],
            ["", "..ssss..", ".sSkkSS.", ".sk..kS.", ".sk..kS.", ".SSkkSS.", "..SSSS..", "...kk..."],
            [],
            // Spinners are rotators with brass arrows going round them.
            ["..yyyk..", ".ksssyk.", "kskkkyyy", "kskyykyk", "kykyykSk", "yyykkkSk", ".kySSSk.", "..kyyy.."],
            ["", ".y....y.", "yyyssyyy", ".y.sS.y.", "..ksSk..", ".kssSSk.", "ksssSSSk", "kkkkkkkk"],
        ];
        for (var n = 0; n < parts.Length; n++)
        {
            var rows = parts[n];
            Fill(n, 7, (x, y) => y >= rows.Length || x >= rows[y].Length ? null : rows[y][x] switch
            {
                's' => new Color(196, 202, 214), 'S' => new Color(134, 140, 158), 'k' => new Color(58, 60, 76), 'y' => new Color(240, 200, 104),
                'B' => new Color(196, 146, 92), 'b' => new Color(164, 116, 70), 'd' => new Color(104, 70, 42), 'R' => new Color(236, 104, 88), 'r' => new Color(190, 66, 60), 'g' => new Color(130, 240, 150), _ => null,
            });
        }
        // The wall itself is drawn as the inside of a house is. This is what it looks like in the hand.
        Fill(11, 7, (x, y) => y is 0 or 7 || x is 0 or 7 ? new Color(74, 62, 62) : x is 3 or 4 && y is 3 or 4 || x is 2 or 5 ? new Color(92, 78, 76) : new Color(128, 110, 104));

        // A coil of wire, wound round and round, with its end hanging loose.
        for (var y = 0; y < 16; y++)
            for (var x = 0; x < 16; x++)
            {
                var out2 = MathF.Sqrt((x - 7.5f) * (x - 7.5f) + (y - 7f) * (y - 7f) * 1.25f);
                var isEnd = x is 12 or 13 && y is > 9 and < 15 && x == 12 + y / 13;
                if (out2 is > 2.9f and < 6.9f || isEnd) Set(Of(Part.Wire, false).X + x, Of(Part.Wire, false).Y + y, isEnd ? new Color(222, 124, 62) : out2 is < 3.5f or > 6.3f ? new Color(120, 58, 34) : ((x - y + 32) % 3) switch { 0 => new Color(255, 178, 118), 1 => new Color(222, 124, 62), _ => new Color(160, 80, 42) });
            }
    }

    /// <summary>A coal burner, a wind generator, a solar panel, a water wheel and a grinder, and apart from them whatever goes round.</summary>
    private void PaintEngines()
    {
        string[][] engines =
        [
            ["..........ksSk", "..........kSSk", "..........ksSk", "..........kSSk", ".kkkkkkkkkkkkkk", ".kssssssssssssk", ".kSSSSSSSSSSSSk", ".kCCcCCCcCCCcCk", ".kckkkkkkcccccc", ".kCkeeeekCCyyCk", ".kckeeeekccyyck", ".kCkeeeekCCCcCk", ".kckkkkkkcccccc", ".kCCcCCCcCCCcCk", ".kkkkkkkkkkkkkk", ".kk..........kk"],
            ["", "", "", "", "", "", "......kSSk", "......kSSk", "......ksSk", ".......sS", ".......sS", ".......sS", ".......sS", "......ssSS", "......ssSS", "....kkkkkkkk"],
            ["", "", "", "....kkkkkkkkkkkk", "...kNnkNnnkNnnk", "...knnknnnknnnk", "..kkkkkkkkkkkk", "..kNnnkNnnkNnk", "..knnnknnnknnk", ".kkkkkkkkkkkk", ".kNnkNnnkNnnk", ".kkkkkkkkkkkk", ".......sS", ".......sS", "......ssSS", "....kkkkkkkk"],
            ["", "", "", "", "", "", "......kyyk", "......yyyy", "......yyyy", "......kyyk", "......dBbd", "......dBbd", "......dBbd", "......dBbd", ".....dBBbbd", "...dddddddddd"],
            ["", ".dddddddddddddd", ".dBBBBBBBBBBBBd", "..dBbbbbbbbbBd", "...dBbbbbbbBd", "...kkkkkkkkkk", "..kssssssssssk", "..ksSSSSSSSSSk", "..kSSSSSSSSSSk", "..kSSSSSSSSSSk", "..kSSSSSSSSSSk", "..kSSSSSSSSSSk", "..kkkkkkkkkkkk", "..dBBbbbbbbBBd", "..dd........dd", "..dd........dd"],
        ];
        for (var n = 0; n < engines.Length; n++)
            for (var y = 0; y < engines[n].Length; y++)
                for (var x = 0; x < engines[n][y].Length; x++)
                    if (engines[n][y][x] is not '.' and var mark)
                        Set(Engine((Part)((int)Part.Burner + n)).X + x, Engine((Part)((int)Part.Burner + n)).Y + y, mark switch
                        {
                            's' => new Color(196, 202, 214), 'S' => new Color(134, 140, 158), 'k' => new Color(58, 60, 76), 'y' => new Color(240, 200, 104), 'e' => new Color(28, 24, 30),
                            'B' => new Color(196, 146, 92), 'b' => new Color(164, 116, 70), 'd' => new Color(104, 70, 42), 'C' => new Color(196, 112, 88), 'c' => new Color(142, 82, 70),
                            'N' => new Color(142, 186, 246), _ => new Color(56, 88, 164),
                        });

        Round(Part.WindGenerator, (r, a) => r < 1.8f ? new Color(240, 200, 104) : r < 7.6f && Off(a, 3) * r < 1.1f - r * 0.06f ? r > 6.2f ? new Color(236, 104, 88) : new Color(236, 240, 246) : null);
        Round(Part.WaterWheel, (r, a) => r is > 4.6f and < 6.1f ? new Color(164, 116, 70) : r < 6.1f && Off(a, 4) * r < 0.8f ? new Color(196, 146, 92) : r is >= 6.1f and < 8 && Off(a, 8) * r < 1.1f ? new Color(120, 82, 50) : null);
        Round(Part.Grinder, (r, a) => r < 1.2f ? new Color(240, 200, 104) : r < 4.3f ? Off(a, 5) * r < 0.6f ? new Color(96, 98, 112) : new Color(208, 206, 198) : null);

        // How far round something is from the nearest of so many spokes.
        static float Off(float a, int spokes) => MathF.Abs(MathF.IEEERemainder(a, MathF.Tau / spokes));

        void Round(Part part, Func<float, float, Color?> at)
        {
            var place = Rotor(part)!.Value.From;
            for (var y = 0; y < 16; y++) for (var x = 0; x < 16; x++) if (at(MathF.Sqrt((x - 7.5f) * (x - 7.5f) + (y - 7.5f) * (y - 7.5f)), MathF.Atan2(x - 7.5f, 7.5f - y)) is { } c) Set(place.X + x, place.Y + y, c);
        }
    }

    private void PaintBeasts()
    {
        Paint(BeastKind.Tusker,
            [
                "..........................", ".......kkkkkkkk...........", ".....kkbbbbbbbbkk.........", "....kbbbbbbbbbbbbkkk.k....",
                "...kbbbBBBBBbbbbbbbbkk....", "..kbbbBBBBBBBbbbbbbbbbbk..", ".kbbbbBBBBBBBbbbbbbbebbbk.", "k.bbbbbBBBBBbbbbbbbbbbbbnn",
                "..bbbbbbbbbbbbbbbbbbbbtnnn", "..dbbbbbbbbbbbbbbbbbbttd..", "...ddbbbbbbbbbbbbbddtt....", "....dddddddddddddddd......",
            ],
            ["...ddd.ddd...ddd.ddd......", "...dd...dd...dd...dd......", "...dd...dd...dd...dd......", "...hh...hh...hh...hh......"],
            ["...dddddd.....dddddd......", "..dd...ddd...dd....dd.....", ".dd.....dd..dd......dd....", ".hh......hh.hh.......hh..."],
            c => c switch { 'k' => new Color(52, 38, 36), 'b' => new Color(122, 88, 66), 'B' => new Color(148, 110, 82), 'd' => new Color(82, 58, 48), 'e' => new Color(255, 96, 64), 'n' => new Color(208, 142, 128), 't' => new Color(240, 232, 208), _ => new Color(40, 32, 32) });
        Paint(BeastKind.Skitter,
            ["................", ".....dddddd.....", "...ddgGGGGgdd...", "..dgGGGGGGGGgdd.", ".dgggggggggggede", "..ddddddddddddd."],
            [".l.l..l..l..l.l.", "l..l..l..l..l..l", "l.....l..l.....l"],
            ["..l.l..ll..l.l..", ".l..l..ll..l..l.", ".l...l....l...l."],
            c => c switch { 'd' => new Color(44, 40, 58), 'g' => new Color(96, 88, 118), 'G' => new Color(134, 126, 158), 'e' => new Color(255, 214, 96), _ => new Color(60, 54, 74) });
        Paint(BeastKind.Lampmoth, [],
            ["ww..............ww..", "wWww..........wwWw..", ".wWWww......wwWWw...", "..wWWWw....wWWWw....", "...wWWWwggwWWWw.....", "....wwWgGGgWww......", ".......gGGg.........", ".......gGGg.........", "........gg..........", "........gg..........", "....................", "...................."],
            ["....................", "....................", "....................", "........gg..........", "...wwwwgGGgwwww.....", ".wwWWWWgGGgWWWWww...", "wWWWWw.gGGg.wWWWWw..", "wWWw...gGGg...wWWw..", ".ww.....gg.....ww...", "........gg..........", "....................", "...................."],
            c => c switch { 'w' => new Color(146, 122, 160), 'W' => new Color(214, 196, 224), 'g' => new Color(255, 196, 92), _ => new Color(255, 246, 206) });
        Paint(BeastKind.Gloamhound,
            [
                ".................k..k...", ".................kkkk...", "................kKKKKkk.", "k..............kKKKeKKKk", "kk...kkkkkkkkkkkKKKKKkkk", ".kk.kKKKKKKKKKKKKKKKk...",
                "..kkKKKKKKKKKKKKKKKk....", "...kKKKKKKKKKKKKKKk.....", "...kKKkkkkkkkKKKKk......",
            ],
            ["...kKk.......kKkk.......", "..kKk........kKk........", "..kk..........kk........", "..kk..........kk........", "..kkk.........kkk......."],
            ["..kKKk........kKkk......", ".kKk.kk......kk.kKk.....", "kk....kk....kk....kk....", "k......kk..kk......kk...", "........................"],
            c => c switch { 'k' => new Color(28, 30, 48), 'K' => new Color(62, 68, 98), _ => new Color(190, 236, 255) });
        Paint(BeastKind.Husk,
            [
                "......ssss......", ".....sSSSSs.....", ".....sySSys.....", ".....sSSSSs.....", "......sSSs......", "....ssSSSSss....", "...sSSSSSSSSs...", "..sSSSSSSSSSSs..", "..sSSSyyyySSSs..",
                "..sSsSyYYySsSs..", "..sSsSyYYySsSs..", "..sSs.SyyS.sSs..", "..sSs.SSSS.sSs..", "..sSs.SSSS.sSs..", "..sSs.sSSs.sSs..", "..ss..sSSs..ss..", "..ss..sSSs..ss..", "..sss.SSSS.sss..",
            ],
            ["......SSSS......", ".....sSs.Ss.....", ".....sSs.sSs....", ".....sSs.sSs....", ".....sSs.sSs....", ".....sss.sss....", "....ssss.ssss..."],
            ["......SSSS......", ".....sSssSs.....", "....sSs..sSs....", "....sSs...sSs...", "...sSs....sSs...", "...sss.....sss..", "..ssss.....ssss."],
            c => c switch { 's' => new Color(74, 70, 66), 'S' => new Color(120, 114, 104), 'y' => new Color(150, 255, 190), _ => new Color(226, 255, 236) });

        void Paint(BeastKind kind, string[] body, string[] legs, string[] stride, Func<char, Color> ink)
        {
            for (var frame = 0; frame < 2; frame++)
            {
                var place = Beast(kind, frame);
                string[] rows = [.. body, .. frame == 0 ? legs : stride];
                for (var y = 0; y < place.Height; y++)
                    for (var x = 0; x < rows[y].Length; x++)
                        if (rows[y][x] != '.') Set(place.X + x, place.Y + y, ink(rows[y][x]));
            }
        }
    }
}
