using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>
/// What there is in the chests that were here before anybody came. It is worked out the first time somebody opens one, from
/// the seed of the world and where it is, and then it is theirs. A chest that has been found never fills again.
///
/// The further a ruin is from the town, and the deeper in it a chest, the more that is worth. At the bottom of the
/// biggest there are things that nobody could make for a long time yet, and often a card of somewhere like it. Where the dead have got up
/// to guard one there is more in it again, and umbrite, which there is no other way to have without digging it.
/// </summary>
internal static class Hoards
{
    /// <summary>Who made a card that was in a chest nobody had opened. There is nobody left to ask.</summary>
    public const string LongGone = "";

    /// <summary>Clicks from the town that are worth as much as a better chest is.</summary>
    private const int PerStep = 7;
    /// <summary>The most a chest can be worth, all told.</summary>
    private const int Richest = 18;
    /// <summary>How far off a place on a card can be from where the card was.</summary>
    private const int Nearest = 3, Furthest = 9;

    private static readonly Tile[] Metals = [Tile.Copper, Tile.Iron, Tile.Silver, Tile.Gold, Tile.Crystal];
    private static readonly Gear[] Kinds = [Gear.Pick, Gear.Axe, Gear.Shovel, Gear.Sword, Gear.Spear, Gear.Helm, Gear.Mail, Gear.Boots];

    /// <summary>Everything in one chest.</summary>
    /// <param name="worth">How good a chest it is, for the ruin it is in: 0 to 3.</param>
    /// <param name="seal">Makes a card that anybody can use.</param>
    public static List<(Item Item, int Count)> In(Lands lands, Site site, Spot at, int worth, Func<Card, Item?> seal)
    {
        var dice = new Dice(lands.Seed, site.Dimension, HashCodeOf(at));
        var isHaunted = !site.IsHold && lands.HasGone(site);
        var rich = Math.Min(Richest, RichnessOf(site.Dimension) + 3 * worth + (isHaunted ? 3 : 0));
        var holds = new List<(Item, int)> { (Tile.Lamp, dice.Between(1, 2 + worth)), (MetalFor(rich, dice), dice.Between(3, 6) * (1 + worth)) };
        if (worth > 0) holds.Add((MetalFor(rich - 3, dice), dice.Between(4, 8) * worth));
        if (dice.Chance(0.35f + 0.3f * worth)) holds.Add((GearFor(rich, dice), 1));
        if (worth == 3) holds.AddRange([(GearFor(rich + 2, dice), 1), (Tile.Crystal, dice.Between(3, 6) + rich / 2)]);
        if (isHaunted) holds.Add((Tile.Umbrite, dice.Between(2, 4) + 2 * worth));
        if (dice.Chance(0.5f)) holds.Add((Good.Dust, dice.Between(2, 5)));
        if (dice.Chance(0.25f * worth)) holds.Add((dice.Of<Part>(Part.GroundTrack, Part.WallTrack, Part.Wire), dice.Between(8, 20)));
        if (dice.Chance(0.12f * worth)) holds.Add((dice.Of<Part>(Part.Burner, Part.WindGenerator, Part.SolarPanel, Part.WallRotator, Part.Grinder), 1));
        if (worth > 1 && dice.Chance(0.18f * worth) && MapFrom(lands, site, HashCodeOf(at), seal) is { } map) holds.Add((map, 1));
        return holds;
    }

    /// <summary>What a bandit has on them that was somebody else's before.</summary>
    public static List<(Item Item, int Count)> OnBandit(DimensionId id, BeastKind kind, bool isCorrupted, Random random)
    {
        var rich = RichnessOf(id) + (kind == BeastKind.BanditChief ? 4 : 0) + (isCorrupted ? 3 : 0);
        var dice = new Dice((ulong)random.NextInt64(), id, 0);
        var holds = new List<(Item, int)> { (MetalFor(rich, dice), dice.Between(1, 3)), (Good.Money, dice.Between(2, 4) + rich / 2) };
        if (dice.Chance(kind == BeastKind.BanditChief ? 1 : isCorrupted ? 0.16f : 0.08f)) holds.Add((GearFor(rich, dice), 1));
        if (kind == BeastKind.BanditChief) holds.Add((Tile.Gold, dice.Between(4, 8) + rich));
        return holds;
    }

    /// <summary>What somebody who lives by taking things has to fight with, so far from the town.</summary>
    public static Grade GradeOf(DimensionId id, bool isCorrupted) => GradeFor(RichnessOf(id) + (isCorrupted ? 5 : 2));

    private static int RichnessOf(DimensionId id) => id.ClicksTo(Town.Dimension) / PerStep;

    private static Grade GradeFor(int rich) => (Grade)Math.Clamp((int)Grade.Copper + rich / 2, (int)Grade.Copper, (int)Grade.EnhancedCrystal);

    private static Item GearFor(int rich, Dice dice) => new(dice.Of<Gear>(Kinds), GradeFor(rich + dice.Between(-1, 2)));

    private static Tile MetalFor(int rich, Dice dice) => Metals[Math.Clamp((rich + dice.Between(-1, 2)) / 4, 0, Metals.Length - 1)];

    /// <summary>A card of the way in to somewhere big, that nobody has been to since whoever made it.</summary>
    private static Item? MapFrom(Lands lands, Site site, int what, Func<Card, Item?> seal) =>
        lands.Sites.Somewhere(site.Dimension, Nearest, Furthest, s => s.IsDeep && s.Key != site.Key, what) is { } there ? seal(new Card(there.Dimension, there.Door, there.Level)) : null;

    private static int HashCodeOf(Spot at) => at.X * Column.Height + at.Row;
}
