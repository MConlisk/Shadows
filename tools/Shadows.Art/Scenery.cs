namespace Shadows.Art;

/// <summary>Everything that the land is drawn with, cut out of the packs. What a dimension gives its own colour to comes out in greys.</summary>
internal static class Scenery
{
    private const int Unit = Ground.Unit;

    public static void Gather(Packs packs, Atlas atlas)
    {
        var soil = Ground.Soil(packs);
        atlas.Add("soil", soil);
        // Sand and the like are paler all through, and there is less between the lightest and the darkest of it.
        atlas.Add("sand", soil.Map(d => Dot.Grey(d.Light < 0.2 ? 0.44 : 0.56 + 0.44 * d.Light)));
        atlas.Add("rock", Ground.Rock(packs));
        atlas.Add("back", Ground.Back(packs));
        atlas.Add("fray", Ground.Fray());
        atlas.Add("grass", Ground.Cover(packs, isSnow: false));
        atlas.Add("snow", Ground.Cover(packs, isSnow: true));
        Walls(packs, atlas);
        Water(packs, atlas);
        Trees.Gather(packs, atlas);
        Growing(packs, atlas);
        Standing(packs, atlas);
        Building(packs, atlas);
        Far(packs, atlas);
    }

    /// <summary>What people build with, each a pattern two squares across and two down that goes on for ever.</summary>
    private static void Walls(Packs packs, Atlas atlas)
    {
        var (house, decor, timber, tiles, inside) = (packs["House Tiles"], packs["Decor"], packs["Assets/Buildings"], packs["Assets/Tiles"], packs["Assets/Interior-01"]);
        atlas.Add("wall/stone", Greys(house.Cut(64, 160, 32, 32), 0.2, 0.47, 0.42));
        atlas.Add("wall/inner", house.Cut(64, 160, 32, 32));
        atlas.Add("wall/loft", house.Cut(96, 32, 32, 32));
        atlas.Add("wall/brick", decor.Cut(368, 149, 32, 32));
        atlas.Add("wall/planks", Greys(timber.Cut(72, 116, 32, 32), 0.2, 0.34, 0.5));
        atlas.Add("wall/boards", Greys(Twice(inside.Cut(8, 160, 32, 16)), 0.1, 0.27, 0.45));
        atlas.Add("wall/cobble", Greys(Ink.Paint(32, 32, (x, y) => timber[96 + x % 16, 176 + y % 16]), 0.24, 0.46, 0.45));
        // The pieces at the ends of a course are a little short, so only the middle one is any use.
        atlas.Add("wall/old", Greys(Ink.Paint(32, 32, (x, y) => tiles[176 + x % 16, 192 + y]), 0.08, 0.2, 0.4));

        // The tiles come round again every square of the slope. Laid out flat, they will go on a roof as steep as anyone likes.
        atlas.Add("roof", Ink.Paint(16, 10, (x, y) => house[52 + x, 58 - x + y]));

        Ink Twice(Ink half) => Ink.Paint(half.Wide, 2 * half.Tall, (x, y) => half[(x + (y >= half.Tall ? 8 : 0)) % half.Wide, y % half.Tall]);
    }

    /// <summary>Waves, three moments of them, and then what is under them.</summary>
    private static void Water(Packs packs, Atlas atlas)
    {
        var sheet = packs["GandalfHardcore Water Tiles sheet"];
        var all = new Ink(4 * 32, 32);
        for (var frame = 0; frame < 3; frame++)
            all.Put(Ink.Paint(32, 32, (x, y) => sheet[x, frame * 64 + 4 + y] is { A: > 0 } d ? Dot.Grey(Math.Min(1, 0.3 + d.Light * 1.15), y < 3 ? (byte)255 : (byte)225) : default), frame * 32, 0);
        all.Put(Ink.Paint(32, 32, (_, _) => Dot.Grey(0.42, 225)), 96, 0);
        atlas.Add("water", all);
    }

