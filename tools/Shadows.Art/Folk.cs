using System.IO.Compression;

namespace Shadows.Art;

/// <summary>
/// Everything people are put together from. All of it was drawn over the same figure in the same poses, ten across and seven
/// down, so any of it goes over any other. Whatever can be dyed comes out in greys and is marked for it.
/// </summary>
internal sealed class Folk
{
    private const int Across = 10, Down = 7, Wide = 80, Tall = 64;
    /// <summary>How solid something is that is to be dyed. Nobody can see the difference, and the game can.</summary>
    private const byte Dyed = 254;
    /// <summary>Darker than this is an outline, and stays one.</summary>
    private const double Line = 0.13;

    /// <summary>In the order the game has them.</summary>
    private static readonly string[] Special = ["Orc", "Demon", "Devil"];
    private static readonly string[] Colours = ["Blue", "Green", "Orange", "Purple"];

    private readonly Packs _packs;
    private readonly List<(string Name, Ink Sheet)> _layers = [];
    /// <summary>In each pose, how far a hat has to be moved from a man's head to be on a woman's.</summary>
    private readonly (int X, int Y)[] _shift;

    private Folk(Packs packs)
    {
        _packs = packs;
        var (his, hers) = (packs["Male Blue cap"], packs["Female Blue cap"]);
        _shift = [.. Enumerable.Range(0, Across * Down).Select(n => Shift(Cell(his, n), Cell(hers, n)))];
    }

    public static (byte[] File, IReadOnlyList<(string Name, Ink Sheet)> Layers) Gather(Packs packs)
    {
        var folk = new Folk(packs);
        folk.Everybody();
        folk.Him();
        folk.Her();
        folk.Tools();
        return (folk.Pack(), folk._layers);
    }

    private void Add(string name, Ink sheet) => _layers.Add((name, Finished(sheet)));

    /// <summary>Some of them stop one picture short, where nothing moves any more. It is the same as the one before.</summary>
    private static Ink Finished(Ink sheet) =>
        sheet.Wide == Across * Wide ? sheet : Ink.Paint(Across * Wide, sheet.Tall, (x, y) => x < sheet.Wide ? sheet[x, y] : y >= (Down - 1) * Tall ? sheet[x - Wide, y] : default);

