using System.Globalization;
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
        Assert.All(Manual.Descendants("a").Select(a => a.Attribute("href")!.Value).Where(to => !to.StartsWith("https://", StringComparison.Ordinal)), to => Assert.Contains(to[1..], places));
        // And everything there is to read is in the contents.
        Assert.Equal(Manual.Descendants("section").Select(s => $"#{s.Attribute("id")!.Value}"), Manual.Descendants("nav").Descendants("a").Select(a => a.Attribute("href")!.Value));
    }

    [Fact]
    public void It_has_every_dial_in_its_place() => Says("dial-table", Enum.GetValues<Dial>().Select(d => (string[])[$"{d}", .. new[] { 1, 5, 9, 13 }.Select(number => DialWords.Of(d, number - 1))]));

    /// <summary>What it says about where beasts live, checked against where they do.</summary>
    [Fact]
    public void It_says_on_which_numbers_each_beast_is_found()
    {
        foreach (var (beast, dial, from, to) in new[] { (BeastKind.Tusker, Dial.Light, 13, 5), (BeastKind.Gloamhound, Dial.Light, 6, 12), (BeastKind.Lampmoth, Dial.Growth, 3, 9), (BeastKind.Husk, Dial.Air, 8, 12) })
        {
            var where = Rows("beast-table").Single(r => r[0] == Words.Of(beast))[1];
            Assert.Contains($"{from} to {to} on {dial}", where, StringComparison.Ordinal);
            foreach (var notch in Enumerable.Range(0, DimensionId.Notches))
            {
                var number = DialWords.Number(notch);
                Assert.Equal(from < to ? number >= from && number <= to : number >= from || number <= to, Bestiary.LivingIn(DimensionId.Top.With(dial, notch), 0).Contains(beast));
            }
        }
    }

    [Fact]
    public void Every_notch_has_a_name_and_the_next_one_along_has_another_unless_nothing_can_be_told_between_them() =>
        Assert.All(Enum.GetValues<Dial>(), dial => Assert.True(Enumerable.Range(0, DimensionId.Notches).Count(n => DialWords.Of(dial, n) == DialWords.Of(dial, n + 1)) <= 3, $"{dial}"));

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
    public void It_says_how_the_darkness_spreads_and_how_cards_work()
    {
        var (darkness, cards) = (Text("darkness"), Text("shadow"));
        Assert.Contains($"takes {Darkness.Wither} health a second", darkness, StringComparison.Ordinal);
        Assert.Contains($"A lamp keeps it off for {Journey.LampReach} squares", darkness, StringComparison.Ordinal);
        Assert.Contains($"one click up every {Darkness.PerClick / 60} minutes", darkness, StringComparison.Ordinal);
        Assert.Contains($"{(Blight.Most - Darkness.AtFirst) * Darkness.PerClick / 3600} hours of play", darkness, StringComparison.Ordinal);
        Assert.Contains($"After {Darkness.Rest / 3600} hours of play it comes back", darkness, StringComparison.Ordinal);
        Assert.Contains($"A click takes {Curtain.ColumnsPerClick} squares", cards, StringComparison.Ordinal);
        Assert.Contains($"A click takes {Curtain.ColumnsPerPull} squares with a card", cards, StringComparison.Ordinal);
        Assert.Contains($"You can have {Deck.Most}.", cards, StringComparison.Ordinal);

        static string Text(string id) => Manual.Descendants("section").Single(e => e.Attribute("id")!.Value == id).Value;
    }

    [Fact]
    public void It_says_what_each_class_is_for() => Says("classes", Character.Classes.Select(c => new[] { Words.Of(c), Words.Start(c) }));

    [Fact]
    public void It_says_what_each_beast_is_like() => Says("beast-table",
        from beast in Enum.GetValues<BeastKind>() let nature = Bestiary.Of(beast)
        select new[] { Words.Of(beast), null, Words.Some(nature.Leaves.What, nature.Leaves.Count) is var some && nature.Leaves.Count == 1 ? $"1 {some}" : some, $"{nature.Health}", $"{nature.Harm}" });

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