    /// <summary>Small things that grow, or lie, wherever the land has grass or stones.</summary>
    private static void Growing(Packs packs, Atlas atlas)
    {
        var (decor, tall, berries, wood, tiles) = (packs["Decor"], packs["Tall Grass"], packs["Berry bush"], packs["Pine forest sheet"], packs["Assets/Tiles"]);
        for (var n = 0; n < 6; n++) atlas.Add($"tuft/{n}", Leafy(tall.Cut(1 + n * 15, 0, 18, 32)));
        foreach (var (n, x, y, wide) in new[] { (6, 34, 144, 30), (7, 70, 144, 20), (8, 0, 208, 32) }) atlas.Add($"tuft/{n}", Leafy(decor.Cut(x, y, wide, 16)));
        foreach (var (n, x, wide) in new[] { (0, 0, 62), (1, 63, 34), (2, 97, 31) }) atlas.Add($"bush/{n}", Leafy(decor.Cut(x, 416, wide, 32)));
        for (var n = 1; n < 3; n++) Split(atlas, $"berry/{n}", Trim(berries.Cut(n * 32, 0, 32, 32)), d => d.G > d.R + 4 && d.G > d.B + 4);
        for (var n = 0; n < 2; n++) atlas.Add($"reed/{n}", Trim(n == 0 ? decor.Cut(288, 160, 31, 32) : decor.Cut(319, 136, 33, 56)));
        foreach (var (n, x, y, wide, high) in new[] { (0, 33, 160, 31, 32), (1, 64, 160, 32, 32), (2, 38, 205, 52, 19), (3, 98, 264, 92, 56) }) atlas.Add($"stone/{n}", Greys(Trim(decor.Cut(x, y, wide, high)), 0.12, 0.62, 0.2));
        atlas.Add("log", Trim(wood.Cut(204, 144, 110, 32)));
        atlas.Add("flower/0", Trim(tiles.Cut(272, 288, 14, 16)));
        atlas.Add("flower/1", Trim(tiles.Cut(256, 272, 14, 16)));
        foreach (var (n, x, y, wide, high) in new[] { (0, 241, 241, 13, 14), (1, 240, 256, 16, 16), (2, 256, 246, 32, 26), (3, 289, 240, 30, 32), (4, 320, 250, 16, 22) }) atlas.Add($"shroom/{n}", Trim(tiles.Cut(x, y, wide, high)));
        atlas.Add("fern", Leafy(tiles.Cut(320, 358, 32, 26)));
    }

    /// <summary>Things that people made.</summary>
    private static void Standing(Packs packs, Atlas atlas)
    {
        var (decor, house, torch, garden) = (packs["Decor"], packs["House Tiles"], packs["Torch"], packs["Garden Decorations"]);
        foreach (var (name, x, y, wide, high) in new[]
        {
            ("crate", 0, 0, 32, 32), ("crates", 32, 0, 32, 32), ("barrel", 64, 0, 32, 32), ("barrels", 96, 0, 32, 32), ("stool", 128, 0, 32, 32), ("block", 224, 0, 32, 32), ("chair", 288, 0, 32, 32),
            ("apples", 352, 0, 32, 32), ("bottles", 384, 0, 32, 32), ("tent", 0, 48, 96, 48), ("tent/worn", 96, 48, 96, 48), ("logs", 200, 72, 50, 24), ("table", 264, 76, 44, 20), ("table/laid", 264, 32, 44, 32),
            ("basket", 320, 76, 32, 20), ("cauldron", 32, 96, 32, 32), ("tub", 64, 96, 32, 32), ("bucket", 136, 96, 20, 32), ("grave/0", 192, 96, 32, 32), ("grave/1", 224, 96, 32, 32), ("grave/2", 256, 96, 32, 32),
            ("grave/3", 288, 96, 32, 32), ("grave/4", 320, 96, 32, 32), ("scarecrow", 296, 192, 48, 64), ("pumpkins", 356, 224, 56, 32), ("statue", 384, 260, 32, 60), ("washing", 26, 350, 110, 66),
        }) atlas.Add(name, Trim(decor.Cut(x, y, wide, high)));
        for (var n = 0; n < 6; n++) atlas.Add($"torch/{n}", torch.Cut(n * 32 + 8, 32, 16, 32));
        atlas.Add("torch/out", torch.Cut(8, 0, 16, 32));
        atlas.Add("door", house.Cut(43, 145, 21, 47));
        atlas.Add("window", house.Cut(65, 129, 30, 30));
        atlas.Add("beam", house.Cut(56, 64, 9, 32));
        atlas.Add("pot/0", Trim(garden.Cut(0, 0, 32, 32)));
        atlas.Add("pot/1", Trim(garden.Cut(32, 0, 32, 32)));
        atlas.Add("urn", Trim(garden.Cut(66, 64, 30, 64)));
        atlas.Add("workbench", Trim(packs["Workbench"]));
        var machines = packs["Furnace and Sawmill"];
        for (var n = 0; n < 6; n++)
        {
            atlas.Add($"furnace/{n}", machines.Cut(n * 64 + 8, 6, 48, 58));
            atlas.Add($"sawmill/{n}", machines.Cut(n * 64, 64, 64, 64));
        }
        var potions = packs["Alchemy Decor"];
        atlas.Add("herbs", Trim(potions.Cut(0, 0, 64, 28)));
        atlas.Add("alchemy", Trim(potions.Cut(32, 32, 32, 32)));
        atlas.Add("desk", Trim(potions.Cut(74, 20, 44, 44)));
        atlas.Add("sunflowers", Trim(potions.Cut(160, 0, 32, 64)));
        atlas.Add("campfire", Trim(packs["Cooking area"].Cut(0, 0, 64, 64)));
        atlas.Add("shelf", packs["Assets/Buildings"].Cut(144, 96, 64, 80));
        atlas.Add("hut", Trim(packs["Small Tent"]));
    }

