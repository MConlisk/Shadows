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
        NoticeKind.Spoils => $"You take {Some(ItemOf(n.A), n.B)} from it.",
        NoticeKind.Made when ItemOf(n.A) == Tile.Chest => "Made a chest. Right click with it in hand to set it down, then right click the chest to open it. Two side by side become one.",
        NoticeKind.Made when ItemOf(n.A).AsTile?.IsBench() == true => $"Made {Some(ItemOf(n.A), n.B)}. Choose it on your belt and right click to set it down.",
        NoticeKind.Made => $"Made {Some(ItemOf(n.A), n.B)}.",
        NoticeKind.Upgraded => $"Your {Of((Station)n.A)} is now level {n.B}.",
        NoticeKind.Dropped => $"All you carried is lying where you fell, in {n.Who}. Anyone can take it.",
        NoticeKind.Found => $"You pick up everything {n.Who} was carrying.",
        NoticeKind.Emptied => n.A == 1 ? "You have what the half that is left has no room for." : "You have what was in the chest.",
        NoticeKind.Robbed => $"{n.Who} has broken open a chest of yours, and taken what fell out!",
        NoticeKind.Counted => n.A >= n.B ? $"That's all {n.B}. Marrow will want to hear of it." : $"{n.A} of {n.B}.",
        _ => "",
    };

    public static string Of(BeastKind kind) => kind.ToString().ToLowerInvariant();

    public static string Many(BeastKind kind) => $"{Of(kind)}s";

    public static string Of(Tile tile) => tile switch
    {
        Tile.ClaimStone => "claim stone",
        Tile.BoundBrick => "bound brick",
        Tile.ChestWest or Tile.ChestEast => Of(Tile.Chest),
        _ when tile.Bench() is var (station, level) => level == 1 ? Of(station) : $"{Of(station)}, level {level}",
        _ => tile.ToString().ToLowerInvariant(),
    };

    public static string Of(Station station) => station switch
    {
        Station.WorkBench => "work bench",
        Station.AdvancedBench => "advanced work bench",
        Station.WeaponBench => "weapon bench",
        Station.ArmorBench => "armor bench",
        Station.BuilderBench => "builder's bench",
        _ => "hands",
    };

    /// <summary>Short enough for all of them to fit side by side.</summary>
    public static string Tab(Station station) => station switch
    {
        Station.WorkBench => "tools",
        Station.AdvancedBench => "metal tools",
        Station.WeaponBench => "weapons",
        Station.ArmorBench => "armor",
        Station.BuilderBench => "building",
        _ => "by hand",
    };

    public static string Of(Grade grade) => grade switch
    {
        Grade.Wood => "wooden",
        _ when grade.Making().Enhanced => $"enhanced {(grade - 1).ToString().ToLowerInvariant()}",
        _ => grade.ToString().ToLowerInvariant(),
    };

    public static string Of(Item item) => item switch
    {
        { AsGear: (Gear.Mail, Grade.Hide or Grade.EnhancedHide) and var (_, grade) } => $"{Of(grade)} coat",
        { AsGear: (Gear.Helm, Grade.Hide or Grade.EnhancedHide) and var (_, grade) } => $"{Of(grade)} cap",
        { AsGear: var (gear, grade) } => $"{Of(grade)} {gear.ToString().ToLowerInvariant()}",
        { AsGood: Good.Dust } => "glow dust",
        { AsGood: { } good } => good.ToString().ToLowerInvariant(),
        { AsTile: { } tile } => Of(tile),
        _ => "",
    };

    /// <summary>So many of something: "a stone pick", "4 bricks", "12 wood".</summary>
    public static string Some(Item item, int count)
    {
        var name = Of(item);
        var counted = item.AsGear is var (gear, grade) ? gear != Gear.Boots && (gear != Gear.Mail || grade.Making().Stuff == Good.Hide)
            : item.AsTile is Tile.Lamp or Tile.Brick or Tile.BoundBrick or Tile.Door or Tile.Ladder or Tile.ClaimStone || item.AsTile?.IsFurniture() == true;
        return !counted ? count == 1 ? name : $"{count} {name}" : count > 1 ? $"{count} {name}s" : $"{("aeiou".Contains(name[0]) ? "an" : "a")} {name}";
    }

    /// <summary>What something is good for.</summary>
    public static string Effect(Item item)
    {
        if (item.AsTile is { } tile)
            return tile switch
            {
                Tile.Lamp => "light to work by",
                Tile.Ladder => "W and S climb it",
                Tile.Door => "stack three. On your own land it opens only to you",
                Tile.Brick => $"takes {tile.DigTime() / Tile.Stone.DigTime():0.#} times as long as stone to break",
                Tile.BoundBrick => $"takes {tile.DigTime() / Tile.Stone.DigTime():0.#} times as long as stone to break",
                Tile.Glass => "lets the light in",
                Tile.Chest => $"keeps {Chest.PlacesEach} piles of {Chest.Pile}. Two side by side become one",
                _ => tile.Bench()?.Station switch
                {
                    Station.WorkBench => "wooden and stone tools, chests, and the other benches",
                    Station.AdvancedBench => "metal tools",
                    Station.WeaponBench => "swords and spears",
                    Station.ArmorBench => "helms, mail and boots",
                    Station.BuilderBench => "bricks, glass, doors, ladders and lamps",
                    _ => "",
                },
            };
        if (item.AsGear is not var (gear, grade)) return "";
        var opens = Enum.GetValues<Tile>().Where(t => gear == Gear.Pick && Tools.For(t)?.Least == grade).Select(Of).ToArray();
        var weapon = Weapon.Of(item);
        return gear switch
        {
            Gear.Pick => $"for stone and ore, {Speed()}{(opens.Length > 0 ? $". Breaks {string.Join(" and ", opens)}" : "")}",
            Gear.Axe => $"for wood, {Speed()}",
            Gear.Shovel => $"for earth and sand, {Speed()}",
            Gear.Sword => $"hits for {weapon.Harm:0.#}",
            Gear.Spear => $"hits for {weapon.Harm:0.#}, slower, from further away",
            _ => $"a whole suit takes {1 - 100 / (100 + grade.Making().Armor):0%} off every blow",
        };

        string Speed() => grade.Making().Speed > 1 ? $"{grade.Making().Speed:0.0#} times as fast as wooden" : "faster than by hand";
    }

    /// <summary>Who can get at what is in a chest.</summary>
    public static string Keeping(Claim? land, Mode mode) =>
        land is null ? "This is wild land, so anyone can open it." : mode == Mode.Hardcore ? "It opens only to you, but anyone can break it." : "Nobody else can open it or break it.";

    /// <summary>Why a chest won't open.</summary>
    public static string Shut(string holder, Mode mode) =>
        $"This is {holder}'s land, and chests here open to nobody else.{(mode == Mode.Hardcore ? " You could break it." : "")}";

    public static string About(Mode mode) => mode == Mode.Hardcore
        ? "Hardcore: if you fall, all you carry stays where you fell for anyone to take, and your stronghold can be broken into."
        : "Normal: if you fall you keep all you carry, and your claim stone protects what you build on its land.";

    private static Item ItemOf(int code) => Item.TryRead((ushort)code, out var item) ? item : default;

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
            ? "Your land can't be split by shadow, so nobody can slip past your walls. They have to come over the border on foot."
            : "Find a dimension you like, stand where you'd make a home, take out your claim stone and set it down. Each of us gets one. If it's ever broken it comes back to your hand.",
        "Cut a few trees with your bare hands and make yourself a work bench. Everything starts there: tools, and then the benches for everything else.",
        "A bench can be bettered where it stands, and dug up and carried off without losing a thing. Stone needs coal to be made better, and so does every metal.",
        "A chest on your own land opens only to you. Put two side by side and they're one big one. Out in the wild, anybody can help themselves.",
        "Each metal breaks the next one down: stone for copper, copper for iron, iron for silver, silver for gold, and gold for crystal.",
        "Twelve dials, sixteen notches each. Hold a dial and walk and it turns, but only past the edge of what you can see. Nothing changes while you look at it.",
        "Remember your combination. It is the only way back, and the only thing between your door and everyone else.",
        "What you build throws echoes. One click away it's all still there, two and it's half a cave, and by five there's nothing. Follow an echo and you'll find who built it.",
        "Anyone you can see through is standing in another dimension. The fainter they are, the more clicks away.",
        "Armor wants hide, and tuskers and hounds have it. Shell comes from skitters and husks. Whatever you're wearing, you're wearing the best you've got.",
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
