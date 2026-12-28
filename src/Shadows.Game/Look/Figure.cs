using Microsoft.Xna.Framework;
using Shadows.Core.Play;

namespace Shadows.Game.Look;

/// <summary>
/// People, painted. Everyone is put together from the same pieces, each dyed with one of their own colours, so there are
/// millions of ways to look and only a few dozen small pictures. All face east, with their feet along the bottom.
/// </summary>
internal static class Figure
{
    public const int Wide = 16, Tall = 24;
    /// <summary>Frames: 0 stand, 1 to 4 walk, 5 leap.</summary>
    public const int Frames = 6;

    /// <summary>What a picture is painted in: a face, or one of the colours somebody chose.</summary>
    private enum Dye { Skin, Hair, Clothes, Trim, Legs }

    /// <summary>
    /// A picture, from some row down. Small letters are in its own dye from light to dark (w g d k), capitals in the trim's (W G D),
    /// s t u are skin, and ~ is a shadow of its own dye over whatever is there.
    /// </summary>
    private sealed record Piece(int Top, params string[] Rows);

    private static readonly Color[] Skins = Colours("f6d7bd e8b993 d9a077 c4875c a56c45 85532f 6e4327 573422 b3bdc9 8fae86 7d9ac4 a98bc6");
    private static readonly Color[] HairColours = Colours("26222b 47301f 86693f 8f3f22 c9682c e0b04e f1dfa0 8d8d97 e9e9ee 2f8f8a 7a55b8 b83253");
    private static readonly Color[] Dyes = Colours("566886 3d4f9c 3d8fae 2f8f7b 4f8a4c 93a23f d9b04a e08a3c c25538 96303a c4637f 7d4a94 5b4636 a98d68 d9d6cb 3a3a48");

    private static readonly Piece Face = new(2,
        ".....ssssss.....",
        "....ssssssss....",
        "....tsssssss....",
        "....tsssssss....",
        "....ttussssss...",
        "....utusssss....",
        ".....uttssst....",
        "......uutt......");
    private static readonly Piece Eye = new(5, ".........ie.....", ".........ie.....");

    private static readonly Piece[] Legs =
    [
        new(17, "....wwwwwww.....", "....www.ggg.....", "....www.ggg.....", "....ww..gg......", "....ww..gg......", "....bbb.BBB.....", "....bbbbBBBB...."),
        new(17, "....wwwwwww.....", "....wwwwggg.....", "...www...ggg....", "...ww.....ggg...", "..www......gg...", "..bbb......BBB..", "..bb........BBB."),
        new(17, "....wwwwwww.....", "....wwwwgg......", ".....wwwggg.....", ".....ww..ggg....", "....bbb...gg....", "....bb....BBB...", "..........BBBB.."),
        new(17, "....wwwwwww.....", ".....wwwgg......", "......wwgg......", "......wwgg......", "......gg.ww.....", ".....BBB.bbb....", ".....BB..bbbb..."),
        new(17, "....wwwwwww.....", "....ggwwww......", "....ggg.www.....", "....gg...ww.....", "...BBB...ww.....", "...BB....bbb....", ".........bbbb..."),
        new(17, "....wwwwwww.....", "...wwwwgggg.....", "..www....ggg....", ".www......gg....", ".bbb......BBB...", ".bb.......BBB...", "................"),
    ];

