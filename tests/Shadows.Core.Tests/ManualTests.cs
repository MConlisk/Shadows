using System.Buffers.Binary;
using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Shadows.Core.Dimensions;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game;

namespace Shadows.Core.Tests;

/// <summary>What the manual says is what the game does. Change a rule, and whichever of these fails says which line to change with it.</summary>
public class ManualTests
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "docs");
    private static readonly XDocument Manual = XDocument.Load(Path.Combine(Folder, "manual.html"));

    [Fact]
    public void Every_picture_and_every_link_leads_somewhere()
    {
        var places = Manual.Descendants().Attributes("id").Select(id => id.Value).ToArray();
        Assert.Equal(places.Distinct(), places);
        Assert.All(Manual.Descendants("img"), picture => Assert.True(File.Exists(Path.Combine(Folder, picture.Attribute("src")!.Value)), $"There is no {picture.Attribute("src")!.Value}."));
        Assert.All(Manual.Descendants("img"), picture => Assert.Equal(SizeOf(picture.Attribute("src")!.Value), ((int)picture.Attribute("width")!, (int)picture.Attribute("height")!)));
        Assert.All(Manual.Descendants("a").Select(a => a.Attribute("href")!.Value).Where(to => !to.StartsWith("https://", StringComparison.Ordinal)), to => Assert.Contains(to[1..], places));
        // And everything there is to read is in the contents.
        Assert.Equal(Manual.Descendants("section").Select(s => $"#{s.Attribute("id")!.Value}"), Manual.Descendants("nav").Descendants("a").Select(a => a.Attribute("href")!.Value));

        static (int Wide, int Tall) SizeOf(string png)
        {
            var header = File.ReadAllBytes(Path.Combine(Folder, png)).AsSpan(16, 8);
            return (BinaryPrimitives.ReadInt32BigEndian(header), BinaryPrimitives.ReadInt32BigEndian(header[4..]));
        }
    }

    /// <summary>
    /// What players get is a PDF, which is made from this manual and its pictures by <c>tools/manual.js</c>. That writes into it what
    /// it was made from. If this fails, something has changed since: run it again.
    /// </summary>
    [Fact]
    public void The_pdf_that_goes_out_with_the_game_is_made_from_this()
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes(File.ReadAllText(Path.Combine(Folder, "manual.html")).ReplaceLineEndings("\n")));
        hash.AppendData(Encoding.UTF8.GetBytes(typeof(Realm).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0]));
        foreach (var picture in Manual.Descendants("img")) hash.AppendData(File.ReadAllBytes(Path.Combine(Folder, picture.Attribute("src")!.Value)));
        var pdf = File.ReadAllText(Path.Combine(Folder, "manual.pdf"), Encoding.Latin1);
        Assert.StartsWith("%PDF-", pdf, StringComparison.Ordinal);
        Assert.Contains($"% made from {Convert.ToHexStringLower(hash.GetHashAndReset())}\n", pdf[^400..], StringComparison.Ordinal);
    }

    /// <summary>
    /// How anybody gets from one dimension to the next is for them to find out. Nothing they can read says anything about it:
    /// not the manual, not the page about the game, and nothing anyone or anything in the game says.
    /// </summary>
    [Fact]
    public void Nothing_that_players_read_says_how_shadow_works()
    {
        var told = from kind in Enum.GetValues<NoticeKind>() from a in Enumerable.Range(0, 13) from b in Enumerable.Range(0, 13) select Words.Of(new Notice(kind, "birch", a, b), "ash");
        var asked = from beast in Enum.GetValues<BeastKind>() from far in Enumerable.Range(0, 61) select new Quest(beast, Tile.Air, 1, far, 1, 1);
        string[] all =
        [
            Manual.Root!.Value, File.ReadAllText(Path.Combine(Folder, "README.md")), .. told, .. Words.Lore(true, 0.1), .. Words.Lore(false, 0.9),
            .. asked.SelectMany(q => new[] { Words.Of(q), Words.Where(q) }), .. Enumerable.Range(0, 97).Select(n => Words.Whereabouts(new DimensionId(Noisy(n)))),
            .. Enum.GetValues<Idle>().Select(i => Words.Running(Part.SolarPanel, false, i, null)), .. Enum.GetValues<ClaimOutcome>().Select(o => Words.Foreseen(o, new Stronghold([new Claim("ash", Any.Middle, 0, 9, 9, 9)]), "ash")),
        ];
        Assert.All(all, words => Assert.DoesNotMatch(@"(?i)\bdials?\b|\bnotch|\bcombination|\bclicks? (away|from|up|down|off)\b|\d+ clicks?\b|\bone click\b|clockwise", words));

        static ulong Noisy(int n) => ((ulong)Core.Generation.Noise.Hash(3, n, 1) << 20 ^ Core.Generation.Noise.Hash(3, n, 2)) % DimensionId.Count;
    }

    /// <summary>What it says about where beasts live is what the people who want them hunted say.</summary>
    [Fact]
    public void It_says_where_each_beast_is_found() =>
        Assert.All(Enum.GetValues<BeastKind>().Where(b => !b.IsBandit()), beast => Assert.Equal(Words.Where(new Quest(beast, Tile.Air, 1, 0, 1, 1)), Rows("beast-table").Single(r => r[0] == Words.Of(beast))[1]));

    [Fact]
    public void It_says_what_each_kind_of_rock_takes() => Says("rock",
        from tile in Enum.GetValues<Tile>() where Tools.For(tile)?.Least is not null group tile by Tools.For(tile)!.Value into kind
        orderby kind.Key.Least select new[] { Listed(kind.Order().Select(Words.Of)), Words.Some(new Item(kind.Key.Tool, kind.Key.Least!.Value), 1) });

    [Fact]
    public void It_says_what_everything_is_made_from()
    {
        Says("made-work", from r in Made(Station.Hands).Concat(Made(Station.WorkBench)) select new[] { r.At == Station.Hands ? "by hand" : $"{r.Level}", Words.Some(r.Makes, r.Count), Needs(r.Needs) });
        Says("made-builder", from r in Made(Station.BuilderBench) select new[] { $"{r.Level}", Words.Some(r.Makes, r.Count), Needs(r.Needs), r.Skill == 0 ? "" : $"{r.Skill}", r.Master == CharacterClass.None ? "anyone" : Words.Of(r.Master) });
        // Whatever isn't in those two is gear, and has tables of its own.
        Assert.Equal(Craft.All.Count(r => r.Makes.AsGear is null or (Gear.Cutter, _)), Rows("made-work").Length + Rows("made-builder").Length);

        static IEnumerable<Recipe> Made(Station at) => Craft.At(at).Where(r => r.Makes.AsGear is null or (Gear.Cutter, _));
    }

    [Fact]
    public void It_says_what_every_bench_takes_to_make_better()
    {
        Says("upgrades", from bench in new[] { Station.WorkBench, Station.BuilderBench, Station.AdvancedBench, Station.WeaponBench }
                         from level in Enumerable.Range(2, Craft.TopLevel(bench) - 1)
                         let then = Craft.GradesAt(bench, level)
                         select (string[])[bench == Station.WeaponBench ? "weapon or armor bench" : Words.Of(bench), $"{level}", Needs(Craft.Upgrade(bench, level)), .. then.Count > 0 ? new[] { Listed(then.Select(Words.Of)) } : []]);
        // Those two go by the same amounts, and so share their lines.
        Assert.Equal(Craft.TopLevel(Station.WeaponBench), Craft.TopLevel(Station.ArmorBench));
        Assert.All(Enumerable.Range(2, Craft.TopLevel(Station.ArmorBench) - 1), level => Assert.Equal(Craft.Upgrade(Station.WeaponBench, level), Craft.Upgrade(Station.ArmorBench, level)));
    }

    [Fact]
    public void It_says_what_gear_takes_and_what_it_is_worth()
    {
        Says("gear-table", from gear in Enum.GetValues<Gear>() where gear != Gear.Cutter
                           select new[] { gear.ToString().ToLowerInvariant(), Metal(gear, Grade.Copper), Metal(gear, Grade.EnhancedCopper), Words.Of(Grades.ToUse(new Item(gear, Grade.Copper))!.Value.Kind) });
        Says("grades", from grade in Enum.GetValues<Grade>() let made = grade.Making()
                       select new[] { Words.Of(grade), made.Harm > 0 ? $"×{made.Speed.ToString(CultureInfo.InvariantCulture)}" : "", made.Harm > 0 ? $"{made.Harm}" : "", made.Armor > 0 ? $"{100 - 10000 / (100 + made.Armor):0}%" : "", grade.Asks() > 0 ? $"{grade.Asks()}" : "" });

        static string Metal(Gear gear, Grade grade) => Needs(Craft.All.Single(r => r.Makes == new Item(gear, grade)).Needs).Replace("copper", "metal", StringComparison.Ordinal);
    }

    [Fact]
    public void It_says_what_the_darkness_does_and_what_cards_are_for()
    {
        var (darkness, cards, vendors) = (Text("darkness"), Text("shadow"), Text("vendors"));
        Assert.Contains($"up to {Darkness.Wither} health a second", darkness, StringComparison.Ordinal);
        Assert.Contains($"A lamp keeps it off for {Journey.LampReach} squares", darkness, StringComparison.Ordinal);
        Assert.Contains($"{Blight.Most * Darkness.PerClick / 3600} hours of play", darkness, StringComparison.Ordinal);
        Assert.Contains($"over the next {Blight.Regrowth * Darkness.PerClick / 3600} hours of play", darkness, StringComparison.Ordinal);
        Assert.Contains($"about {-Blight.Cleared * Darkness.PerClick / 60} minutes with none of it", darkness, StringComparison.Ordinal);
        Assert.Contains($"1 wood and 1 stone for every {Mend.SquaresEach} squares", Text("claims"), StringComparison.Ordinal);
        Assert.Contains($"You can have {Deck.Most}.", cards, StringComparison.Ordinal);
        Assert.Contains($"{Lodging.Wide} squares wide and {Lodging.Tall} tall", vendors, StringComparison.Ordinal);
        Assert.Contains($"{Lodging.Least} squares", vendors, StringComparison.Ordinal);
        Assert.Contains($"More than {Lodging.Most} is a hall", vendors, StringComparison.Ordinal);
        Assert.Contains($"about {Vendors.Stay / 3600} hours", vendors, StringComparison.Ordinal);

        static string Text(string id) => Manual.Descendants("section").Single(e => e.Attribute("id")!.Value == id).Value;
    }

    [Fact]
    public void It_says_all_that_each_vendor_may_have()
    {
        var rows = Rows("vendor-table").ToDictionary(r => r[0], r => r[1]);
        // The insurance agent's people come when sent for, and never trade, so no household ever has one.
        var kinds = Enum.GetValues<VendorKind>().Where(k => k is not (VendorKind.Appraiser or VendorKind.Salesman)).ToArray();
        Assert.Equal(kinds.Select(Words.Of).Order(), rows.Keys.Order());
        foreach (var kind in kinds)
            foreach (var thing in Enumerable.Range(0, 200).SelectMany(visit => Wares.Of(1, kind, visit)).Select(d => Words.Of(d.Gives)).Distinct()) Assert.Contains(thing, rows[Words.Of(kind)], StringComparison.Ordinal);
    }

    [Fact]
    public void It_says_what_each_class_is_for() => Says("classes", Character.Classes.Select(c => new[] { Words.Of(c), Words.Start(c) }));

    [Fact]
    public void It_says_what_each_beast_is_like() => Says("beast-table",
        from beast in Enum.GetValues<BeastKind>() where !beast.IsBandit() let nature = Bestiary.Of(beast)
        select new[] { Words.Of(beast), null, string.Join(", ", nature.Leaves.Where(l => l.Count > 0).Select(l => $"{l.Count} {Words.Of((Item)l.What)}")), $"{nature.Health}", $"{nature.Harm}" });

    [Fact]
    public void It_says_what_bandits_are_like() => Says("bandit-table",
        from kind in Enum.GetValues<BeastKind>() where kind.IsBandit() let nature = Bestiary.Of(kind) select new[] { Words.Of(kind), $"{nature.Health}", $"{nature.Harm}" });

    [Fact]
    public void It_says_what_every_ruin_and_every_trap_is()
    {
        Assert.Equal(Enum.GetValues<Shadows.Core.Generation.SiteKind>().Where(k => k != Shadows.Core.Generation.SiteKind.Hold).Select(k => Spaced($"{k}")), Rows("ruin-table").Select(r => r[0]));
        static string Spaced(string name) => string.Concat(name.Select((c, n) => n > 0 && char.IsUpper(c) ? $" {char.ToLowerInvariant(c)}" : $"{char.ToLowerInvariant(c)}"));
        Says("trap-table", from tile in Enum.GetValues<Tile>() where tile.IsTrap() select new[] { Words.Of(tile) });
    }

    [Fact]
    public void It_says_what_makes_power_and_what_a_grinder_makes()
    {
        Says("generators", from part in Enum.GetValues<Part>() where part.IsGenerator() orderby part.Power() descending select new[] { Words.Of(part), $"{part.Power()}" });
        Says("grinding", from g in Grinding.All select new[] { $"{g.Takes} {Words.Of(g.Raw)}", $"{g.Count} {Words.Of(g.Makes)}" });
    }

    /// <summary>Checks a table line by line. What the rules have nothing to say about can be left off the end, or be null.</summary>
    private static void Says(string table, IEnumerable<string?[]> truth)
    {
        var (rows, lines) = (Rows(table), truth.ToArray());
        Assert.Equal(lines.Select(l => l[0]), rows.Select(r => r[0]));
        foreach (var (row, line) in rows.Zip(lines))
            Assert.Equal(string.Join(" | ", line.Select((words, n) => words ?? row[n])), string.Join(" | ", row.Take(line.Length)));
    }

    private static string[][] Rows(string table) =>
        [.. Manual.Descendants("table").Single(t => t.Attribute("id")?.Value == table).Element("tbody")!.Elements("tr").Select(r => r.Elements("td").Select(c => c.Value.Replace('’', '\'')).ToArray())];

    private static string Needs(IEnumerable<(Item Item, int Count)> needs) => string.Join(", ", needs.Select(n => $"{n.Count} {Words.Of(n.Item)}"));

    private static string Listed(IEnumerable<string> words) => string.Join(" and ", words);
}