    /// <summary>What fits a square, or two of them side by side, and does something.</summary>
    private static void Building(Packs packs, Atlas atlas)
    {
        var (inside, other) = (packs["Assets/Interior-01"], packs["Other Tiles1"]);
        var chest = inside.Cut(49, 85, 30, 27);
        atlas.Add("chest/west", Ink.Paint(16, 27, (x, y) => chest[Math.Max(0, x - 1), y]));
        atlas.Add("chest/east", Ink.Paint(16, 27, (x, y) => chest[Math.Min(29, x + 15), y]));
        // The same with less of it between the lock and either end.
        atlas.Add("chest", Ink.Paint(16, 27, (x, y) => chest[x < 6 ? x : x < 10 ? x + 7 : x + 14, y]));
        atlas.Add("platform", other.Cut(8, 193, 16, 6));
        var (rail, rung, dark) = (new Dot(142, 98, 60), new Dot(172, 124, 78), new Dot(66, 42, 30));
        atlas.Add("ladder", Ink.Paint(16, 16, (x, y) => x is 2 or 13 ? rail : x is 1 or 3 or 12 or 14 ? dark : x is > 3 and < 12 && y % 8 is 2 or 3 && x is > 3 and < 12 ? rung : x is > 3 and < 12 && y % 8 == 4 ? dark : default));
        atlas.Add("claim", Claim());
        atlas.Add("pane", Ink.Paint(16, 16, (x, y) => x is 0 or 15 || y is 0 or 15 ? new(74, 52, 42) : x is 1 or 14 || y is 1 or 14 ? new(132, 96, 66) : (x + y) % 14 is 3 or 4 or 6 ? new(236, 246, 255, 170) : new(150, 196, 226, 104)));
        atlas.Add("anvil", Anvil());
        atlas.Add("armoury", Armoury(packs));
        var all = new Ink(4 * 16, 16);
        for (var n = 0; n < 4; n++) all.Put(Nuggets(n), n * 16, 0);
        atlas.Add("ore", all);
    }

