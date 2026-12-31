namespace Shadows.Art;

/// <summary>
/// Trees, a few heights of each kind: the wood of it, and the leaves in greys. Each stands in the middle of its picture with
/// its foot along the bottom. The packs have four of the kinds, and the others are painted here to go with them.
/// </summary>
internal static class Trees
{
    // Bark as the packs have it, from the outline in.
    private static readonly Dot[] Bark = [new(32, 24, 24), new(58, 40, 36), new(84, 58, 46), new(112, 78, 58), new(142, 102, 72)];

    public static void Gather(Packs packs, Atlas atlas)
    {
        // What isn't the same in autumn, or in winter, is a leaf.
        Turning("oak/2", 126, "Tree1", "Tree3", "Tree4");
        Turning("oak/0", 42, "Birch1", "Birch2", "Birch3");
        Scenery.Split(atlas, "oak/1", About(packs["Flowering Tree"], 50), d => d.G > d.R + 6 && d.G > d.B + 6 || d.R > 90 && d.G > 90 && d.B < 90);
        Turning("willow/0", 105, "Weeping Willow1", "Weeping Willow2", "Weeping Willow3");
        Pines(packs["Pine Trees"], atlas);
        for (var n = 0; n < 3; n++)
        {
            atlas.Add($"bare/{n}", Dead(n));
            Pair($"cap/{n}", Mushroom(n));
            Pair($"crystal/{n}", Crystal(n));
            atlas.Add($"cactus/{n}", Cactus(n));
        }
        atlas.Add("stump", Scenery.Trim(packs["Pine Trees"].Cut(192, 0, 32, 32)));

        void Turning(string name, int middle, params string[] seasons)
        {
            var (summer, others) = (packs[seasons[0]], seasons[1..].Select(s => packs[s]).ToArray());
            var leaves = Ink.Paint(summer.Wide, summer.Tall, (x, y) => others.Any(o => summer[x, y].From(o[x, y]) > 6) ? summer[x, y] : default);
            atlas.Add(name, About(Ink.Paint(summer.Wide, summer.Tall, (x, y) => leaves[x, y].A > 0 ? default : summer[x, y]), middle));
            atlas.Add($"{name}/leaf", About(Scenery.Greys(leaves, 0.04, 0.5, 0.2), middle));
        }

        void Pair(string name, (Ink Wood, Ink Leaf) tree)
        {
            atlas.Add(name, tree.Wood);
            atlas.Add($"{name}/leaf", tree.Leaf);
        }
    }

    /// <summary>With its trunk in the very middle.</summary>
    private static Ink About(Ink ink, int middle)
    {
        var half = Math.Max(middle, ink.Wide - middle);
        var all = new Ink(2 * half, ink.Tall);
        all.Put(ink, half - middle, 0);
        return all;
    }

    /// <summary>One pine, and two shorter ones with some of its branches left out.</summary>
    private static void Pines(Ink sheet, Atlas atlas)
    {
        // Other things are in among the branches of it.
        Ink Coat(int left) => Ink.Paint(94, 192, (x, y) => y < 64 && x is < 30 or > 65 ? default : sheet[left + x, y]);
        var (green, red, white) = (Coat(0), Coat(224), Coat(448));
        var (top, second, third, last) = ((0, 70), (70, 30), (100, 32), (132, 60));
        (int From, int Tall)[][] sizes = [[top, second, (171, 21)], [top, second, third, (171, 21)], [top, second, third, last]];
        for (var n = 0; n < sizes.Length; n++)
        {
            var tall = sizes[n].Sum(s => s.Tall);
            var (wood, leaf, at) = (new Ink(94, tall), new Ink(94, tall), 0);
            foreach (var (from, deep) in sizes[n])
            {
                for (var y = 0; y < deep; y++)
                    for (var x = 0; x < 94; x++)
                        if (green[x, from + y] is { A: > 0 } d) (d.From(red[x, from + y]) > 6 || d.From(white[x, from + y]) > 6 ? leaf : wood)[x, at + y] = d;
                at += deep;
            }
            atlas.Add($"pine/{n}", wood);
            atlas.Add($"pine/{n}/leaf", Scenery.Greys(leaf, 0.06, 0.42, 0.22));
        }
    }

