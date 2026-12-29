using Microsoft.Xna.Framework;
using Shadows.Core.Play;

namespace Shadows.Game.Look;

/// <summary>
/// What bandits look like, which can be told from who they are, so nobody has to send it. They dress to be hidden, and in
/// a few ways only: anyone who has seen one knows the next from anybody else. The corruption leaves little of it (<see cref="Taint"/>).
/// </summary>
internal static class Rogues
{
    /// <summary>What the blade of one that the corruption has got into looks like.</summary>
    public static readonly Color BlackBlade = new(112, 84, 156);

    private const int Red = 9, Brown = 12, Black = 15;
    private static readonly (Headwear Head, Clothes Clothes, int Colour, int Legs)[] Ways =
        [(Headwear.Hood, Clothes.Cloak, Black, Brown), (Headwear.Band, Clothes.Vest, Brown, Black), (Headwear.Hood, Clothes.Poncho, Brown, Black), (Headwear.Band, Clothes.Coat, Black, Brown)];

    public static Looks LooksOf(Sighting who)
    {
        var isChief = who.Kind == BeastKind.BanditChief;
        var (head, clothes, colour, legs) = isChief ? (Headwear.None, Clothes.Cloak, Red, Black) : Ways[who.Id % Ways.Length];
        return Looks.Features.Zip([
            who.Id / Ways.Length % 5, (int)(isChief ? Hair.Long : Hair.Cropped), who.Id % 3, (int)(isChief ? Beard.Full : who.Id % 2 == 0 ? Beard.Stubble : Beard.None),
            (int)head, (int)clothes, colour, Red, legs,
        ]).Aggregate(default(Looks), (looks, f) => looks.With(f.First, f.Second));
    }

    public static Outfit OutfitOf(Sighting who)
    {
        var grade = Bestiary.ArmsOf(who.Dimension, who.IsCorrupted);
        return who.Kind switch
        {
            BeastKind.BanditChief => new(new Item(Gear.Sword, grade), grade, grade, grade),
            // A bow is drawn apart from them.
            BeastKind.BanditArcher => default,
            _ => new(new Item(who.Id % 3 == 0 ? Gear.Spear : Gear.Sword, grade), null, null, null),
        };
    }
}