    /// <summary>What there is one of for each of the two figures.</summary>
    private void Everybody()
    {
        foreach (var (who, mark, other) in new[] { ("Male", "m", "f"), ("Female", "f", "m") })
        {
            var plain = _packs[$"{who} Skin1"];
            var ears = _packs[$"{who} Ears/Elven Ears1"];
            for (var n = 0; n < 5; n++)
            {
                Add($"{mark}/skin/{n}", _packs[$"{who} Skin{n + 1}"]);
                Add($"{mark}/ears/{n}", _packs[$"{who} Ears/Elven Ears{n + 1}"]);
            }
            for (var n = 0; n < Special.Length; n++)
            {
                var skin = _packs[$"{who} {Special[n]} skin"];
                Add($"{mark}/skin/{5 + n}", skin);
                Add($"{mark}/ears/{5 + n}", Recoloured(ears, plain, skin));
            }
            Add($"{mark}/skin/ghost", _packs[$"{who} Ghost skin"]);
            Add($"{mark}/skin/zombie", _packs[$"{who} Zombie skin"]);
            Add($"{mark}/skin/bones", Bones(plain));
            Add($"{mark}/lantern", _packs[$"{who} Lantern"]);
            Add($"{mark}/shield", _packs[$"{who} Circle Shield"]);
            Add($"{mark}/hat/14", _packs[$"{who} Mask"]);
            Add($"{mark}/hat/15", _packs[$"{who} Plague Mask"]);

            // Five colours of each, one after another.
            foreach (var (first, at) in who == "Male" ? new[] { (1, 1), (6, 2), (11, 3), (16, 4), (21, 5), (26, 6) } : [(1, 8), (6, 9), (11, 10), (16, 11), (21, 12), (26, 13), (31, 14)])
                Both($"hair/{at}", mark, Dye([.. Enumerable.Range(first, 5).Select(n => _packs[$"{who} Hair{n}"])]));
            Both($"hat/1", mark, null, Dye(Variants($"{who} {{0}} cap", "Red")));
        }
        Both("hair/7", "m", Whole(_packs["Fancy Hair"], d => d is { R: > 90 } && d.R > d.B + 40 && d.G < 140));
        Both("hair/15", "f", Whole(_packs["Shield Maiden hair"]));
        Both("hat/2", "m", Dye([.. Enumerable.Range(1, 5).Select(n => _packs[$"Male Hat{n}"])]));
        Both("hat/3", "m", Dye([.. Enumerable.Range(6, 5).Select(n => _packs[$"Male Hat{n}"])]));
        Both("hat/4", "f", Dye([.. Enumerable.Range(1, 5).Select(n => _packs[$"Female Hat{n}"])]));
        Add("m/hat/5", _packs["Farming Hat M"]);
        Add("f/hat/5", _packs["Farming Hat F"]);
        Both("hat/6", "f", Whole(_packs["Witch hat"]));
        Both("hat/7", "m", _packs["Chaperon"]);
        Both("hat/8", "f", _packs["Headdress"]);
        Add("m/hat/9", _packs["Male Mining Helmet"]);
        Add("f/hat/9", _packs["Female Mining Helmet"]);
        Both("hat/10", "m", _packs["Pumpkin hat"]);
        Add("m/hat/11", Whole(_packs["Male Santa hat"], d => d.R > d.G + 40));
        Add("f/hat/11", Whole(_packs["Female Santa hat"], d => d.R > d.G + 40));
        Both("hat/12", "f", Whole(_packs["Bunny ears1"]));
        Both("hat/13", "m", Whole(_packs["Male Bandit Scarf"]));
        Both("helm/0", "m", Whole(_packs["Guard Helmet"]));
        Both("helm/1", "m", Whole(_packs["Viking Helmet"]));
        Both("helm/2", "m", Whole(_packs["Viking Helmet with horns"], d => Math.Abs(d.R - d.B) < 40));
        // One of each of these does for both of them.
        foreach (var mark in new[] { "m", "f" })
        {
            Add($"{mark}/cape", Dye(Variants("Cape {0}", "red")));
            Add($"{mark}/pack", _packs["Backpack"]);
            Add($"{mark}/satchel", _packs["Small Backpack"]);
        }
    }

    private void Him()
    {
        var shirt = Whole(_packs["Male Clothing/Shirt"]);
        Add("m/top/0", shirt);
        Add("m/top/1", Whole(_packs["Male Clothing/Shirt v2"]));
        Add("m/top/2", Belted(shirt));
        Add("m/top/3", Striped(shirt));
        Add("m/top/4", Vest(_packs["Male Clothing/Shirt"]));
        Add("m/legs/0", Dye(Variants("{0} Pants", "")));
        Add("m/legs/1", Whole(_packs["Split hose"]));
        Add("m/legs/2", Dye(Variants("{0} swim trunks", "Red")));
        Add("m/boots", Whole(_packs["Male Clothing/Boots"]));
        Add("m/mail", Whole(_packs["Chainmail"]));
        Add("m/gloves", Whole(_packs["Male/Gloves"]));
    }