    /// <summary>A tree that has had no leaves for years.</summary>
    private static Ink Dead(int size)
    {
        var (wide, tall) = (120 + size * 24, 112 + size * 40);
        // How far each spot is from the middle of the branch it is part of, and how thick that is.
        var (into, thick) = (new double[wide, tall], new double[wide, tall]);
        var roll = new Random(71 + size);
        Grow(wide / 2.0, tall, -Math.PI / 2 + 0.05, tall * 0.36, 9 + size, 0);
        return Outlined(Ink.Paint(wide, tall, (x, y) =>
        {
            if (into[x, y] == 0) return default;
            var across = into[x, y] / thick[x, y];
            var ridge = ((x * 3 + y / 5 * 7) % 11 < 3 ? 1 : 0) + ((x + y / 9) % 5 == 0 ? 1 : 0);
            return Bark[Math.Clamp((across < 0.3 ? 4 : across < 0.62 ? 3 : 2) - ridge, 1, 4)];
        }), Bark[0]);

        void Grow(double x, double y, double way, double far, double wide2, int fork)
        {
            for (var gone = 0.0; gone < far; gone += 0.5)
            {
                var here = Math.Max(1, wide2 * (1 - 0.38 * gone / far)) + (fork == 0 ? Math.Max(0, 9 - gone) * 0.7 : 0);
                for (var off = -here / 2; off <= here / 2; off += 0.5)
                {
                    var (px, py) = ((int)Math.Round(x + off * Math.Abs(Math.Sin(way))), (int)Math.Round(y - 1 + off * Math.Abs(Math.Cos(way))));
                    if (px >= 1 && px < wide - 1 && py >= 1 && py < tall) (into[px, py], thick[px, py]) = (off + here / 2 + 0.01, here + 0.02);
                }
                way += (roll.NextDouble() - 0.5) * 0.09;
                (x, y) = (x + Math.Cos(way) * 0.5, y + Math.Sin(way) * 0.5);
            }
            if (wide2 < 1.8 || fork > 6) return;
            var turn = 0.4 + roll.NextDouble() * 0.35;
            Grow(x, y, way - turn, far * (0.6 + roll.NextDouble() * 0.16), wide2 * 0.62, fork + 1);
            Grow(x, y, way + turn * (0.7 + roll.NextDouble() * 0.4), far * (0.56 + roll.NextDouble() * 0.2), wide2 * 0.6, fork + 1);
        }
    }

    /// <summary>A mushroom as tall as a tree.</summary>
    private static (Ink, Ink) Mushroom(int size)
    {
        var (wide, tall) = (76 + size * 30, 96 + size * 40);
        var (mid, half, dome) = (wide / 2.0, wide / 2.0 - 3, 30 + size * 9);
        var stem = new Ink(wide, tall);
        for (var y = dome - 6; y < tall; y++)
        {
            var share = (y - dome) / (double)(tall - dome);
            var (thick, lean) = (5.5 + size * 1.4 + Math.Pow(Math.Max(0, share), 5) * 5 + Math.Max(0, 0.15 - share) * 22, Math.Sin(share * 3) * 2);
            for (var x = 0; x < wide; x++)
            {
                var off = (x + 0.5 - mid - lean) / thick;
                if (Math.Abs(off) > 1) continue;
                var light = 0.86 - 0.3 * off - (Math.Abs(off) > 0.86 ? 0.3 : 0) - (y < dome + 8 ? 0.26 : 0) - ((x * 5 + y / 6) % 7 == 0 ? 0.07 : 0);
                stem[x, y] = new(Dot.Byte(light * 0.93), Dot.Byte(light * 0.85), Dot.Byte(light * 0.76));
            }
        }
        var spots = new[] { (-0.55, 0.46, 0.12), (-0.18, 0.2, 0.16), (0.3, 0.36, 0.14), (0.62, 0.62, 0.1), (0.04, 0.66, 0.11), (-0.8, 0.8, 0.08), (0.44, 0.84, 0.08), (-0.36, 0.84, 0.08) };
        var cap = Ink.Paint(wide, tall, (x, y) =>
        {
            var (off, up) = ((x + 0.5 - mid) / half, (dome - y - 0.5) / dome);
            // The brim hangs down lower at the edges than in the middle.
            var brim = -0.1 - 0.16 * off * off;
            if (up < brim || off * off + Math.Max(0, up) * Math.Max(0, up) * 1.05 > 1) return default;
            if (up < brim + 0.09) return Dot.Grey(0.3);
            if (off * off + Math.Max(0, up) * Math.Max(0, up) * 1.05 > 0.955) return Dot.Grey(0.18);
            foreach (var (sx, sy, wide2) in spots)
                if (Math.Pow(off - sx, 2) + Math.Pow((1 - up - sy) * 0.8, 2) is var far && far < wide2 * wide2) 
                {
                    // Pale whatever colour the rest of it is, so they aren't part of what is given one.
                    stem[x, y] = far > wide2 * wide2 * 0.6 ? new(206, 188, 172) : new(238, 226, 206);
                    return default;
                }
            var light = 0.68 - off * 0.2 + (up - 0.4) * 0.34 + ((x * 7 + y * 3) % 5 == 0 ? 0.05 : 0);
            return Dot.Grey(Math.Clamp(Math.Round(light * 9) / 9, 0.34, 0.92));
        });
        return (Outlined(stem, new(70, 54, 52)), cap);
    }

