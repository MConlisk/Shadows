using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Game;

/// <summary>Everything the game says. The rules deal in kinds and numbers; this is where they become sentences.</summary>
internal static class Words
{
    public static string Of(Notice n) => n.Kind switch
    {
        NoticeKind.Claimed => $"This land is yours, {n.A} squares of it. Shadow can't cross it now.",
        NoticeKind.StoneInUse => "Your claim stone is already standing. Dig it up to move it.",
        NoticeKind.TooClose => "Someone else's land is here, or too near.",
        NoticeKind.InShadow => "You are between dimensions. Walk on until you have arrived, then claim.",
        NoticeKind.StoneBack when n.Who.Length > 0 => $"{n.Who} has broken your claim stone! It is back in your hands, and the land it held is wild.",
        NoticeKind.StoneBack => "Your claim stone is back in your hands. The land it held is wild again.",
        NoticeKind.Echo => "That was only an echo of something built in a dimension nearby. There is nothing in it to keep.",
        NoticeKind.QuestTaken => "Taken. It is on your list until you bring it back done.",
        NoticeKind.LogFull => $"You have {QuestLog.Most} jobs already. Finish one, or give one up.",
        NoticeKind.QuestDone => $"Well done! Your claim now reaches {Count(n.A, "square")} further each way, and here {(n.B == 1 ? "is a lamp" : $"are {n.B} lamps")}.",
        NoticeKind.Fell when n.Who.Length > 0 => $"{n.Who} brought you down.",
        NoticeKind.Fell => $"A {Of((BeastKind)(n.A - 1))} brought you down.",
        NoticeKind.Felled => $"You brought down {n.Who}.",
        NoticeKind.Counted => n.A >= n.B ? $"That's all {n.B}. Marrow will want to hear of it." : $"{n.A} of {n.B}.",
        _ => "",
    };

    public static string Of(BeastKind kind) => kind.ToString().ToLowerInvariant();

    public static string Many(BeastKind kind) => $"{Of(kind)}s";

    public static string Of(Tile tile) => tile switch
    {
        Tile.ClaimStone => "claim stone",
        Tile.Crystal => "crystal",
        _ => tile.ToString().ToLowerInvariant(),
    };

    public static string Of(Quest quest) =>
        quest.Beast is { } beast ? $"Hunt {quest.Count} {Many(beast)}{(quest.Far > 0 ? $", {quest.Far} clicks from town or further" : "")}" : $"Bring {quest.Count} {Of(quest.Tile)}";

    public static string Short(Quest quest) => quest.Beast is { } beast ? Many(beast) : Of(quest.Tile);

    public static string Reward(Quest quest) => $"+{quest.Land} land, {quest.Lamps} lamps";

    /// <summary>Where something is found, as a dial to turn.</summary>
    public static string Where(Quest quest) => quest.Beast switch
    {
        BeastKind.Tusker => "In the open, where Light is 7 or less.",
        BeastKind.Gloamhound => "In the open, where Light is 8 or more.",
        BeastKind.Lampmoth => "In the open, where Growth is 8 or more.",
        BeastKind.Husk => "Where Air is 3 or less, or far below ground.",
        BeastKind.Skitter => "In caves, anywhere.",
        _ => quest.Tile switch
        {
            Tile.Wood => "Cut trees. Turn Growth up to find more.",
            Tile.Stone => "Under the soil, anywhere.",
            Tile.Sand => "By water. Turn Water up to find more.",
            _ => "Underground. Turn Ore up to find more.",
        },
    };

    /// <summary>What Wick knows. One thing each time, starting with what is most use now.</summary>
    public static IReadOnlyList<string> Lore(bool hasClaim) =>
    [
        hasClaim
            ? "Your land can't be split by shadow, so nobody can slip past your walls. They have to come over the border on foot. Still, no wall lasts for ever."
            : "Find a dimension you like, stand where you'd make a home, take out your claim stone and set it down. Each of us gets one. If it's ever broken it comes back to your hand.",
        "Twelve dials, sixteen notches each. Hold a dial and walk and it turns, but only past the edge of what you can see. Nothing changes while you look at it.",
        "Remember your combination. It is the only way back, and the only thing between your door and everyone else.",
        "What you build throws echoes. One click away it's all still there, two and it's half a cave, and by five there's nothing. Follow an echo and you'll find who built it.",
        "Anyone you can see through is standing in another dimension. The fainter they are, the more clicks away.",
        "Beasts don't walk in shadow. If one is after you, turn a dial and keep going. They won't come into town either.",
        "Do a job for Marrow or Tansy and your claim holds more land. Hang the lamps they give you where you dig.",
    ];

    public static string Greeting(Trade trade, bool anyTaken) => trade switch
    {
        Trade.Hunting => anyTaken ? "Still breathing? Good. Come back when it's done." : "Something is always eating something it shouldn't. Pick one.",
        _ => anyTaken ? "Shelves won't fill themselves. What have you got?" : "We are short of everything. Pick something you can carry.",
    };

    public static string Count(int n, string what) => $"{n} {what}{(n == 1 ? "" : "s")}";
}