    private void Her()
    {
        Add("f/top/0", Dye(Variants("{0} Bodice Long Sleeves", "Red")));
        Add("f/top/1", Dye(Variants("{0} Corset Long Sleeves", "")));
        Add("f/top/2", Dye(Variants("{0} Corset v2 Long Sleeves", "")));
        Add("f/top/3", Whole(_packs["Blue dress"], d => d.B > d.R + 24));
        Add("f/top/4", Dye(Variants("Long dress {0}", "red")));
        Add("f/legs/0", Whole(_packs["Female Clothing/Skirt"]));
        var tall = Whole(_packs["Brown Thigh-High Boots"]);
        var brief = Whole(_packs["Short Skirt"]);
        Add("f/legs/1", Over(tall, brief));
        Add("f/legs/2", Over(Dye([_packs["Female Clothing/Socks"], .. new[] { "Green", "Orange", "Purple", "Red", "Skyblue" }.Select(c => _packs[$"{c} Socks"])]), brief));
        Add("f/boots", Whole(_packs["Female Clothing/Boots"]));
        Add("f/mail", Whole(_packs["Armored Corset"]));
        Add("f/gloves", Whole(_packs["Female/Opera Gloves"]));
        Add("f/basket", _packs["Female Hand/Basket"]);
    }

    private void Tools()
    {
        foreach (var (who, mark, hoe) in new[] { ("Male", "m", "Hoe M"), ("Female", "f", "Hoe F") })
        {
            foreach (var (name, what) in new[] { ("sword", "Sword"), ("axe", "Axe"), ("pick", "Pickaxe") })
                Add($"{mark}/hold/{name}", Dye([.. new[] { "Iron", "Golden", "Diamond" }.Select(m => _packs[$"{who} Hand/{m} {what}"])]));
            var (stick, long_) = (_packs[$"{who} Hand/Stick"], _packs[$"{who} Hand/{hoe}"]);
            Add($"{mark}/hold/spear", Headed(stick, long_, isSpear: true));
            Add($"{mark}/hold/shovel", Headed(stick, long_, isSpear: false));
        }
    }

    /// <summary>For whoever it was drawn for as it is, and for the other one moved to where their head is.</summary>
    private void Both(string name, string mark, Ink? sheet, Ink? only = null)
    {
        if (only is not null) Add($"{mark}/{name}", only);
        if (sheet is null) return;
        Add($"{mark}/{name}", sheet);
        var moved = new Ink(sheet.Wide, sheet.Tall);
        var way = mark == "m" ? 1 : -1;
        for (var n = 0; n < _shift.Length; n++)
        {
            var (from, left, top) = (Cell(sheet, n), n % Across * Wide, n / Across * Tall);
            for (var y = 0; y < Tall; y++)
                for (var x = 0; x < Wide; x++)
                    if (from[x, y].A > 0 && x + way * _shift[n].X is >= 0 and < Wide and var tx && y + way * _shift[n].Y is >= 0 and < Tall and var ty) moved[left + tx, top + ty] = from[x, y];
        }
        Add($"{(mark == "m" ? "f" : "m")}/{name}", moved);
    }

    private Ink[] Variants(string name, string last) => [.. Colours.Append(last).Select(c => _packs[string.Format(null, name, c).Trim()])];

    /// <summary>What is not the same in every one of these is what can be dyed.</summary>
    private static Ink Dye(params Ink[] variants)
    {
        var plain = variants[^1];
        bool Differs(int x, int y) => variants.Any(v => v[x, y].A > 0 && v[x, y].From(plain[x, y]) > 24);
        // As light as it is in the lightest of them, so that a dark dye doesn't start from something dark already.
        double LightAt(int x, int y) => variants.Max(v => v[x, y].A > 0 ? Math.Max(v[x, y].R, Math.Max(v[x, y].G, v[x, y].B)) / 255.0 : 0);
        var most = 0.01;
        for (var y = 0; y < plain.Tall; y++) for (var x = 0; x < plain.Wide; x++) if (Differs(x, y)) most = Math.Max(most, LightAt(x, y));
        return Ink.Paint(plain.Wide, plain.Tall, (x, y) => Differs(x, y) ? Dot.Grey(LightAt(x, y) / most, Dyed) : plain[x, y].A > 0 ? plain[x, y] with { A = 255 } : default);
    }

