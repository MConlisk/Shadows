namespace Shadows.Art;

/// <summary>Whatever is alive, or was, and isn't put together from layers. Each is a row of pictures, one for each moment.</summary>
internal static class Life
{
    public static void Gather(Packs packs, Atlas atlas)
    {
        var coats = new[] { ("Boar/Idle/Idle-Sheet", "Boar/Walk/Walk-Base-Sheet", "Boar/Run/Run-Sheet"), ("Idle-Sheet-export-Back", "Walk-Base-SheetBlack", "Run-Sheet-Black"), ("Idle-Sheet-White", "Walk-Base-Sheet-White", "Run-Sheet-White") };
        for (var n = 0; n < coats.Length; n++)
        {
            var (idle, walk, run) = coats[n];
            foreach (var (name, sheet) in new[] { ("idle", idle), ("walk", walk), ("run", run) }) atlas.Add($"boar/{n}/{name}", Row(packs[sheet], 0, 0, 48, 32));
        }
        foreach (var (name, sheet) in new[] { ("hound/0", "GandalfHardcore doggy sheet 5"), ("hound/1", "GandalfHardcore doggy sheet 2"), ("dog", "GandalfHardcore doggy sheet 3"), ("fox", "GandalfHardcore fox"), ("cat", "GandalfHardcore fat cat") })
        {
            foreach (var (what, row) in new[] { ("idle", 0), ("run", 32) })
            {
                var all = Row(packs[sheet], 0, row, 32, 32);
                atlas.Add($"{name}/{what}", all);
                // Eyes that can be seen in the dark: whatever is as good as white, up where its head is.
                if (name.StartsWith("hound", StringComparison.Ordinal)) atlas.Add($"{name}/{what}/eye", Ink.Paint(all.Wide, all.Tall, (x, y) => all[x, y].Light > 0.8 && x % 32 > 20 ? all[x, y] : default));
            }
        }
        atlas.Add("snail/walk", Row(packs["Snail/walk-Sheet"], 0, 0, 48, 32));
        atlas.Add("snail/hide", Row(packs["Snail/Hide-Sheet"], 0, 0, 48, 32));
        // Drawn in, it goes over and over.
        var shell = packs["Snail/Hide-Sheet"].Cut(7 * 48 + 9, 0, 32, 32);
        var (left, top, wide, tall) = shell.Bounds();
        var roll = new Ink(4 * 24, 24);
        for (var n = 0; n < 4; n++)
        {
            var turned = shell.Cut(left, top, wide, tall);
            for (var quarter = 0; quarter < n; quarter++) turned = turned.Quarter();
            roll.Put(turned, n * 24 + (24 - turned.Wide) / 2, 24 - turned.Tall);
        }
        atlas.Add("snail/roll", roll);
        foreach (var (n, colour) in new[] { "blue", "green", "red" }.Index())
            foreach (var (row, what) in new[] { "idle", "hop", "die" }.Index()) atlas.Add($"slime/{n}/{what}", Row(packs[$"Slime {colour}"], 0, row * 32, 32, 32));
        atlas.Add("wisp", Row(packs["Wisp with outline"], 0, 0, 32, 32));
        foreach (var (n, sheet) in new[] { "GandalfHardcore Archer black sheet", "GandalfHardcore Archer brown sheet", "GandalfHardcore Archer green sheet" }.Index()) atlas.Add($"archer/{n}", packs[sheet]);
        atlas.Add("arrow", packs["arrow"]);
        atlas.Add("blow", Row(packs["Character effects blood"], 0, 0, 80, 64));
        atlas.Add("blow/black", Row(packs["Character effects blood green"], 0, 0, 80, 64));
        atlas.Add("cheer", Row(packs["Character effects stars"], 0, 0, 80, 64));
    }

    /// <summary>As many of a row of pictures as have anything in them.</summary>
    private static Ink Row(Ink sheet, int x, int y, int wide, int tall)
    {
        var many = 0;
        while (x + (many + 1) * wide <= sheet.Wide && Has(sheet, x + many * wide, y, wide, tall)) many++;
        return many > 0 ? sheet.Cut(x, y, many * wide, tall) : throw new ArtException("There is nothing in a row where there should be something alive.");
    }

    private static bool Has(Ink sheet, int x, int y, int wide, int tall)
    {
        for (var cy = 0; cy < tall; cy++)
            for (var cx = 0; cx < wide; cx++)
                if (sheet[x + cx, y + cy].A > 0) return true;
        return false;
    }
}
