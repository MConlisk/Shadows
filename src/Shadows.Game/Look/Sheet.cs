using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Game.Look;

/// <summary>All the art in the game, painted into one texture at start. Most of it is grey, to be tinted by a dimension.</summary>
internal sealed class Sheet : IDisposable
{
    public const int Unit = 8;
    public const int CrownWide = 48, CrownTall = 40;
    public const int FigureWide = 12, FigureTall = 22;
    private const int Size = 256;

    private readonly Color[] _ink = new Color[Size * Size];

    public Sheet(GraphicsDevice device)
    {
        PaintTiles();
        PaintCrowns();
        PaintFigure();
        PaintBeasts();
        for (var y = 0; y < 64; y++) Set(200, 160 + y, Color.White * (y / 63f));
        for (var y = 0; y < 8; y++) for (var x = 0; x < 8; x++) Set(208 + x, 160 + y, Color.White);
        for (var y = 0; y < 24; y++)
            for (var x = 0; x < 24; x++)
                if ((x - 11.5f) * (x - 11.5f) + (y - 11.5f) * (y - 11.5f) < 132) Set(224 + x, 160 + y, Color.White);
        Texture = new Texture2D(device, Size, Size);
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
    public static Rectangle Lamp => Cell(13, 1);
    /// <summary>A blade lying flat, its handle to the left.</summary>
    public static Rectangle Blade => new(112, 8, 16, 5);
    public static Rectangle Trunk(uint roll) => Cell(16 + (int)(roll & 1), 0);
    public static Rectangle Sod(uint roll) => Cell(18 + (int)(roll & 3), 0);
    public static Rectangle Tuft(uint roll) => Cell(22 + (int)(roll & 3), 0);
    public static Rectangle Ore(uint roll) => Cell((int)(roll & 3), 1);
    public static Rectangle Glint(uint roll) => Cell(4 + (int)(roll & 3), 1);
    public static Rectangle Cracks(double share) => Cell(8 + Math.Clamp((int)(share * 4), 0, 3), 1);

    public static Rectangle Crown(int kind, uint roll) => new(kind * CrownWide, 64 + (int)(roll & 1) * CrownTall, CrownWide, CrownTall);

    /// <summary>Frames: 0 stand, 1 to 4 walk, 5 leap. The cloak is its own layer, so everyone can wear their own colour.</summary>
    public static Rectangle Figure(int frame, bool cloak) => new(frame * 16, 160 + (cloak ? 32 : 0), FigureWide, FigureTall);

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
        _ => new Color(190, 120, 255),
    };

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

        string[] blade = ["....g...........", "bbbbgssssssssss.", "dbdbgsssssssssss", "bbbbgSSSSSSSSSS.", "....g..........."];
        for (var y = 0; y < blade.Length; y++)
            for (var x = 0; x < blade[y].Length; x++)
                if (blade[y][x] != '.') Set(Blade.X + x, Blade.Y + y, blade[y][x] switch { 'b' => new Color(110, 78, 52), 'd' => new Color(80, 54, 38), 'g' => new Color(214, 176, 90), 's' => new Color(236, 242, 250), _ => new Color(150, 160, 182) });

        static bool Speck(int x, int y, int n) => y >= 0 && ((x - 2 - n % 2) * (x - 2 - n % 2) + (y - 2) * (y - 2) < 3 || (x - 5) * (x - 5) + (y - 5 + n / 2) * (y - 5 + n / 2) < 3);
    }

    /// <summary>Oak, pine, bare, cap, crystal. The foot of the trunk's top is at the middle, 8 up from the bottom.</summary>
    private void PaintCrowns()
    {
        for (var v = 0; v < 2; v++)
        {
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

                    void Put(int kind, float shade) => Set(kind * CrownWide + x, 64 + v * CrownTall + y, Grey(shade));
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
        static float Shade(float v) => v > 0.2f ? 1f : v > -0.05f ? 0.84f : v > -0.3f ? 0.68f : 0.52f;
    }

    private void PaintFigure()
    {
        const string top =
            "....cccc....|...cccccc...|..cccccccc..|..ccddsssc..|..cddsskks..|..cddsssss..|..ccddsss...|...ccccc....|" +
            "..cccccc....|.cccccccc...|.ccccccccc..|.cddcccddcc.|.cddcccddccy|.cdccccdc.yy|.cdbbbbbd.yy|.cccccccdc.y|.cccccccccc.|.cdccdccdcc.|";
        string[] legs =
        [
            "..ppp.ppp...|..ppp.ppp...|..pp...pp...|..pp...pp...|..bbb..bbb..|..bbb..bbb..",
            "...pppppp...|..ppp..ppp..|.ppp....pp..|.pp.....ppp.|bbb......bb.|bb.......bbb",
            "...ppppp....|...pppppp...|...pp..pp...|..bbb..pp...|..b....bbb..|.......bbb..",
            "...pppp.....|....pppp....|....pppp....|....pp.pp...|....bbb.bb..|....bbbb....",
            "...ppppp....|..ppp.ppp...|..pp...pp...|..pp...bbb..|..bbb...b...|..bbb.......",
            "..ppp.pppp..|.ppp....ppp.|.pp.....bbb.|bbb.....bb..|bb..........|............",
        ];
        for (var frame = 0; frame < legs.Length; frame++)
        {
            var rows = (top + legs[frame]).Split('|');
            for (var y = 0; y < rows.Length; y++)
                for (var x = 0; x < rows[y].Length; x++)
                {
                    var (ink, cloak) = rows[y][x] switch
                    {
                        'c' => (Grey(1f), true),
                        'd' => (Grey(0.66f), true),
                        's' => (new Color(222, 176, 142), false),
                        'k' => (new Color(40, 30, 40), false),
                        'b' => (new Color(74, 50, 38), false),
                        'p' => (new Color(62, 58, 78), false),
                        'y' => (new Color(255, 220, 130), false),
                        _ => (Color.Transparent, false),
                    };
                    if (ink.A > 0) Set(frame * 16 + x, 160 + (cloak ? 32 : 0) + y, ink);
                }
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