    /// <summary>All of it can be dyed but its outline, or all of it that is one of the colours meant.</summary>
    private static Ink Whole(Ink sheet, Func<Dot, bool>? isMeant = null)
    {
        isMeant ??= _ => true;
        var most = 0.01;
        sheet.Map(d =>
        {
            if (d.Light >= Line && isMeant(d)) most = Math.Max(most, d.Light);
            return d;
        });
        return sheet.Map(d => d.Light >= Line && isMeant(d) ? Dot.Grey(d.Light / most, Dyed) : d with { A = 255 });
    }

    private static Ink Over(Ink under, Ink over)
    {
        var both = Ink.Paint(under.Wide, under.Tall, (x, y) => under[x, y]);
        both.Put(over, 0, 0);
        return both;
    }

    /// <summary>A belt round the bottom of a shirt, and a row of the shirt left under it.</summary>
    private static Ink Belted(Ink shirt)
    {
        var (sheet, leather, buckle) = (Over(shirt, new Ink(1, 1)), new Dot(98, 62, 40), new Dot(214, 178, 92));
        // Nobody who is lying down has a belt that goes straight across.
        for (var n = 0; n < Across * (Down - 1); n++)
        {
            var (left, top) = (n % Across * Wide, n / Across * Tall);
            var (bx, by, bw, bh) = Cell(shirt, n).Bounds();
            if (bh == 0) continue;
            for (var y = by + bh - 5; y < by + bh - 3; y++)
            {
                var (from, to) = (Wide, 0);
                for (var x = bx; x < bx + bw; x++) if (shirt[left + x, top + y].A == Dyed) (from, to) = (Math.Min(from, x), Math.Max(to, x));
                for (var x = from; x <= to; x++) if (shirt[left + x, top + y].A > 0) sheet[left + x, top + y] = x - from is 3 or 4 ? buckle : y == by + bh - 5 ? leather : leather with { R = 74, G = 46 };
            }
        }
        return sheet;
    }

    private static Ink Striped(Ink shirt)
    {
        var sheet = Over(shirt, new Ink(1, 1));
        for (var y = 0; y < Tall * (Down - 1); y++)
            if (y % 4 < 2)
                for (var x = 0; x < shirt.Wide; x++)
                    if (shirt[x, y].A == Dyed) sheet[x, y] = Dot.Grey(0.25 + 0.7 * shirt[x, y].R / 255);
        return sheet;
    }

    /// <summary>Dyed down the front of it, with sleeves that aren't.</summary>
    private static Ink Vest(Ink shirt)
    {
        var (whole, sheet) = (Whole(shirt), new Ink(shirt.Wide, shirt.Tall));
        for (var n = 0; n < Across * Down; n++)
        {
            var (left, top) = (n % Across * Wide, n / Across * Tall);
            var cell = Cell(shirt, n);
            var (bx, by, bw, bh) = cell.Bounds();
            // The body of it is between the outlines of the arms: under the chin, and as wide as the bottom of it.
            var (from, to) = (Wide, 0);
            for (var x = bx; x < bx + bw; x++) if (cell[x, by + bh - 3].A > 0) (from, to) = (Math.Min(from, x), Math.Max(to, x));
            for (var y = 0; y < Tall; y++)
                for (var x = 0; x < Wide; x++)
                    if (whole[left + x, top + y] is { A: > 0 } d) sheet[left + x, top + y] = d.A == Dyed && (n >= Across * (Down - 1) || x < from || x > to - 1) ? shirt[left + x, top + y] with { A = 255 } : d;
        }
        return sheet;
    }

