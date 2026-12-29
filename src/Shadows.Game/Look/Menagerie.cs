using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Play;

namespace Shadows.Game.Look;

/// <summary>
/// The small animals, each in a few coats and once more as the corruption leaves it, and the dead that guard ruins. All face
/// east, with their feet along the bottom. Of everything there is a second picture with only what shines, to be drawn over the dark.
/// </summary>
internal sealed class Menagerie : IDisposable
{
    /// <summary>Coats that each of the small ones comes in. The one after the last is what is left of it once the corruption has it.</summary>
    private const int Coats = 4;
    /// <summary>Room round every picture, for thorns.</summary>
    private const int Margin = 4;
    private const int Size = 256;

    /// <param name="Eye">Where its eyes are, in the first of its frames.</param>
    private sealed record Portrait(int Wide, int Tall, string[][] Frames, Rectangle Eye, Taint.Thorn[] Thorns, Func<char, int, Color> Ink, int Coats = 1);

    private static readonly Color Dead = new(18, 12, 28), Ember = new(150, 255, 130);

    private static readonly Color[][] Furs =
    [
        [new(150, 112, 78), new(186, 146, 106), new(104, 76, 56)], [new(134, 132, 140), new(172, 170, 178), new(92, 90, 102)],
        [new(214, 208, 200), new(242, 238, 230), new(162, 154, 152)], [new(192, 158, 104), new(222, 192, 138), new(138, 108, 72)],
    ];
    private static readonly Color[][] Feathers =
    [
        [new(74, 122, 178), new(226, 206, 176), new(48, 80, 134)], [new(186, 74, 62), new(232, 204, 176), new(124, 44, 48)],
        [new(208, 168, 66), new(244, 232, 180), new(134, 100, 50)], [new(112, 108, 118), new(208, 202, 196), new(72, 68, 82)],
    ];
    private static readonly Color[][] Wings =
    [
        [new(232, 132, 48), new(255, 206, 110), new(60, 40, 40)], [new(86, 132, 226), new(174, 212, 255), new(40, 40, 66)],
        [new(236, 210, 84), new(255, 246, 176), new(74, 60, 40)], [new(216, 120, 176), new(255, 214, 236), new(66, 40, 60)],
    ];