    private static readonly (Piece? Behind, Piece? Over)[] HairPieces =
    [
        (null, null),
        (null, new(2, ".....wwwwww.....", "....wwwwwwww....", "....gwwww.......", "....gg..........", "....g...........")),
        (null, new(1, ".....wwwwwww....", "....wwwwwwwwww..", "...wwwgwwwwwwg..", "...wwgwwgg..g...", "...wgwwg........", "...ggwg.........", "...ggg..........", "....g...........")),
        (null, new(0, "....wwgwww......", "...wgwwwwgww....", "..wwwwgwwwwgw...", "..gwwwwwgwwww...", "..wwgwwwwgwgw...", "..wwwwgwg.......", "..gwwwwg........", "..gwgwwg........", "...ggwg.........")),
        (new(8, "...gg...........", "...gg...........", "..wgg...........", "..wgg...........", "..wwg...........", "..wgg...........", "...gg...........", "...g............"),
            new(1, ".....wwwwww.....", "....wwwwwwwww...", "...wwwwgwwwww...", "...wwwgwwg.gg...", "...wwgwwg.......", "...wwgwg........", "...wwggg........", "...wwgg.........", "...wwgg.........", "...wwgg.........", "...gwgg.........", "....wg..........", "....gg..........", ".....g..........")),
        (new(3, "..Dww...........", ".gww............", ".wwg............", ".wwg............", ".wgg............", ".wwg............", ".wg.............", ".wg.............", "..g............."),
            new(1, ".....wwwwww.....", "....wwwwwwww....", "...wwwwwwwwg....", "...wwwwgg.......", "....ggg.........", "....g...........")),
        (null, new(1, ".....wwwwww.....", "....wwwwwwwww...", "...wwwwwwwwwg...", "...wwwwwgg......", "...gwwwg........", "...gwwg.........", "....wwg.........", ".....wwg........", ".....gww........", ".....wwg........", ".....gww........", ".....wwg........", "......WG........", "......wg........", ".......g........")),
        (null, new(0, "..www...........", ".wwwwwwwww......", ".wwwgwwwwww.....", ".gwgwwwwwwww....", "..ggwwwwgg......", "....ggg.........", "....g...........")),
        (null, new(0, "......wwwww.....", "....wwwwwwww....", "...wwwwgwwwww...", "...wwwgg........", "..wwwg..........", "..wwg...........", "..wg............", "..g.............")),
    ];

    private static readonly Piece?[] Beards =
    [
        null,
        new(7, ".......~~~~~....", "......~~~~~.....", ".......~~~......"),
        new(7, ".........wwwg...", ".........g......"),
        new(8, "........wwww....", ".........wwg....", "..........g....."),
        new(6, "......g.........", "......wgwwwww...", "......wwwwwwg...", ".......wwwwg....", "........wgg....."),
        new(6, "......g.........", "......wgwwwww...", "......wwwwwwg...", ".......wwwww....", ".......gwwwg....", "........wwwg....", "........gwg.....", ".........wg.....", ".........g......"),
    ];

    /// <summary>With a hood up, none of the hair shows but what hangs down. A hat or a cap covers the top of it.</summary>
    private static readonly (Piece? Picture, int Hides)[] HeadPieces =
    [
        (null, 0),
        (new(0, "......www.......", "....wwwwwww.....", "...wwwwwwwwww...", "...wwwwwddddw...", "..wwwwwd........", "..wwwwd.........", "..gwwwd.........", "..gwwwd.........", "...gwwwd........", "....ggwwwd......"), 24),
        (new(0, "......wwww......", ".....wwwwwg.....", ".....wwwwwg.....", ".....WWWWWG.....", "..wwwwwwwwwwwg..", "...ddddddddddd.."), 5),
        (new(1, ".....wwwwww.....", "....wwwwwwww....", "....wwwwwwwwg...", "....WWWWWWWWGG.."), 4),
        (new(4, "....WWWWWWWG....", "...WGD.........."), 0),
    ];