    /// <summary>A stick with something else on the end of it than the hoe it was drawn for.</summary>
    private static Ink Headed(Ink stick, Ink hoe, bool isSpear)
    {
        var sheet = new Ink(stick.Wide, stick.Tall);
        for (var n = 0; n < Across * Down; n++)
        {
            var (left, top) = (n % Across * Wide, n / Across * Tall);
            var (plain, headed) = (Cell(stick, n), Cell(hoe, n));
            // Where it goes round too fast to be seen there is only a streak, and the end of that is metal.
            if (n / Across == 5 && n % Across >= 4)
            {
                sheet.Put(Whole(headed, d => Math.Min(d.R, d.B) > 150), left, top);
                continue;
            }
            List<(double X, double Y)> wood = [], head = [];
            for (var y = 0; y < Tall; y++)
                for (var x = 0; x < Wide; x++)
                {
                    if (plain[x, y].A > 0) wood.Add((x, y));
                    if (headed[x, y].A > 0 && plain[x, y].A == 0) head.Add((x, y));
                }
            if (wood.Count == 0) continue;
            var middle = (X: wood.Average(p => p.X), Y: wood.Average(p => p.Y));
            var (sx, sy, sxy) = (wood.Sum(p => Math.Pow(p.X - middle.X, 2)), wood.Sum(p => Math.Pow(p.Y - middle.Y, 2)), wood.Sum(p => (p.X - middle.X) * (p.Y - middle.Y)));
            var angle = 0.5 * Math.Atan2(2 * sxy, sx - sy);
            var (ux, uy) = (Math.Cos(angle), Math.Sin(angle));
            if (head.Count > 0 && (head.Average(p => p.X) - middle.X) * ux + (head.Average(p => p.Y) - middle.Y) * uy < 0) (ux, uy) = (-ux, -uy);
            var end = wood.Max(p => (p.X - middle.X) * ux + (p.Y - middle.Y) * uy);
            for (var y = 0; y < Tall; y++)
                for (var x = 0; x < Wide; x++)
                {
                    if (plain[x, y].A > 0) sheet[left + x, top + y] = plain[x, y];
                    var (along, off) = ((x - middle.X) * ux + (y - middle.Y) * uy - end, Math.Abs(-(x - middle.X) * uy + (y - middle.Y) * ux));
                    var wide = isSpear ? along is > -2 and < 9 ? 2.4 * (1 - Math.Abs(along - 1) / 9) : along is < -2 && along > -2 * end - 8 ? 0.9 : -1 : along is > -3 and < 8 ? 3.4 - Math.Max(0, along - 4) * 0.8 : -1;
                    if (off > wide + 0.9 || wide < 0) continue;
                    if (isSpear && along < -2)
                    {
                        if (plain[x, y].A == 0 && along < -2 * end - 1) sheet[left + x, top + y] = off < 0.6 ? new Dot(104, 66, 44) : new Dot(20, 16, 24);
                    }
                    else sheet[left + x, top + y] = off > wide ? new Dot(20, 16, 24) : Dot.Grey(off < 0.7 ? 1 : 0.76, Dyed);
                }
        }
        return sheet;
    }

    /// <summary>What is left when all the rest has gone: a skull, ribs and long bones, wherever the figure has them.</summary>
    private static Ink Bones(Ink skin)
    {
        var sheet = new Ink(skin.Wide, skin.Tall);
        Dot bone = new(226, 218, 194), dull = new(172, 160, 136), dark = new(34, 26, 34), gone = new(20, 14, 22);
        for (var n = 0; n < Across * Down; n++)
        {
            var (left, top, cell) = (n % Across * Wide, n / Across * Tall, Cell(skin, n));
            var (bx, by, bw, bh) = cell.Bounds();
            if (bh == 0) continue;
            var isLying = bh < 30;
            for (var y = by; y < by + bh; y++)
                for (var x = bx; x < bx + bw; x++)
                {
                    if (cell[x, y].A == 0) continue;
                    var down = y - by;
                    // The figure has a dark line all round every part of it, and the bones are inside that.
                    var isLine = cell[x, y].Light < 0.2;
                    var deep = Math.Min(Math.Min(To(1, 0), To(-1, 0)), Math.Min(To(0, 1), To(0, -1)));
                    var isSkull = down < 14 && !isLying;
                    var ink = isLine ? dark : isSkull ? cell[x, y].Light > 0.62 ? bone : dull
                        : !isLying && down is >= 15 and < 26 && deep >= 2 ? (down & 1) == 0 ? bone : gone
                        : !isLying && down is >= 26 and < 30 && deep >= 3 ? gone
                        : deep >= 1 ? cell[x, y].Light > 0.6 ? bone : dull : dark;
                    sheet[left + x, top + y] = ink;

                    int To(int dx, int dy)
                    {
                        var far = 0;
                        while (far < 6 && cell[x + dx * far, y + dy * far] is { A: > 0 } d && d.Light >= 0.2) far++;
                        return far;
                    }
                }
        }
        return sheet;
    }