    private static readonly Dictionary<BeastKind, Portrait> Portraits = new()
    {
        [BeastKind.Rabbit] = new(12, 11,
            [
                ["......aa.a..", ".....aAa.a..", "......aAaa..", ".......aaaa.", "..aaa..aaea.", ".aaaaaaaaaan", "aaAAAaaaaaa.", "waAAAAaaaw..", "waAAAAaaww..", ".aaAAaawww..", ".dddd.ddd..."],
                ["............", ".....aa.....", ".....aAaa...", "......aAaa..", ".......aaaa.", "...aaaaaaea.", "..aAAAaaaaan", "waAAAAaaaa..", "waAAaa.aadd.", "ddaa.....dd.", "dd.........."],
            ],
            new(9, 4, 1, 1), [new(3, 7, -0.6f, -1, 4), new(5, 7, -0.3f, -1, 4), new(1, 8, -1, -0.6f, 3), new(9, 6, 0.6f, 0.9f, 2)], Fur, Coats),
        [BeastKind.Mouse] = new(11, 6,
            [
                [".......nn..", "...aaaanna.", "..aAAAaaea.", "t.aaaaaaaan", "t.aaaaaaaa.", ".tdd...dd.."],
                [".......nn..", "...aaaanna.", ".taAAAaaea.", "t.aaaaaaaan", "..aaaaaaaa.", "..d.dd.d.dd"],
            ],
            new(8, 2, 1, 1), [new(3, 3, -0.6f, -1, 3), new(5, 3, -0.2f, -1, 4), new(2, 4, -1, -0.5f, 2)], Fur, Coats),
        // Down, and then with its wings up and with them down.
        [BeastKind.Bird] = new(12, 10,
            [
                ["............", "............", ".......aaa..", "......aaeann", "..aaaaaaaan.", ".aaddddaAA..", "adddddaAAA..", "aa..aAAAA...", ".....k.k....", "....kk.kk..."],
                ["...dd.......", "...ddd......", "....dddaaa..", "....dddaeann", "a..aadaaaan.", "aaaaaaaAAA..", ".aaaaaAAA...", "....aAA.....", "............", "............"],
                ["............", "............", ".......aaa..", ".......aeann", "a..aaaaaaan.", "aaaadddAAA..", ".aaadddAA...", "....dddA....", "....dd......", "....d......."],
            ],
            new(8, 3, 1, 1), [new(2, 5, -0.8f, -1, 4), new(5, 5, -0.5f, -1, 4), new(8, 3, -0.3f, -1, 3), new(9, 6, 0.8f, 0.8f, 2)],
            (mark, coat) => mark switch { 'a' => Feathers[coat][0], 'A' => Feathers[coat][1], 'd' => Feathers[coat][2], 'n' => new(238, 168, 64), 'k' => new(150, 98, 60), _ => Dead }, Coats),
        [BeastKind.Butterfly] = new(9, 6,
            [
                [".aa...aa.", ".aAa.aAa.", ".aaAkAaa.", "..aakaa..", "..aAkAa..", "...a.a..."],
                ["....aa...", "...aAa...", "...aAak..", "....aak..", "...aAk...", "....a...."],
            ],
            new(4, 1, 1, 1), [new(2, 1, -1, -1, 3), new(6, 1, 1, -1, 3), new(3, 4, -0.8f, 1, 2), new(5, 4, 0.8f, 1, 2)],
            (mark, coat) => mark switch { 'a' => Wings[coat][0], 'A' => Wings[coat][1], _ => Wings[coat][2] }, Coats),
        // Its frames are those that people have: standing, four to walk with, and a leap.
        [BeastKind.Skeleton] = new(16, 24,
            [
                Bones(0, ".....wwwwww.....", ".....wg..wg.....", ".....wg..wg.....", ".....gg..gg.....", ".....wg..wg.....", ".....wg..wg.....", ".....www.www...."),
                Bones(0, ".....wwwwww.....", "....wg....wg....", "...wg......wg...", "...gg......gg...", "..wg........wg..", "..w.........wg..", "..ww........www."),
                Bones(1, ".....wwwwww.....", ".....wg..wg.....", "......wg..wg....", "......gg...gg...", ".....wg....w....", "....wg.....ww...", "....www........."),
                Bones(0, ".....wwwwww.....", "......wgwg......", "......wgwg......", "......gggg......", "......wgwg......", ".....ww.wg......", "........www....."),
                Bones(1, ".....wwwwww.....", ".....wg..wg.....", "....wg..wg......", "...gg...gg......", "....w....wg.....", "...ww....wg.....", ".........www...."),
                Bones(0, ".....wwwwww.....", "....wg...wg.....", "...wg.....wg....", "..gg......gg....", "..wg.......w....", "..ww.......ww...", "................"),
            ],
            default, [], (mark, _) => mark switch { 'w' => new(232, 226, 206), 'g' => new(182, 174, 152), 'c' => new(70, 50, 96), 'C' => new(100, 74, 130), 'e' => Ember, _ => Dead }),
        [BeastKind.Ghast] = new(20, 25,
            [
                [.. Shroud, "......mMMMMMMm......", ".....mMMMMmMMm......", ".....mMMm.mMMm......", "....mMMm...mMm......", "....mm......mm......", "...m........m......."],
                [.. Shroud, ".....mMMMMMMm.......", ".....mMMmMMMMm......", "....mMMm.mMMMm......", "....mMm...mMMMm.....", ".....m......mMm.....", ".............mm....."],
            ],
            default, [], (mark, _) => mark switch { 'M' => new(172, 184, 232), 'm' => new(108, 104, 184), 'c' => new(222, 230, 255), 'e' => Ember, 'o' => new(70, 176, 84), _ => Dead }),
    };

    private static string[] Shroud =>
    [
        "......mmmmmm........", "....mmMMMMMMmm......", "...mMMMMMMMMMMm.....", "...mMMkkkkkkkMMm....", "..mMMkkkkkkkkkMm....", "..mMMkkeekkeekMm....", "..mMMkkeekkeekMm....", "..mMMkkkkkkkkkMm....", "..mMMmkkkooookMm....",
        "...mMMkkkooookm.....", "...mMMMmkkookm......", "..mMMMMMMmmmmmm.....", ".mMMMMMMMMMMMMMmm...", ".mMMmMMMMMMMmMMMMMmm", ".mMm.mMMMMMm..mmMMMm", ".mMm.mMMMMMm.....c.c", "..mMmmMMMMMm........", "..c.cmMMMMMMm.......", "......mMMMMMm.......",
    ];

    /// <summary>Where the first picture of each of them is.</summary>
    private static readonly (Dictionary<BeastKind, Point> Places, int Deep) Pages = Lay();

    private readonly Texture2D _pictures, _shine;

    public Menagerie(GraphicsDevice device)
    {
        var (all, bright) = (new Color[Size * Pages.Deep], new Color[Size * Pages.Deep]);
        foreach (var (kind, who) in Portraits)
            for (var coat = 0; coat < who.Coats + (who.Coats > 1 ? 1 : 0); coat++)
                for (var frame = 0; frame < who.Frames.Length; frame++)
                {
                    var from = From(kind, frame, coat);
                    var isLost = coat == who.Coats;
                    var (ink, shine) = (new Color[from.Width * from.Height], new Color[from.Width * from.Height]);
                    for (var y = 0; y < who.Tall; y++)
                        for (var x = 0; x < who.Wide; x++)
                            if (who.Frames[frame][y][x] is not '.' and var mark)
                            {
                                var n = (y + Margin) * from.Width + x + Margin;
                                ink[n] = who.Ink(mark, isLost ? 0 : coat);
                                // A ghast is a light of a kind, all of it, though not much of one.
                                shine[n] = mark == 'e' && who.Coats == 1 ? ink[n] : kind == BeastKind.Ghast && mark is 'M' or 'm' or 'c' or 'o' ? ink[n] * 0.4f : default;
                            }
                    if (isLost) (ink, shine) = Taint.Of(ink, from.Width, (uint)kind, 2, [.. who.Thorns.Select(t => t with { X = t.X + Margin, Y = t.Y + Margin })], who.Eye with { X = who.Eye.X + Margin, Y = EyeRow(who, frame) + Margin });
                    for (var n = 0; n < ink.Length; n++) (all[At(n)], bright[At(n)]) = (ink[n], shine[n]);

                    int At(int n) => (from.Y + n / from.Width) * Size + from.X + n % from.Width;
                }
        (_pictures, _shine) = (new Texture2D(device, Size, Pages.Deep), new Texture2D(device, Size, Pages.Deep));
        _pictures.SetData(all);
        _shine.SetData(bright);
    }