    private static readonly (Piece? Behind, Piece Over)[] ClothesPieces =
    [
        (null, new(9, "....WWWWWWG.....", "...wwwwwwwwg....", "...wwwwwwwwwg...", "..wwdwwwwddwwg..", "..wwdwwwwwddwwss", "..wwddwwwwwddgss", "..wwdWWDWWWd....", "..wwdwwwwwwgg...", "..wwddwwwwwwg...", "..wwwdwwdwwdg...", "..gwgdwwdwwd....")),
        (null, new(9, "......WWG.......", "....wwwwwwg.....", "....wwwwwwwg....", "....wwddwwwww...", "....wwwddwwwwgss", "....wwwwdddddgss", "....WWWDDWWG....", "....wwwwwwwg....", "....wwwgwwwg....", "....gww.wwg.....")),
        (null, new(9, "....WWwWWW......", "....wwwwWwwg....", "...wwwwwwWwwg...", "...wwddwwWwwww..", "...wwwddwwwwwgss", "...wwwwddddddgss", "...wwwwwwWwg....", "...wwwwwwWwg....", "...wwwwwgWwg....", "...wwgww.Wwg....", "...wwgww.Wwg....", "...ggggg.Wgg....")),
        (null, new(9, ".....WWWWW......", "....wwwwwwwg....", "...wwwwwwwwwg...", "...wwwddwwwwwg..", "...wwwwddwwwwWss", "...wwwwgdddddWss", "....WWWWWWWG....", "....wwwwwwwg....", "....wwgwwwwg....", "....wwgwwgwg....", "...wwwgwwgwgg...", "...wwgwwwgwwg...", "...WWWWWWWWWG...")),
        (null, new(9, ".......ss.......", "....wwtssswg....", "....wwwttwwg....", "....sswwwwwss...", "....tsswwwgtsss.", "....wttsssssttss", "....WWWDDWWG....", "....wwwwwwwg....", "....gggggggg....")),
        (null, new(9, "......WWWG......", "....wwwwwwwg....", "...wwwwwwwwwg...", "..wwwwwwwwwwwg..", "..WWWWWWWWWWWWss", "..wwwwwwwwwwwgss", "..GWGWGWGWGWG...", "...wgwwgwwgwg...", "....gwwwwwgg....")),
    ];

    private static readonly Piece Lantern = new(12, "..............o.", ".............ooo", ".............yYy", ".............yyy", ".............ooo");

    private static readonly Piece Helm = new(1, ".....wwwwww.....", "....wwwwwwwg....", "....wwwwwwwg....", "...gwwgggggg....", "...gwwg.........", "...gwwg.........", "....gwg.........", "....ddd.........");
    /// <summary>Leaves the sleeve bare, so that the clothes under it can be told apart.</summary>
    private static readonly Piece Mail = new(10, "....wwwwwwwg....", "...wwwwgwwwwg...", "...gwg....gwg...", "....wwg.........", "....wgww........", "....dddddddd....", "....wgwwwgwg....", "....gwg.gwgg....");

    /// <summary>The rules say how many ways there are to look. Each needs a picture or a colour here, and it is better to hear of a missing one at once.</summary>
    static Figure()
    {
        foreach (var (feature, painted) in new[]
        {
            (Feature.Skin, Skins.Length), (Feature.Hair, HairPieces.Length), (Feature.HairColour, HairColours.Length), (Feature.Beard, Beards.Length), (Feature.Headwear, HeadPieces.Length),
            (Feature.Clothes, ClothesPieces.Length), (Feature.ClothesColour, Dyes.Length), (Feature.TrimColour, Dyes.Length), (Feature.LegsColour, Dyes.Length),
        })
            if (painted != Looks.Choices(feature)) throw new InvalidOperationException($"There are {Looks.Choices(feature)} choices of {feature} and {painted} are painted.");
    }