    /// <summary>In the colours one skin has where another has these.</summary>
    private static Ink Recoloured(Ink sheet, Ink from, Ink to)
    {
        var known = new Dictionary<Dot, Dictionary<Dot, int>>();
        for (var y = 0; y < Tall; y++)
            for (var x = 0; x < from.Wide; x++)
                if (from[x, y].A > 0 && to[x, y].A > 0)
                {
                    if (!known.TryGetValue(from[x, y], out var all)) known[from[x, y]] = all = [];
                    all[to[x, y]] = all.GetValueOrDefault(to[x, y]) + 1;
                }
        return sheet.Map(d => known.MinBy(k => k.Key.From(d)).Value.MaxBy(k => k.Value).Key);
    }

    private static Ink Cell(Ink sheet, int n) => sheet.Cut(n % Across * Wide, n / Across * Tall, Wide, Tall);

    /// <summary>How far to move one picture to lie best over another.</summary>
    private static (int X, int Y) Shift(Ink from, Ink to)
    {
        var (best, most) = ((0, 0), -1);
        for (var dy = -6; dy <= 6; dy++)
            for (var dx = -6; dx <= 6; dx++)
            {
                var same = 0;
                for (var y = 0; y < Tall; y++) for (var x = 0; x < Wide; x++) if (from[x, y].A > 0 && to[x + dx, y + dy].A > 0) same += from[x, y].From(to[x + dx, y + dy]) < 60 ? 2 : 1;
                if (same > most) (best, most) = ((dx, dy), same);
            }
        return best;
    }

    /// <summary>
    /// One after another: a name, how many dots there are, and for each how many to skip to get to it and its colour. After
    /// them, the top of each figure's head in every pose.
    /// </summary>
    private byte[] Pack()
    {
        using var file = new MemoryStream();
        using (var w = new BinaryWriter(new DeflateStream(file, CompressionLevel.SmallestSize, leaveOpen: true)))
        {
            w.Write(_layers.Count);
            foreach (var (name, sheet) in _layers)
            {
                if ((sheet.Wide, sheet.Tall) != (Across * Wide, Down * Tall)) throw new ArtException($"The picture for {name} is {sheet.Wide} by {sheet.Tall}, and all of them should be {Across * Wide} by {Down * Tall}.");
                var dots = Enumerable.Range(0, sheet.Wide * sheet.Tall).Where(n => sheet[n % sheet.Wide, n / sheet.Wide].A > 0).ToArray();
                w.Write(name);
                w.Write(dots.Length);
                var last = 0;
                foreach (var n in dots)
                {
                    var dot = sheet[n % sheet.Wide, n / sheet.Wide];
                    w.Write7BitEncodedInt(n - last);
                    w.Write([dot.R, dot.G, dot.B, dot.A == Dyed ? Dyed : (byte)255]);
                    last = n;
                }
            }
            foreach (var mark in new[] { "m", "f" })
            {
                var skin = _layers.First(l => l.Name == $"{mark}/skin/0").Sheet;
                for (var n = 0; n < Across * Down; n++)
                {
                    var cell = Cell(skin, n);
                    var (_, by, _, bh) = cell.Bounds();
                    var top = bh == 0 ? [] : Enumerable.Range(0, Wide).Where(x => cell[x, by].A > 0 || cell[x, by + 1].A > 0).ToArray();
                    w.Write((byte)(bh == 0 ? 0 : top.Average()));
                    w.Write((byte)by);
                }
            }
        }
        return file.ToArray();
    }
}
