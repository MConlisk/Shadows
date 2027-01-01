using Microsoft.Xna.Framework;
using Shadows.Core.Generation;
using Shadows.Core.Play;

namespace Shadows.Game.Look;

/// <summary>
/// How everybody looks who isn't a player: those who live in the town, vendors, bandits and the dead. It can be told from who
/// they are, so nobody has to send it. Bandits dress to be hidden, and in a few ways only, so anyone who has seen one knows
/// the next from anybody else.
/// </summary>
internal static class Cast
{
    /// <summary>The dyes, by where they are in the row of them.</summary>
    private const int Slate = 0, Blue = 1, Sky = 2, Teal = 3, Green = 4, Gold = 6, Orange = 7, Red = 9, Purple = 11, Brown = 12, Tan = 13, Cream = 14, Charcoal = 15;

    /// <summary>What the blade of one that the corruption has got into looks like, and what is left of one that has been in the ground.</summary>
    public static readonly Color BlackBlade = new(112, 84, 156), Rust = new(150, 104, 82);

    private static readonly Item OldSword = new(Gear.Sword, Grade.Iron), OldSpear = new(Gear.Spear, Grade.Iron);

    private static readonly (Hat Hat, int Hats, int Top, int Tops, int Trousers, int Cape)[] Ways =
        [(Hat.Scarf, Red, 2, Charcoal, Brown, 0), (Hat.Goggles, Charcoal, 2, Brown, Charcoal, 0), (Hat.Scarf, Charcoal, 0, Red, Charcoal, Charcoal), (Hat.Mask, Charcoal, 3, Charcoal, Brown, 0)];

    /// <summary>Those in the town who have work for anyone who wants it.</summary>
    public static Guise Of(Trade trade) => trade switch
    {
        Trade.Hunting => new(Person(0, 2, Hair.LongBeard, 8, Hat.Feathered, Green, 2, Brown, 0, Charcoal, Green), new Outfit(new Item(Gear.Spear, Grade.Iron), null, null, null)),
        Trade.Gathering => new(Person(1, 1, Hair.Braided, 3, Hat.Straw, Tan, 0, Teal, 0, Brown), Back: "basket"),
        Trade.Insurance => new(Person(0, 1, Hair.Short, 2, Hat.Chaperon, Blue, 1, Slate, 0, Charcoal, Blue), Back: "pack"),
        _ => new(Person(0, 1, Hair.LongBeard, 8, Hat.Witch, Purple, 1, Purple, 0, Charcoal, Purple), HasLantern: true),
    };

    /// <summary>Somebody with more on their back than anyone should have, all of it for sale. What it is can be told from their hat.</summary>
    public static Guise Of(VendorKind trade, Looks looks)
    {
        var (hat, colour) = trade switch
        {
            VendorKind.Cryptographer => (Hat.Beak, Purple),
            VendorKind.Prospector => (Hat.Miner, Gold),
            VendorKind.Trapper => (Hat.Feathered, Brown),
            VendorKind.Gardener => (Hat.Straw, Green),
            VendorKind.Appraiser => (Hat.Goggles, Teal),
            VendorKind.Salesman => (Hat.Chaperon, Gold),
            _ => (Hat.Goggles, Sky),
        };
        return new(looks.With(Feature.Hat, (int)hat).With(Feature.HatColour, colour).With(Feature.TopColour, colour).With(Feature.Cape, 0), Back: "pack");
    }

    /// <summary>Somebody who was a person once, or still is if not a good one. Nothing for anyone else.</summary>
    public static (Guise Guise, Color? Metal)? Of(Sighting who)
    {
        var (n, arms) = (who.Id, Bestiary.ArmsOf(who.Dimension, who.IsCorrupted));
        // All of these look the same once they are black, but for the shape of them.
        if (who.IsCorrupted) n %= 2 * Ways.Length;
        switch (who.Kind)
        {
            case null: return (new(who.Looks, who.Outfit, HasLantern: true), null);
            case BeastKind.BanditChief:
                return (new(Person(0, n % 4, Hair.Beard, 0, Hat.None, 0, 2, Red, 0, Charcoal, Red), new Outfit(new Item(Gear.Sword, arms), Grade.Gold, arms, arms)), who.IsCorrupted ? BlackBlade : null);
            case BeastKind.Bandit:
                var (hat, hats, top, tops, trousers, cape) = Ways[n % Ways.Length];
                return (new(Person(0, n / Ways.Length % 5, n % 2 == 0 ? Hair.Short : Hair.Beard, n % 3, hat, hats, top, tops, 0, trousers, cape), new Outfit(new Item(n % 3 == 0 ? Gear.Spear : Gear.Sword, arms), null, null, null)), who.IsCorrupted ? BlackBlade : null);
            case BeastKind.Husk:
                return (new(Person(n % 2, 0, n % 3 == 0 ? Hair.Long : Hair.None, 6, Hat.None, 0, n % 2 == 0 ? 4 : 0, Tan, n % 2 == 0 ? 2 : 0, n % 4 < 2 ? Brown : Slate), Flesh: Flesh.Zombie), null);
            case BeastKind.Skeleton:
                return (new(default, new Outfit(n % 4 == 0 ? OldSpear : OldSword, n % 3 == 0 ? Grade.Copper : null, null, null), Flesh.Bones), Rust);
            case BeastKind.Ghast:
                return (new(Person(n % 2, 0, n % 2 == 0 ? Hair.LongBeard : Hair.Long, 8, Hat.None, 0, n % 2 == 0 ? 0 : 3, Cream, 0, Cream), Flesh: Flesh.Ghost), null);
            default: return null;
        }
    }

    /// <summary>What shines out of the eyes of the dead.</summary>
    public static Color? EyesOf(BeastKind? kind) => kind switch
    {
        BeastKind.Husk => new Color(255, 214, 120),
        BeastKind.Skeleton or BeastKind.Ghast => Taint.Lightning,
        _ => null,
    };

    private static Looks Person(int figure, int skin, Hair hair, int hairs, Hat hat, int hats, int top, int tops, int legs, int trousers, int cape = 0) =>
        Looks.Features.Zip([figure, skin, 0, (int)hair, hairs, (int)hat, hats, top, tops, legs, trousers, cape]).Aggregate(default(Looks), (looks, f) => looks.With(f.First, f.Second));
}