    /// <summary>Whether this is where pictures of them are.</summary>
    public static bool Has(BeastKind kind) => Portraits.ContainsKey(kind);

    /// <summary>How tall one of them is, in pixels.</summary>
    public static int TallOf(BeastKind kind) => Portraits[kind].Tall;

    /// <summary>Which frame one of them is in.</summary>
    /// <param name="isMoving">It has gone somewhere in the last moment.</param>
    public static int FrameOf(Sighting who, bool isMoving, double time) => who.Kind switch
    {
        BeastKind.Bird => who.Grounded && !isMoving ? 0 : 1 + ((int)(time * 11 + who.Id) & 1),
        BeastKind.Butterfly => (int)(time * 9 + who.Id * 0.4) & 1,
        BeastKind.Ghast => (int)(time * 3 + who.Id) & 1,
        BeastKind.Skeleton => !who.Grounded ? 5 : isMoving ? 1 + (int)((who.X * 0.9 % 4 + 4) % 4) : 0,
        BeastKind.Rabbit => who.Grounded ? 0 : 1,
        _ => isMoving ? (int)Math.Floor(who.X * 3) & 1 : 0,
    };

    /// <param name="ground">The middle of its feet.</param>
    /// <param name="shines">Only what shines of it.</param>
    public void Draw(SpriteBatch batch, Sighting who, int frame, Vector2 ground, Color ink, bool shines = false)
    {
        var kind = who.Kind!.Value;
        var from = From(kind, frame, Portraits[kind].Coats is > 1 and var coats ? who.IsCorrupted ? coats : who.Id % coats : 0);
        batch.Draw(shines ? _shine : _pictures, ground - new Vector2(from.Width / 2, from.Height - Margin), from, ink, 0, Vector2.Zero, 1, who.Facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
    }

    public void Dispose()
    {
        _pictures.Dispose();
        _shine.Dispose();
    }

    private static Color Fur(char mark, int coat) => mark switch
    {
        'a' => Furs[coat][0], 'A' => Furs[coat][1], 'd' => Furs[coat][2], 'w' => new(244, 240, 232), 'n' => new(224, 150, 146), 't' => new(196, 138, 130), _ => Dead,
    };

    /// <summary>All of a skeleton but its legs, which are different in every frame. It rises a little in the middle of each step.</summary>
    private static string[] Bones(int lift, params string[] legs)
    {
        string[] body =
        [
            "................", "................", ".....wwwwww.....", "....wwwwwwww....", "....wwwwwwww....", "....wwwkkwkk....", "....gwwkewke....", "....ggwwwkww....", ".....gwkwkw.....", "......ggggg.....",
            "...CC..gg.......", "...CCwwwwwww....", "...cgwwwwwg.w...", "...w..kggk..ww..", "...w.gwwwwg..ww.", "...g..kggk......", "....c.cwwc......",
        ];
        return lift == 0 ? [.. body, .. legs] : [.. body.Skip(1), "......cwwcc.....", .. legs];
    }

    /// <summary>The row of its eye, which goes up and down from frame to frame.</summary>
    private static int EyeRow(Portrait who, int frame) => Array.FindIndex(who.Frames[frame], row => row.Contains('e')) is >= 0 and var row ? row : who.Eye.Y;

    private static Rectangle From(BeastKind kind, int frame, int coat)
    {
        var (who, at) = (Portraits[kind], Pages.Places[kind]);
        var (wide, tall) = (who.Wide + 2 * Margin, who.Tall + 2 * Margin);
        var nth = coat * who.Frames.Length + frame;
        var across = Size / wide;
        return new(at.X + nth % across * wide, at.Y + nth / across * tall, wide, tall);
    }

    /// <summary>Gives every kind as many whole rows as it takes.</summary>
    private static (Dictionary<BeastKind, Point> Places, int Deep) Lay()
    {
        var (places, deep) = (new Dictionary<BeastKind, Point>(), 0);
        foreach (var (kind, who) in Portraits)
        {
            places[kind] = new(0, deep);
            var (across, count) = (Size / (who.Wide + 2 * Margin), who.Frames.Length * (who.Coats > 1 ? who.Coats + 1 : 1));
            deep += (count + across - 1) / across * (who.Tall + 2 * Margin);
        }
        return (places, deep);
    }
}