    /// <summary>All of somebody's frames side by side, each <see cref="Wide"/> by <see cref="Tall"/>.</summary>
    public static Color[] Paint(Looks looks, Outfit outfit)
    {
        var ink = new Color[Wide * Frames * Tall];
        for (var frame = 0; frame < Frames; frame++)
        {
            // They rise a little in the middle of each step, and so does all they have on.
            var (at, lift) = (frame * Wide, frame is 2 or 4 ? 1 : 0);
            var hair = HairPieces[looks[Feature.Hair]];
            var (head, hides) = outfit.Helm is null ? HeadPieces[looks[Feature.Headwear]] : (null, 6);
            var clothes = ClothesPieces[looks[Feature.Clothes]];
            if (hair.Behind is { } behind) Put(behind, Dye.Hair, lift);
            Put(Legs[frame], Dye.Legs, 0);
            if (outfit.Boots is { } boots) Shoe(Sheet.ColourOf(boots));
            Put(Face, Dye.Skin, lift);
            Put(Eye, Dye.Skin, lift);
            Put(clothes.Over, Dye.Clothes, lift);
            if (outfit.Mail is { } mail) Forge(Mail, Sheet.ColourOf(mail), lift);
            if (Beards[looks[Feature.Beard]] is { } beard) Put(beard, Dye.Hair, lift);
            if (hair.Over is { } over) Put(over, Dye.Hair, lift, hides);
            if (head is not null) Put(head, Dye.Clothes, lift);
            if (outfit.Helm is { } helm) Forge(Helm, Sheet.ColourOf(helm), lift);
            Put(Lantern, Dye.Trim, lift);

            void Put(Piece piece, Dye dye, int up, int below = 0) => Each(piece, up, below, (place, mark) =>
            {
                var (from, shade) = mark switch
                {
                    'w' or '~' => (dye, 1f), 'g' => (dye, 0.82f), 'd' => (dye, 0.64f), 'k' => (dye, 0.42f),
                    'W' => (Dye.Trim, 1f), 'G' => (Dye.Trim, 0.82f), 'D' => (Dye.Trim, 0.64f),
                    's' => (Dye.Skin, 1f), 't' => (Dye.Skin, 0.86f), 'u' => (Dye.Skin, 0.7f),
                    _ => (dye, 0f),
                };
                var colour = Dyed(from, looks);
                ink[place] = mark switch
                {
                    'e' => new Color(34, 26, 36), 'i' => Color.Lerp(colour, new Color(250, 246, 236), 0.75f), 'b' => new Color(86, 60, 44), 'B' => new Color(66, 45, 35),
                    'o' => new Color(74, 58, 46), 'y' => new Color(255, 208, 112), 'Y' => new Color(255, 246, 214),
                    '~' => Color.Lerp(ink[place], colour, 0.45f),
                    _ => new Color(colour.ToVector3() * shade),
                };
            });

            void Forge(Piece piece, Color metal, int up) => Each(piece, up, 0, (place, mark) => ink[place] = new Color(metal.ToVector3() * (mark switch { 'w' => 1f, 'g' => 0.8f, _ => 0.56f })));

            void Shoe(Color metal) => Each(Legs[frame], 0, 0, (place, mark) =>
            {
                if (mark is 'b' or 'B') ink[place] = new Color(metal.ToVector3() * (mark == 'b' ? 1f : 0.72f));
            });

            void Each(Piece piece, int up, int below, Action<int, char> draw)
            {
                for (var y = 0; y < piece.Rows.Length; y++)
                    for (var x = 0; x < Wide; x++)
                        if (piece.Rows[y][x] != '.' && piece.Top + y >= below && piece.Top + y - up is >= 0 and var row) draw(row * Wide * Frames + at + x, piece.Rows[y][x]);
            }
        }
        return ink;
    }

    public static Color SkinOf(Looks looks) => Dyed(Dye.Skin, looks);

    /// <summary>One of the colours a feature can be, or null for one that isn't a colour.</summary>
    public static Color? ColourOf(Feature feature, int choice) => feature switch
    {
        Feature.Skin => Skins[choice],
        Feature.HairColour => HairColours[choice],
        Feature.ClothesColour or Feature.TrimColour or Feature.LegsColour => Dyes[choice],
        _ => null,
    };

    private static Color Dyed(Dye dye, Looks looks) => dye switch
    {
        Dye.Skin => Skins[looks[Feature.Skin]],
        Dye.Hair => HairColours[looks[Feature.HairColour]],
        Dye.Clothes => Dyes[looks[Feature.ClothesColour]],
        Dye.Trim => Dyes[looks[Feature.TrimColour]],
        _ => Dyes[looks[Feature.LegsColour]],
    };

    private static Color[] Colours(string hex) => [.. hex.Split(' ').Select(h => Convert.ToInt32(h, 16)).Select(v => new Color(v >> 16, v >> 8 & 255, v & 255))];
}