    /// <summary>Pieces of something in the rock, with light on them. In greys, but for the dark round them.</summary>
    private static Ink Nuggets(int which)
    {
        (double X, double Y, double Wide)[][] lumps =
        [
            [(4.5, 5, 3.1), (11, 10.5, 3.4), (12, 3.5, 1.6)], [(8, 8, 4), (3, 12, 1.8), (13, 3.6, 1.7)],
            [(4, 11, 2.9), (10.5, 5, 3.3), (13, 12.5, 1.6)], [(5, 4.6, 2.6), (12, 6.6, 2.3), (6.5, 12, 2.9)],
        ];
        return Ink.Paint(16, 16, (x, y) =>
        {
            foreach (var (cx, cy, wide) in lumps[which])
            {
                var (dx, dy) = (x + 0.5 - cx, y + 0.5 - cy);
                // Cut like a stone and not round.
                var far = Math.Max(Math.Max(Math.Abs(dx), Math.Abs(dy)), (Math.Abs(dx) + Math.Abs(dy)) * 0.74) / wide;
                if (far > 1.3) continue;
                if (far > 1) return new(18, 16, 22, 190);
                var facing = -(dx + dy * 1.3) / wide;
                return Dot.Grey(facing > 0.75 ? 1 : facing > 0.1 ? 0.8 : facing > -0.6 ? 0.58 : 0.4);
            }
            return default;
        });
    }

    /// <summary>An anvil on a block of wood, with a hammer on it.</summary>
    private static Ink Anvil() => Drawn(
    [
        "                      ",
        "             oooo     ",
        "      ooooooohllo     ",
        "      owwwwwwhllo     ",
        "      ooooooohllo     ",
        "             oooo     ",
        " ooooooooooooooooo    ",
        "ollllllllllllllllhoo  ",
        " ommmmmmmmmmmmmmmmmlo ",
        "  oommmmmmmmmmmmmoo   ",
        "    oodddddddddoo     ",
        "      odddddddo       ",
        "      ommmmmmmo       ",
        "    oommmmmmmmmoo     ",
        "   ollllllllllllho    ",
        "   ooooooooooooooo    ",
        "    obbbbbbbbbbbo     ",
        "    obwbbwbbbwbbo     ",
        "    ossssssssssso     ",
        "    obwbbwbbbwbbo     ",
        "    obwbbbbbbwbbo     ",
        "    obwbbwbbbbbbo     ",
        "    ossssssssssso     ",
        "    obbbbwbbbwbbo     ",
        "    ooooooooooooo     ",
    ], c => c switch { 'o' => new(24, 22, 28), 'h' => new(208, 214, 226), 'l' => new(156, 162, 178), 'm' => new(104, 108, 124), 'd' => new(66, 68, 82), 'w' => new(168, 118, 72), 'b' => new(122, 82, 52), 's' => new(84, 86, 100), _ => default });

    /// <summary>A coat of mail on a stand, with a helmet that people wear. What people wear of the mail has no middle to it, so the coat is painted here.</summary>
    private static Ink Armoury(Packs packs)
    {
        // From the middle of it out to one side. The other side is the same.
        string[] half =
        [
            "ddoo        ", "mmmooo      ", "mlmmmmoo    ", "lmlmmmmmo   ", "mlmlmmmmmo  ", "lmlmmmommmo ", "mlmlmdommmo ", "lmlmmdolmmo ", "mlmlmdommdo ", "lmlmmdoooo  ",
            "mlmlmdo     ", "bbbbbbo     ", "gbbbbbo     ", "mlmlmdo     ", "lmlmmmdo    ", "mlmlmmdo    ", "lmlmlmmdo   ", "mlmlmlmdo   ", "ododododo   ", "o o o o o   ",
        ];
        var helmet = Trim(packs["Guard Helmet"].Cut(0, 0, 80, 64));
        const int wide = 24, neck = 12;
        var tall = neck + half.Length + 13;
        var stand = Ink.Paint(wide, tall, (x, y) =>
        {
            var off = x < wide / 2 ? wide / 2 - 1 - x : x - wide / 2;
            if (y >= neck && y < neck + half.Length && half[y - neck][off] is not ' ' and var mark)
                return mark switch
                {
                    'o' => new(24, 22, 28), 'l' => new(196, 200, 214), 'm' => x < wide / 2 ? new(142, 146, 164) : new(120, 124, 144), 'd' => new(82, 84, 102),
                    'b' => new(98, 62, 40), _ => new(214, 178, 92),
                };
            var isFoot = y >= tall - 4;
            if (y < neck - 4 || (isFoot ? off > 9 : off > 1)) return default;
            return (isFoot ? off == 9 || y == tall - 1 || (y == tall - 4 && off > 0) : off == 1) ? new(52, 34, 28) : new(134, 92, 58);
        });
        stand.Put(helmet, (wide - helmet.Wide) / 2, neck - helmet.Tall + 2);
        return stand;
    }

