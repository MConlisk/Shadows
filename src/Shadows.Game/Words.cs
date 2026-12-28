using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Game;

/// <summary>Everything the game says. The rules deal in kinds and numbers; this is where they become sentences.</summary>
internal static class Words
{
    /// <param name="you">The name of whoever is being told.</param>
    public static string Of(Notice n, string you) => n.Kind switch
    {
        NoticeKind.Claimed => $"This land is yours, {n.A} squares of it. Shadow can't cross it now.",
        NoticeKind.StoneInUse => "Your claim stone is already standing. Dig it up to move it.",
        NoticeKind.TooClose => "Someone else's land is here, or too near.",
        NoticeKind.SetBeside => "This is your team's land already. Set your stone so that it touches one of theirs, and it adds to it.",
        NoticeKind.Widest => "Your team's stronghold is as wide as one can be: half of the dimension.",
        NoticeKind.Combined => $"{(n.Who.Length > 0 ? $"{n.Who} has set a claim stone with your team's. It" : "Your claim stone stands with your team's, and")} adds {n.B} squares. Together you hold {n.A}.",
        NoticeKind.TeamStoneGone => $"{n.Who}'s claim stone has been {(n.B == 1 ? "broken!" : "taken up.")} The {n.A} squares it held are wild again.",
        NoticeKind.TeamAsked => $"{n.Who} {(n.A == 1 ? "would like you in their team" : "wants to team up with you")}. Press P to say yes.",
        NoticeKind.TeamJoined when n.A == 1 => $"You are in a team with {n.Who} now. What any of you claims, you can all build on.",
        NoticeKind.TeamJoined => $"{n.Who} is in your team now. What any of you claims, you can all build on.",
        NoticeKind.TeamLeft => $"{n.Who} {(n.A == 1 ? "has been sent away from" : "has left")} your team.",
        NoticeKind.TeamOver => n.Who.Length > 0 ? $"{n.Who} has sent you away from the team." : "You have left the team.",
        NoticeKind.TeamFull => $"There are {TeamBook.Most} in that team already, and that is all it can have.",
        NoticeKind.TeamElsewhere => $"{n.Who} is in another team. One of you would have to leave yours first.",
        NoticeKind.InShadow => "You are between dimensions. Walk on until you have arrived, then claim.",
        NoticeKind.StoneBack when n.Who.Length > 0 => $"{n.Who} has broken your claim stone! It is back in your hands, and the land it held is wild.",
        NoticeKind.StoneBack => "Your claim stone is back in your hands, and the land it held is wild again.",
        NoticeKind.Echo => "That was only an echo of something built in a dimension nearby. There is nothing in it to keep.",
        NoticeKind.QuestTaken => "Taken. It is on your list until you bring it back done.",
        NoticeKind.LogFull => $"You have {QuestLog.Most} jobs already. Finish one, or give one up.",
        NoticeKind.QuestDone => $"Well done! Your claim stone holds {2 * n.A} squares more from now on, and here {(n.B == 1 ? "is a lamp" : $"are {n.B} lamps")}.",
        NoticeKind.Fell when n.Who.Length > 0 => $"{n.Who} brought you down.",
        NoticeKind.Fell => $"A {Of((BeastKind)(n.A - 1))} brought you down.",
        NoticeKind.Felled => $"You brought down {n.Who}.",
        NoticeKind.Spoils => $"You take {Some(ItemOf(n.A), n.B)} from it.",
        NoticeKind.Made when ItemOf(n.A) == Tile.Chest => "Made a chest. Right click with it in hand to set it down, then right click the chest to open it. Two side by side become one.",
        NoticeKind.Made when ItemOf(n.A).AsTile?.IsBench() == true => $"Made {Some(ItemOf(n.A), n.B)}. Choose it on your belt and right click to set it down.",
        NoticeKind.Made => $"Made {Some(ItemOf(n.A), n.B)}.",
        NoticeKind.Upgraded => $"Your {Of((Station)n.A)} is now level {n.B}.",
        NoticeKind.Dropped => $"All you carried is lying where you fell, in {n.Who}. Anyone can take it.",
        NoticeKind.Found when n.A == 2 => "You can't carry any more. Put something down, or be stronger.",
        NoticeKind.Found => $"You pick up {(n.A == 1 ? "some of " : "")}{(n.Who == you ? "your" : $"{n.Who}'s")} things{(n.A == 1 ? ", all that you can carry" : "")}.",
        NoticeKind.Spilled => "You can't carry it all. The rest is at your feet: Z picks things up, I shows what you carry.",
        NoticeKind.Levelled => $"You are level {n.A} now, with points to spend. Press K.",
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

    public static string Of(CharacterClass who) => who == CharacterClass.None ? "no class yet" : who.ToString().ToLowerInvariant();

    public static string Of(AttributeKind kind) => kind.ToString().ToLowerInvariant();

    public static string Of(Feature feature) => feature switch
    {
        Feature.HairColour => "hair color",
        Feature.Headwear => "on your head",
        Feature.ClothesColour => "their color",
        Feature.TrimColour => "their trim",
        Feature.LegsColour => "legs",
        _ => feature.ToString().ToLowerInvariant(),
    };

    /// <summary>What someone is, and how far on.</summary>
    public static string Standing(Character you) => $"{Of(you.Class)}, level {you.Level}";

    public static string ToCome(Character you) =>
        you.Level == Character.TopLevel ? "there is nothing more to learn" : $"{Character.ExperienceFor(you.Level + 1) - you.Experience} experience to level {you.Level + 1}";

    /// <summary>The head start a class has.</summary>
    public static string Start(CharacterClass who) =>
        string.Join(", ", Character.Attributes.Select(kind => (Kind: kind, By: Character.Bonus(who, kind))).Where(b => b.By > 0).OrderByDescending(b => b.By).Select(b => $"+{b.By} {Of(b.Kind)}"));

    /// <summary>What nobody else can do.</summary>
    public static string Mastery(CharacterClass who) => who switch
    {
        CharacterClass.Fighter => "Only fighters can enhance metal swords and spears.",
        CharacterClass.Warden => "Only wardens can enhance metal armor.",
        CharacterClass.Smith => "Only smiths can enhance metal tools.",
        CharacterClass.Builder => "Only builders can make bound brick, the hardest there is to break.",
        _ => "",
    };

    /// <summary>The first thing an attribute gives someone, in a few words.</summary>
    public static string Gives(Character you, AttributeKind kind) => kind switch
    {
        AttributeKind.Strength => $"carry {you.Carries}, swing swords",
        AttributeKind.Agility => you.SwingTime < 1 ? $"strike {1 - you.SwingTime:0%} sooner, use spears" : "strike sooner, use spears",
        AttributeKind.Toughness => $"{you.FullHealth:0} health, wear mail",
        _ => "make and use better things",
    };

    /// <summary>What an attribute does for someone as it is now.</summary>
    public static string Does(Character you, AttributeKind kind)
    {
        var best = Enum.GetValues<Grade>().Last(g => g.Asks() <= you[kind]);
        var upTo = best < Grade.Copper ? "no metal yet" : best == Grade.EnhancedCrystal ? "all of them" : $"up to {Of(best)}";
        return kind switch
        {
            AttributeKind.Strength => $"You can carry {you.Carries}. Swords: {upTo}",
            AttributeKind.Agility => $"{(you.SwingTime < 1 ? $"Strike {1 - you.SwingTime:0%} sooner. " : "")}Spears, boots: {upTo}",
            AttributeKind.Toughness => $"{you.FullHealth:0} health. Helms, mail: {upTo}",
            _ => $"Tools, and what you make: {upTo}",
        };
    }

    /// <summary>What it takes to make something, and to use it once it is made, and whether they have it.</summary>
    public static IEnumerable<(string Words, bool IsMet)> Asks(Recipe recipe, Character you)
    {
        if (recipe.Skill > 0) yield return ($"to make: {recipe.Skill} skill", you[AttributeKind.Skill] >= recipe.Skill);
        if (recipe.Master != CharacterClass.None) yield return ($"only a {Of(recipe.Master)}", you.IsMasterOf(recipe));
        if (Grades.ToUse(recipe.Makes) is var (kind, least)) yield return (ToUse(kind, least), you[kind] >= least);
    }

    public static string ToUse(AttributeKind kind, int least) => $"to use: {least} {Of(kind)}";

    public static string Load(long weight, int most) => $"{weight} of {most}";

    /// <summary>What so many of something weigh.</summary>
    public static string Heft(Item item, int count) => count == 1 ? $"weighs {item.Weight}" : $"weighs {(long)item.Weight * count}, {item.Weight} each";

    /// <summary>What something is good for.</summary>
    public static string Effect(Item item)
    {
        if (item.AsTile is { } tile)
            return tile switch
            {
                Tile.Lamp => "light to work by",
                Tile.Ladder => "W and S climb it",
                Tile.Door => "stack three. On your land it opens only to you and your team",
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
            Gear.Pick => opens.Length > 0 ? $"{Speed()}. Breaks {string.Join(" and ", opens)}" : $"for stone and ore, {Speed()}",
            Gear.Axe => $"for wood, {Speed()}",
            Gear.Shovel => $"for earth and sand, {Speed()}",
            Gear.Sword => $"hits for {weapon.Harm:0.#}",
            Gear.Spear => $"hits for {weapon.Harm:0.#}, slower, from further away",
            _ => $"a whole suit takes {1 - 100 / (100 + grade.Making().Armor):0%} off every blow",
        };

        string Speed() => grade.Making().Speed > 1 ? $"{grade.Making().Speed:0.0#} times as fast as wooden" : "faster than by hand";
    }

    /// <summary>Who can get at what is in a chest.</summary>
    public static string Keeping(Stronghold? land, Mode mode, bool hasTeam) => land is null ? "This is wild land, so anyone can open it."
        : mode == Mode.Hardcore ? $"It opens only to you{(hasTeam ? " and your team" : "")}, but anyone can break it." : $"Nobody {(hasTeam ? "outside your team" : "else")} can open it or break it.";

    /// <summary>Why a chest won't open.</summary>
    public static string Shut(Stronghold land, Mode mode) =>
        $"This is {Whose(land)} land, and chests here open to nobody else.{(mode == Mode.Hardcore ? " You could break it." : "")}";

    /// <summary>Everyone who has a stone in it, while that is short enough to say.</summary>
    public static string Whose(Stronghold land) => land.Claims.Count switch
    {
        1 => $"{land.Claims[0].Holder}'s",
        2 => $"{land.Claims[0].Holder} and {land.Claims[1].Holder}'s",
        _ => $"{land.Claims[0].Holder}'s team's",
    };

    /// <summary>How much one stone adds to a stronghold, and on which side.</summary>
    public static string Share(Claim claim) => claim.West == 0 ? $"+{claim.East} east" : claim.East == 0 ? $"+{claim.West} west" : claim.West == claim.East ? $"+{claim.West} each way" : $"+{claim.West} and {claim.East}";

    /// <summary>What setting your claim stone down would do.</summary>
    public static string Foreseen(ClaimOutcome outcome, Stronghold? land, string you) => outcome switch
    {
        ClaimOutcome.Granted when land!.Claims.Count == 1 => $"Set down here, your claim stone would hold {land.Wide} squares.",
        ClaimOutcome.Granted => $"Set down here, your claim stone would add {land.Of(you) switch { { West: 0 } c => $"{c.East} squares to the east", { East: 0 } c => $"{c.West} squares to the west", { } c => $"{c.West + c.East} squares, on both sides", _ => "nothing" }}. That makes {land.Wide}.",
        ClaimOutcome.Apart => "This is your team's land. Your stone has to touch one of theirs to add to it.",
        ClaimOutcome.TooClose => "There is too little room here. Someone else's land is too near.",
        ClaimOutcome.Widest => "Your team's stronghold is as wide as one can be.",
        ClaimOutcome.InShadow => "You are between dimensions here. Walk on before you claim.",
        _ => "",
    };

    public static string About(Mode mode) => mode == Mode.Hardcore
        ? "Hardcore: if you fall, all you carry stays where you fell for anyone to take, and your stronghold can be broken into."
        : "Normal: if you fall you keep all you carry, and your claim stone protects what you build on its land.";

    private static Item ItemOf(int code) => Item.TryRead((ushort)code, out var item) ? item : default;

    public static string Of(Quest quest) =>
        quest.Beast is { } beast ? $"Hunt {quest.Count} {Many(beast)}{(quest.Far > 0 ? $", {quest.Far}+ clicks from town" : "")}" : $"Bring {quest.Count} {Of(quest.Tile)}";

    public static string Short(Quest quest) => quest.Beast is { } beast ? Many(beast) : Of(quest.Tile);

    public static string Reward(Quest quest) => $"+{quest.Land} land, {quest.Lamps} lamps, {quest.Experience} xp";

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
        "Everybody is good at something. Press K and say what you are. Anyone can work plain metal, but it takes a smith to enhance a pick, a fighter a blade and a warden a coat of mail. Builders bind brick.",
        "You learn from every beast you bring down and every job you do. Put what you learn where you need it: the best gear in the world is only weight if you aren't able to use it.",
        "Nobody can carry everything. Strength helps, and so does a chest. What you can't hold lies at your feet, and it's anybody's until you come back for it.",
        "A bench can be bettered where it stands, and dug up and carried off without losing a thing. Stone needs coal to be made better, and so does every metal.",
        "A chest on your own land opens only to you and your team. Put two side by side and they're one big one. Out in the wild, anybody can help themselves.",
        "Each metal breaks the next one down: stone for copper, copper for iron, iron for silver, silver for gold, and gold for crystal.",
        "Twelve dials, sixteen notches each. Hold a dial and walk and it turns, but only past the edge of what you can see. Nothing changes while you look at it.",
        "Remember your combination. It is the only way back, and the only thing between your door and everyone else.",
        "Two claim stones side by side hold as much as both. Press P and find somebody to team up with. Set yours to the east of theirs and the land grows east, to the west and it grows west.",
        "What you build throws echoes. One click away it's all still there, two and it's half a cave, and by five there's nothing. Follow an echo and you'll find who built it.",
        "Anyone you can see through is standing in another dimension. The fainter they are, the more clicks away.",
        "Armor wants hide, and tuskers and hounds have it. Shell comes from skitters and husks. Whatever you carry, you're wearing the best of it you're able to.",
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
