using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Play;

namespace Shadows.Game.Look;

/// <summary>
/// The small animals, each in a few coats and once more as the corruption leaves it. All face east, with their feet along the
/// bottom. Of everything there is a second picture with only what shines, to be drawn over the dark.
/// </summary>
internal sealed class Menagerie : IDisposable
{
    /// <summary>Coats that each of the small ones comes in. The one after the last is what is left of it once the corruption has it.</summary>
    private const int Coats = 4;
    /// <summary>Room round every picture, for thorns.</summary>
    private const int Margin = 6;
    private const int Size = 256;

    /// <param name="Eye">Where its eyes are, in the first of its frames.</param>
    private sealed record Portrait(int Wide, int Tall, string[][] Frames, Rectangle Eye, Taint.Thorn[] Thorns, Func<char, int, Color> Ink, int Coats);

    private static readonly Color Dead = new(18, 12, 28), Outline = new(26, 20, 32);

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
        [BeastKind.Rabbit] = new(20, 16,
            [
                [
                    "...........aa.aa....", "...........aA.aAa...", "...........aAaaAa...", "............aAaAa...", "............aaaaa...", "...........aaaaaaa..", "....aaaaa..aaaaeaa..", "..aaaaaaaa.aaaaaaan.",
                    ".aaaaaaaaaaaaaaaaaw.", ".aaadddaaaaaaaaaww..", "waaddaaaaaaaaaaww...", "wwadaaaaaaaaaaaw....", "wwaaaaaadaaaaaww....", ".aaaaaaadaaaaww.....", ".adddddd.aaaad......", "..aaaaaaa.aaaaa.....",
                ],
                [
                    "............aaa.....", "...........aAAaaa...", "............aaAAaa..", "..............aaaaa.", "....aaaaaa...aaaaeaa", "..aaaaaaaaaaaaaaaaan", ".aaadddaaaaaaaaaaaw.", "waaddaaaaaaaaaaaaw..",
                    "wwadaaaaaaaaaaaww...", ".aaaaaaaaaaaaaww....", ".aaaaaadaaaaww......", "aaaaddd...aaaaa.....", "aadd........aaaaa...", "dd.............dd...", "....................", "....................",
                ],
            ],
            new(15, 6, 1, 1), [new(5, 9, -0.6f, -1, 7), new(9, 9, -0.3f, -1, 7), new(2, 11, -1, -0.6f, 5), new(14, 9, 0.6f, 0.9f, 3)], Fur, Coats),
        [BeastKind.Mouse] = new(16, 8,
            [
                [".........nn.....", ".........nAaa...", "....aaaaaaaaaa..", "n..aaaaaaaaaeaa.", "n.aaddaaaaaaaaan", ".naddaaaaaaaaw..", "..naaaaaaaaww...", "....dd...dd....."],
                [".........nn.....", ".........nAaa...", "nn..aaaaaaaaaa..", "..naaaaaaaaaeaa.", "..naddaaaaaaaaan", "..addaaaaaaaaw..", "...aaaaaaaaww...", "..dd.d...d.dd..."],
            ],
            new(12, 3, 1, 1), [new(5, 4, -0.6f, -1, 5), new(8, 4, -0.2f, -1, 6), new(3, 5, -1, -0.5f, 4)], Fur, Coats),
        // Down, and then with its wings up and with them down.
        [BeastKind.Bird] = new(18, 14,
            [
                [
                    "..................", "..................", "............aaa...", "...........aaaaa..", "...........aaaeann", "....aaaaaaaaaaaann", "..aaaaddddaaaaAA..", ".daaddddddaaAAAA..", "ddddddddddaAAAAA..", "ddd.dddddaAAAAA...", "......aaAAAAAA....", "........k..k......",
                    "........k..k......", "......kkk.kkk.....",
                ],
                [
                    "....ddd...........", "....dddd..........", ".....dddd...aaa...", "......dddd.aaaaa..", "......dddddaaaeann", "d......ddddaaaaann", "ddaaaaaaddaaaaAA..", ".ddaaaaaaaaaaAAA..", "..aaaaaaaaAAAAA...", "....aaaaAAAAAA....", "......AAAAAA......", "..................",
                    "..................", "..................",
                ],
                [
                    "..................", "..................", "............aaa...", "...........aaaaa..", "...........aaaeann", "d..aaaaaaaaaaaaann", "ddaaaaaaaaaaaaAA..", ".ddaaaddddaaaAAA..", "..aaaddddddAAAA...", "....aaddddddAA....", ".......dddddd.....", "........ddddd.....",
                    ".........ddd......", "..................",
                ],
            ],
            new(14, 4, 1, 1), [new(4, 6, -0.8f, -1, 6), new(8, 6, -0.5f, -1, 6), new(12, 4, -0.3f, -1, 5), new(13, 8, 0.8f, 0.8f, 3)],
            (mark, coat) => mark switch { 'a' => Feathers[coat][0], 'A' => Feathers[coat][1], 'd' => Feathers[coat][2], 'n' => new(238, 168, 64), 'k' => new(150, 98, 60), _ => Dead }, Coats),
        [BeastKind.Butterfly] = new(14, 11,
            [
                ["..aa......aa..", ".aaaa....aaaa.", "aaAAaa..aaAAaa", "aaAAAa..aAAAaa", "aaaAAaakaaAAaa", ".aaaaaakaaaaa.", "...aaaakaaaa..", "..aaAaakaaAaa.", "..aAAa.k.aAAa.", "..aaaa...aaaa.", "...aa.....aa.."],
                [".......aaa....", "......aaaaa...", "......aaAAa...", ".....aaAAAa...", ".....aaAAaak..", ".....aaaaak...", "......aaak....", "......aAak....", ".....aAAk.....", ".....aaak.....", "......aa......"],
            ],
            new(7, 4, 1, 1), [new(3, 2, -1, -1, 4), new(10, 2, 1, -1, 4), new(4, 8, -0.8f, 1, 3), new(10, 8, 0.8f, 1, 3)],
            (mark, coat) => mark switch { 'a' => Wings[coat][0], 'A' => Wings[coat][1], _ => Wings[coat][2] }, Coats),
    };

    /// <summary>Where the first picture of each of them is.</summary>
    private static readonly (Dictionary<BeastKind, Point> Places, int Deep) Pages = Lay();

    private readonly Texture2D _pictures, _shine;

    public Menagerie(GraphicsDevice device)
    {
        var (all, bright) = (new Color[Size * Pages.Deep], new Color[Size * Pages.Deep]);
        foreach (var (kind, who) in Portraits)
            for (var coat = 0; coat < who.Coats + 1; coat++)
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
                            }
                    if (isLost) (ink, shine) = Taint.Of(ink, from.Width, (uint)kind, 2, [.. who.Thorns.Select(t => t with { X = t.X + Margin, Y = t.Y + Margin })], EyeOf(who, frame));
                    else Line(ink, from.Width);
                    for (var n = 0; n < ink.Length; n++) (all[At(n)], bright[At(n)]) = (ink[n], shine[n]);

                    int At(int n) => (from.Y + n / from.Width) * Size + from.X + n % from.Width;
                }
        (_pictures, _shine) = (new Texture2D(device, Size, Pages.Deep), new Texture2D(device, Size, Pages.Deep));
        _pictures.SetData(all);
        _shine.SetData(bright);
    }

    /// <summary>Whether this is where pictures of them are.</summary>
    public static bool Has(BeastKind kind) => Portraits.ContainsKey(kind);

    /// <summary>How tall one of them is, in units.</summary>
    public static int TallOf(BeastKind kind) => Portraits[kind].Tall / 2;

    /// <summary>Which frame one of them is in.</summary>
    /// <param name="isMoving">It has gone somewhere in the last moment.</param>
    public static int FrameOf(Sighting who, bool isMoving, double time) => who.Kind switch
    {
        BeastKind.Bird => who.Grounded && !isMoving ? 0 : 1 + ((int)(time * 11 + who.Id) & 1),
        BeastKind.Butterfly => (int)(time * 9 + who.Id * 0.4) & 1,
        BeastKind.Rabbit => who.Grounded ? 0 : 1,
        _ => isMoving ? (int)Math.Floor(who.X * 3) & 1 : 0,
    };

    /// <param name="ground">The middle of its feet.</param>
    /// <param name="shines">Only what shines of it.</param>
    public void Draw(SpriteBatch batch, Sighting who, int frame, Vector2 ground, Color ink, bool shines = false)
    {
        var kind = who.Kind!.Value;
        var from = From(kind, frame, who.IsCorrupted ? Portraits[kind].Coats : who.Id % Portraits[kind].Coats);
        batch.Draw(shines ? _shine : _pictures, ground, from, ink, 0, new Vector2(from.Width / 2, from.Height - Margin), Art.Scale, who.Facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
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

    /// <summary>Its eye goes about with it from frame to frame. Where there isn't one marked, it is where it was in the first.</summary>
    private static Rectangle EyeOf(Portrait who, int frame)
    {
        var row = Array.FindIndex(who.Frames[frame], r => r.Contains('e'));
        return who.Eye with { X = (row < 0 ? who.Eye.X : who.Frames[frame][row].IndexOf('e')) + Margin, Y = (row < 0 ? who.Eye.Y : row) + Margin };
    }

    /// <summary>A dark line round the whole of it, as everybody else has.</summary>
    private static void Line(Color[] ink, int wide)
    {
        int[] inside = [.. Enumerable.Range(0, ink.Length).Where(n => ink[n].A > 0)];
        foreach (var n in inside) foreach (var next in new[] { n - 1, n + 1, n - wide, n + wide }) if (ink[next].A == 0) ink[next] = Outline;
    }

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
            var (across, count) = (Size / (who.Wide + 2 * Margin), who.Frames.Length * (who.Coats + 1));
            deep += (count + across - 1) / across * (who.Tall + 2 * Margin);
        }
        return (places, deep);
    }
}