    private static Ink Drawn(string[] rows, Func<char, Dot> ink) => Ink.Paint(rows.Max(r => r.Length), rows.Length, (x, y) => x < rows[y].Length ? ink(rows[y][x]) : default);

    /// <summary>A stone with light in it, set in a foot of gold.</summary>
    private static Ink Claim() => Ink.Paint(16, 26, (x, y) =>
    {
        var off = Math.Abs(x + 0.5 - 8);
        if (y >= 21)
        {
            var wide = y < 23 ? 5.5 : 7.5;
            return off > wide ? default : off > wide - 1 || y is 25 or 22 ? new(92, 62, 30) : y is 21 or 23 ? new(250, 214, 122) : new(204, 152, 70);
        }
        var half = y < 5 ? 1.2 + y * 1.0 : y > 17 ? 5.6 - (y - 17) * 0.9 : 5.8;
        if (off > half) return default;
        if (off > half - 1) return new(74, 48, 30);
        // Lit from inside, and cut so that it has a bright side and a dull one.
        var glow = 1 - Math.Clamp(Math.Sqrt(off * off + (y - 11) * (y - 11) * 0.4) / 7, 0, 1);
        var face = x < 6 ? 0.12 : x > 9 ? -0.16 : 0;
        if (Math.Abs(off + Math.Abs(y - 11) * 0.7 - 3) < 0.5) return new(255, 250, 220);
        return new(Dot.Byte(0.62 + 0.38 * glow + face), Dot.Byte(0.4 + 0.5 * glow + face), Dot.Byte(0.18 + 0.46 * glow + face));
    });

    /// <summary>What is in the sky, and what stands far off against it. Each of those goes round without a join.</summary>
    private static void Far(Packs packs, Atlas atlas)
    {
        foreach (var (n, layer, top) in new[] { (0, 4, 80), (1, 3, 78), (2, 2, 56), (3, 1, 80) })
        {
            var far = packs[$"Normal BG/GandalfHardcore Background layers_layer {layer}"].Cut(0, top, 1024, 176);
            var (dark, light) = (1.0, 0.0);
            far.Map(d => { (dark, light) = (Math.Min(dark, d.Light), Math.Max(light, d.Light)); return d; });
            atlas.Add($"far/{n}", far.Map(d => Dot.Grey(light - dark < 0.02 ? 1 : 0.8 + 0.2 * (d.Light - dark) / (light - dark))));
        }
        for (var n = 0; n < 6; n++) atlas.Add($"cloud/{n}", packs[$"cloud{n + 1}"]);
        atlas.Add("sun", packs["sun"].Map(d => Dot.Grey(0.4 + 0.6 * d.Light)));
        atlas.Add("castle", Trim(packs["Normal BG/Background Castle "]));
        atlas.Add("balloon", packs["hot air balloon"]);
        for (var n = 0; n < 4; n++) atlas.Add($"flock/{n}", Trim(packs[$"birds{n + 1}"]));
    }

    /// <summary>What is left of a picture with nothing clear round it.</summary>
    public static Ink Trim(Ink ink) => ink.Bounds() is var (x, y, wide, tall) ? ink.Cut(x, y, wide, tall) : ink;

    /// <summary>In greys from the darkest to white, to be given a colour.</summary>
    /// <param name="least">How light the darkest of it comes out.</param>
    public static Ink Greys(Ink ink, double dark, double light, double least) =>
        ink.Map(d => Dot.Grey(least + (1 - least) * Math.Clamp((d.Light - dark) / (light - dark), 0, 1), d.A));

    public static Ink Leafy(Ink ink) => Greys(Trim(ink), 0.1, 0.56, 0.3);

    /// <summary>Leaves and wood apart from each other, since only the leaves are another colour somewhere else.</summary>
    public static void Split(Atlas atlas, string name, Ink ink, Func<Dot, bool> isLeaf)
    {
        atlas.Add(name, ink.Map(d => isLeaf(d) ? default : d));
        atlas.Add($"{name}/leaf", Greys(ink.Map(d => isLeaf(d) ? d : default), 0.06, 0.5, 0.24));
    }
}