    /// <summary>Splinters of crystal, out of the ground all from one place.</summary>
    private static (Ink, Ink) Crystal(int size)
    {
        var (wide, tall) = (92 + size * 26, 88 + size * 40);
        var ink = new Ink(wide, tall);
        // The ones that lean furthest are behind.
        foreach (var (lean, share, thick) in new[] { (-0.62, 0.5, 7.0), (0.6, 0.56, 7.5), (-0.34, 0.76, 9), (0.32, 0.7, 9), (0.02, 1.0, 11) })
        {
            var (far, half) = (tall * share - 3, thick * (0.55 + size * 0.13));
            for (var y = 0; y < tall; y++)
                for (var x = 0; x < wide; x++)
                {
                    var up = tall - y - 0.5;
                    var off = x + 0.5 - wide / 2.0 - lean * up;
                    var width = up > far - half * 1.8 ? (far - up) / 1.8 : half * Math.Min(1, 0.7 + up / far * 0.6);
                    if (up > far || Math.Abs(off) > width) continue;
                    var face = off / width;
                    var light = face < -0.42 ? 0.98 : face < 0.24 ? 0.74 : 0.5;
                    if (Math.Abs(face + 0.42) * width < 0.7) light = 1;
                    if (Math.Abs(off) > width - 1.1) light = 0.3;
                    // Something has gone wrong inside it, here and there.
                    if ((int)(up * 0.7 + off * 1.3 + lean * 40) % 17 == 0 && light < 0.9) light += 0.16;
                    ink[x, y] = Dot.Grey(light, 236);
                }
        }
        return (new Ink(wide, tall), ink);
    }

    private static Ink Cactus(int size)
    {
        var (wide, tall) = (64, 58 + size * 22);
        var ink = new Ink(wide, tall);
        Post(32, 4, tall, 8);
        var (low, high) = (tall - 18 - size * 4, tall - 28 - size * 7);
        Arm(-1, low, 17 + size * 3);
        Arm(1, high, 15 + size * 4);
        return Outlined(ink, new(30, 48, 32));

        void Arm(int side, int row, int up)
        {
            var at = 32 + side * 17;
            for (var y = row; y < row + 9; y++) for (var x = Math.Min(32 + side * 7, at); x <= Math.Max(32 + side * 7, at); x++) ink[x, y] = Rib(y - row - 4.5, 4.5, x);
            Post(at, row - up, row + 7, 5);
        }

        void Post(int middle, int top, int foot, double half)
        {
            for (var y = top; y < foot; y++)
                for (var x = 0; x < wide; x++)
                {
                    var off = x + 0.5 - middle;
                    var round = y - top < half ? Math.Sqrt(Math.Max(0, half * half - (half - (y - top)) * (half - (y - top)))) : half;
                    if (Math.Abs(off) <= round) ink[x, y] = Rib(off, half, y);
                }
        }

        static Dot Rib(double off, double half, int along)
        {
            var stripe = (int)Math.Floor(off + 100) % 4;
            var light = 0.62 - off / half * 0.2 + (stripe == 0 ? -0.2 : stripe == 2 ? 0.08 : 0);
            // A thorn, and the shine of it.
            if (stripe == 2 && along % 7 == 3) light = 1;
            return new(Dot.Byte(light * 0.6 + (light >= 1 ? 0.3 : 0)), Dot.Byte(light * 0.86), Dot.Byte(light * 0.46 + (light >= 1 ? 0.25 : 0)));
        }
    }

    /// <summary>A dark line all round the inside of its edge, as everything in the packs has.</summary>
    private static Ink Outlined(Ink ink, Dot with) => Ink.Paint(ink.Wide, ink.Tall, (x, y) =>
        ink[x, y].A == 0 ? default : ink[x - 1, y].A == 0 || ink[x + 1, y].A == 0 || ink[x, y - 1].A == 0 || (y < ink.Tall - 1 && ink[x, y + 1].A == 0) ? with : ink[x, y]);
}
