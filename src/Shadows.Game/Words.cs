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
        NoticeKind.Fell when n.B > 0 => (Tile)n.B switch
        {
            Tile.Spikes => "You were brought down by spikes.",
            Tile.DartThrower => "You were brought down by a dart out of a wall.",
            Tile.FireVent => "You were brought down by fire out of the floor.",
            _ => "You were brought down by a stone out of the ceiling.",
        },
        NoticeKind.Fell when n.A == 0 => "The darkness brought you down.",
        NoticeKind.Fell => $"A {((n.A & Notice.Corrupted) != 0 ? "corrupted " : "")}{Of((BeastKind)((n.A & ~Notice.Corrupted) - 1))} brought you down.",
        NoticeKind.Felled => $"You brought down {n.Who}.",
        NoticeKind.Spoils => $"You take {Some(ItemOf(n.A), n.B)} from it.",
        NoticeKind.Traded => $"That is {Some(ItemOf(n.A), n.B)} for you.",
        NoticeKind.Made when ItemOf(n.A) == Tile.Chest => "Made a chest. Right click with it in hand to set it down, then right click the chest to open it. Two side by side become one.",
        NoticeKind.Made when HowTo(ItemOf(n.A)) is { } how => $"Made {Some(ItemOf(n.A), n.B)}. {how}",
        NoticeKind.Made when ItemOf(n.A).AsTile?.IsBench() == true => $"Made {Some(ItemOf(n.A), n.B)}. Choose it on your belt and right click to set it down.",
        NoticeKind.Made => $"Made {Some(ItemOf(n.A), n.B)}.",
        NoticeKind.Upgraded => $"Your {Of((Station)n.A)} is now level {n.B}.",
        NoticeKind.Dropped => "All you carried is lying where you fell. Anyone can take it.",
        NoticeKind.Found when n.A == 2 => "You can't carry any more. Put something down, or be stronger.",
        NoticeKind.Found => $"You pick up {(n.A == 1 ? "some of " : "")}{(n.Who == you ? "your" : $"{n.Who}'s")} things{(n.A == 1 ? ", all that you can carry" : "")}.",
        NoticeKind.Spilled => "You can't carry it all. The rest is at your feet: Z picks things up, I shows what you carry.",
        NoticeKind.Levelled => $"You are level {n.A} now, with points to spend. Press K.",
        NoticeKind.Emptied => n.A == 1 ? "You have what the half that is left has no room for." : "You have what was in it.",
        NoticeKind.Robbed => $"{n.Who} has broken open something of yours, and taken what was in it!",
        NoticeKind.Unwired => n.A == 1 ? "The wire from that button doesn't run to anything it could set off." : "That button isn't wired to anything. A builder can lay wire, with a wire cutter in hand.",
        NoticeKind.NoRoom => (MachineKind)n.A switch
        {
            MachineKind.Wheel => "There isn't room for what is on that wire to go round. All of its circle has to be clear.",
            MachineKind.Vane => "There isn't room for what is on that wire to go round. It needs as much on the other side.",
            _ => "There isn't room for what is on that wire to swing, up or down.",
        },
        NoticeKind.NoPower => n.A switch
        {
            0 => $"There is no power for it. A generator has to touch its wire: a {Of(Part.Burner)}, {Of(Part.WindGenerator)}, {Of(Part.SolarPanel)} or {Of(Part.WaterWheel)}.",
            1 => "There is no power for it. Nothing that is wired to it can run: a burner needs coal, and the others need wind, sun or water.",
            _ => $"There isn't power enough. All that is wired to it can make {n.B}, a lamp takes 1, and an elevator needs {Upkeep.Lift} to spare.",
        },
        NoticeKind.Snapped => "That is a card now, and in your deck. F takes out your cards.",
        NoticeKind.DeckFull => $"You have {Deck.Most} cards, and that is all you can have. Throw one away to make another.",
        NoticeKind.Unclaimable => TooBlack,
        NoticeKind.Blighted => "It is bad to be here. It takes the life out of you, unless you are in the light of a lamp.",
        NoticeKind.Blackened => $"The {Piece((Dial)n.A)} here {(IsMany((Dial)n.A) ? "are" : "is")} going black.",
        NoticeKind.Spreading => n.A switch
        {
            0 => "The darkness has begun to spread again.",
            1 => "The darkness is spreading. It is on more and more of what there is.",
            2 => "The darkness has half of all there is.",
            _ => "There is hardly anywhere left that the darkness hasn't touched.",
        },
        NoticeKind.TownLosing => $"In the town, the {Piece((Dial)n.A)} {(IsMany((Dial)n.A) ? "have" : "has")} gone black.{(n.B <= 4 ? " There isn't much left of it." : "")}",
        NoticeKind.HomeCard => "You have a card of your home now. F takes out your cards.",
        NoticeKind.Sealed => "The sealed one is in your pack, and anyone can use it. You still have your own.",
        NoticeKind.Unsealed => $"{(n.Who == you ? "Your own" : $"{n.Who}'s")} card is in your deck now.",
        NoticeKind.Ruined => TooOld,
        NoticeKind.Lawless => TheirLand,
        NoticeKind.BanditsNear when n.A == 1 => "The darkness has got into bandits not far off in shadow. They go further than any others do, and sooner or later they will come for what you have here.",
        NoticeKind.BanditsNear => "There are bandits living close by in shadow. Sooner or later they will come for what you have here.",
        NoticeKind.RaidComing => $"Bandits are coming from the {(n.A < 0 ? "west" : "east")}!{(n.B == 1 ? " The darkness has got into them." : "")}",
        NoticeKind.Plundered => "The bandits have been at a chest of yours, and are making off with what was in it!",
        NoticeKind.RaidOver => n.A switch
        {
            0 => "That was the last of the bandits. There will be more of them some day, unless somebody sees to their chief.",
            1 => "The bandits have got away with things of yours. They will be in a chest in their hold.",
            _ => "The bandits have had enough, and are gone.",
        },
        NoticeKind.RuinQuiet => "That was the last of the dead in here. They won't get up again.",
        NoticeKind.TownTaken => "The darkness took the town, and nobody lived through it. It is drawing back now, to begin again.",
        NoticeKind.HeartBeaten => $"{(n.Who.Length > 0 ? n.Who : "Somebody")} beat the heart of the darkness. It is drawing back everywhere.",
        NoticeKind.HomeOvertaken => "The darkness has got to your stronghold. What is built there will be the worse for it when this is over, but it can be mended.",
        NoticeKind.HomeWorn => $"{(n.B == 1 ? "The darkness has worn what you built, though it still stands." : "Some of what you built no longer stands.")} Go to your claim stone and press B to mend it.",
        NoticeKind.Mended => n.Who.Length > 0 ? $"{n.Who} has mended something on your team's land." : "There it is, as it was built.",
        NoticeKind.MendLacks => $"That takes {(n.A > 0 ? $"{n.A} more wood" : "")}{(n.A > 0 && n.B > 0 ? " and " : "")}{(n.B > 0 ? $"{n.B} more stone" : "")}. You can carry it, or have it in a chest on this land.",
        NoticeKind.HoldFallen => "Their chief is dead, and the hold has fallen. Nobody will come raiding from here again.",
        NoticeKind.NoFuel => $"The cart hasn't the coal to come. It needs {n.A} more: right click the cart to put it in.",
        NoticeKind.Noticing => (Part)n.A switch
        {
            Part.FriendDetector => "It looks for you and your team now, and nobody else.",
            Part.StrangerDetector => "It looks for strangers now: anyone who may not build here.",
            Part.BeastDetector => "It looks for beasts now.",
            _ => "It looks for anybody now.",
        },
        NoticeKind.Counted => n.A >= n.B ? $"That's all {n.B}. Marrow will want to hear of it." : $"{n.A} of {n.B}.",
        _ => "",
    };

    /// <summary>Why nobody can claim a ruin, or anywhere near one.</summary>
    private const string TooOld = "There is a ruin here, or too near. Nobody can claim one.";
    private const string TheirLand = "Bandits have this land, or some too near it. It can be claimed once their chief is dead.";

    public static string Of(BeastKind kind) => kind switch
    {
        BeastKind.BanditArcher => "bandit archer",
        BeastKind.BanditChief => "bandit chief",
        _ => kind.ToString().ToLowerInvariant(),
    };

    public static string Many(BeastKind kind) => kind switch { BeastKind.Mouse => "mice", BeastKind.Butterfly => "butterflies", _ => $"{Of(kind)}s" };

    public static string Of(Tile tile) => tile switch
    {
        Tile.ClaimStone => "claim stone",
        Tile.OldStone => "old stone",
        Tile.OldBrick => "old brick",
        Tile.DartThrower => "dart thrower",
        Tile.FireVent => "fire vent",
        Tile.LooseStone => "loose stone",
        Tile.BoundBrick => "bound brick",
        Tile.ChestWest or Tile.ChestEast => Of(Tile.Chest),
        _ when tile.Bench() is var (station, level) => level == 1 ? Of(station) : $"{Of(station)}, level {level}",
        _ => tile.ToString().ToLowerInvariant(),
    };

    public static string Of(Part part) => part switch
    {
        Part.BackWall => "back wall",
        Part.WallTrack => "wall track",
        Part.GroundTrack => "ground track",
        Part.WallRotator => "wall rotator",
        Part.FloorRotator => "floor rotator",
        Part.WallSpinner => "wall spinner",
        Part.FloorSpinner => "floor spinner",
        Part.Burner => "coal burner",
        Part.WindGenerator => "wind generator",
        Part.SolarPanel => "solar panel",
        Part.WaterWheel => "water wheel",
        _ when part.IsDetector() => "detector",
        _ => part.ToString().ToLowerInvariant(),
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
        _ when item == Item.Cutter => "wire cutter",
        { AsGear: var (gear, grade) } => $"{Of(grade)} {gear.ToString().ToLowerInvariant()}",
        { AsGood: Good.Dust } => "glow dust",
        { AsGood: Good.Fiber } => "plant fiber",
        { AsGood: { } good } => good.ToString().ToLowerInvariant(),
        { AsTile: { } tile } => Of(tile),
        { AsPart: { } part } => Of(part),
        { AsSealed: not null } => "sealed card",
        _ => "",
    };

    /// <summary>So many of something: "a stone pick", "4 bricks", "12 wood".</summary>
    public static string Some(Item item, int count)
    {
        var name = Of(item);
        var counted = item.AsGear is var (gear, grade) ? gear != Gear.Boots && (gear != Gear.Mail || grade.Making().Stuff == Good.Hide)
            : item.AsPart is { } part ? part != Part.Wire && !part.IsTrack()
            : item.AsTile is Tile.Platform or Tile.Cart or Tile.Lamp or Tile.Brick or Tile.BoundBrick or Tile.Door or Tile.Ladder or Tile.ClaimStone || item.AsTile?.IsFurniture() == true || item.AsSealed is not null;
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
        CharacterClass.Builder => "Only builders can bind brick, and make buildings that move.",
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
        var upTo = best < Grade.Copper ? "no metal yet" : best == Grade.EnhancedUmbrite ? "all of them" : $"up to {Of(best)}";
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
        if (item == Item.Cutter) return "lays wire and takes it up, and lets you see it";
        if (item.AsSealed is not null) return "for anyone's deck: F takes out your cards";
        if (item.AsGood == Good.Bone) return "to haft umbrite with, since wood won't hold it";
        if (item.AsPart is { } part)
            return part switch
            {
                Part.Wire => "joins buttons and detectors to what they set off",
                Part.BackWall => "to hang things on where there is no wall",
                Part.WallTrack => "on a wall, up and down or along, for a platform",
                Part.GroundTrack => "over the ground, up and down steps, for a cart",
                Part.WallRotator => "swings what is on it a quarter round: a drawbridge",
                Part.FloorRotator => "turns what is on it like a door, beside it like a hatch",
                Part.WallSpinner => "keeps what is on it going round: a windmill",
                Part.FloorSpinner => "keeps what is on it going round: a revolving door",
                Part.Button => "on a wall: sets off whatever its wire runs to",
                Part.Burner => $"makes {part.Power()} power from coal, for lamps and elevators",
                Part.WindGenerator => $"makes {part.Power()} power from the wind, {Upkeep.Windy} squares up or more",
                Part.SolarPanel => $"makes {part.Power()} power wherever the sun shines on it",
                Part.WaterWheel => $"makes {part.Power()} power in water, or beside it",
                Part.Grinder => "grinds stone and more, for as long as a windmill turns it",
                _ => "sets off its wire by itself when anybody comes near",
            };
        if (item.AsTile is { } tile)
            return tile switch
            {
                Tile.Lamp => "light to work by",
                Tile.Ladder => "W and S climb it",
                Tile.Door => "stack three. On your land it opens only to you and your team",
                Tile.Brick => $"takes {tile.DigTime() / Tile.Stone.DigTime():0.#} times as long as stone to break",
                Tile.BoundBrick => $"takes {tile.DigTime() / Tile.Stone.DigTime():0.#} times as long as stone to break",
                Tile.Glass => "lets the light in",
                Tile.Platform => "runs on wall track, with whatever is built on it",
                Tile.Cart => "runs on ground track and on coal, with whatever is built on it",
                Tile.Coal => "for the better metals, for burners and for carts",
                Tile.Umbrite => "what ore turns to once the darkness has it. The best of everything is made of it",
                Tile.Chest => $"keeps {Chest.PlacesEach} piles of {Chest.Pile}. Two side by side become one",
                _ => tile.Bench()?.Station switch
                {
                    Station.WorkBench => "wooden and stone tools, chests, and the other benches",
                    Station.AdvancedBench => "metal tools",
                    Station.WeaponBench => "swords and spears",
                    Station.ArmorBench => "helms, mail and boots",
                    Station.BuilderBench => "bricks, glass, lamps, power, and what buildings move by",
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

    /// <summary>What to do with something, for things that nobody could be expected to guess.</summary>
    private static string? HowTo(Item item) => item switch
    {
        _ when item == Item.Cutter => "Wire can be seen while it is in your hand: left click lays it, and right click takes it up.",
        { AsPart: Part.Wire } => "With a wire cutter in hand, left click lays it over a wall and right click takes it up.",
        { AsPart: Part.BackWall } => "It goes behind you, for things that have to hang on a wall.",
        { AsPart: Part.WallTrack } => "It goes on a wall, up and down or along. Set a platform on it, and wire it wherever that should stop.",
        { AsPart: Part.GroundTrack } => "It goes over the ground, steps and all. Set a cart on it, and wire it wherever that should stop.",
        { AsTile: Tile.Platform } => "Right click wall track with it. More beside it makes it wider, and what you build on it goes along. Hold S to build past it.",
        { AsTile: Tile.Cart } => "Right click ground track with it, and then the cart to put coal in. What you build on it goes along. Hold S to build past it.",
        { AsPart: Part.Burner } => "Stand it against a wire and right click it to put coal in. It powers the lamps and elevators on every wire that touches it.",
        { AsPart: Part.WindGenerator } => $"It wants open sky over it, and to be {Upkeep.Windy} squares off the ground. On a roof is best. It powers every wire that touches it.",
        { AsPart: Part.SolarPanel } => "It wants the sun, with nothing over it but glass. It powers every wire that touches it.",
        { AsPart: Part.WaterWheel } => "It goes in water or beside it. It powers every wire that touches it.",
        { AsPart: Part.Grinder } => "Run a wire from it to a windmill: a wall spinner in the open, with sails built on it. Then right click it to put stone in.",
        { AsPart: Part.WallRotator } => "On a wall, it swings what you build on it a quarter round, and back. Hold S to build past it.",
        { AsPart: Part.FloorRotator } => "It goes on a floor or a ceiling. What you build on it turns like a door, and beside it like a hatch.",
        { AsPart: Part.WallSpinner } => $"On a wall, what you build on it goes round while its wire is on. Keep the whole circle clear, {Machine.WheelReach} squares out at most.",
        { AsPart: Part.FloorSpinner } => "On a floor or a ceiling, what you build on it goes round while its wire is on, and lets anyone through until it stops.",
        { AsPart: Part.Button } => "Put it on a wall and wire it to whatever it should set off. Right click presses it.",
        { AsPart: Part.Detector } => "Put it on a wall and wire it to whatever it should set off. Right click changes what it looks for.",
        _ => null,
    };

    /// <summary>Why something for a building that works wouldn't go where it was put.</summary>
    /// <param name="isHeld">There is a wall there for it, or whatever else it wants to be on. For a wire cutter, that there is wire to lay.</param>
    public static string? WhyNot(Item item, bool isHeld) => item switch
    {
        _ when item == Item.Cutter => isHeld ? "Wire needs a wall behind it, or something for it to run through." : "You have no wire. It is made at a builder's bench, from copper and plant fiber.",
        { AsPart: Part.BackWall } => isHeld ? null : "A back wall has to go on from something solid, or from more back wall.",
        { AsPart: Part.WallTrack or Part.GroundTrack } when isHeld => "Track has two ends. It can't fork, or run into itself.",
        { AsPart: Part.GroundTrack } => "Ground track has to lie on something solid.",
        { AsPart: Part.FloorRotator or Part.FloorSpinner } => isHeld ? null : $"A {Of(item)} goes on a floor or a ceiling.",
        { AsPart: { } part } when part.Stands() => isHeld ? null : $"A {Of(part)} has to stand on something solid{(part.Hangs() ? ", or hang on a wall" : "")}.",
        { AsPart: { } part } => isHeld ? null : $"{(part.IsTrack() ? "Wall track" : $"A {Of(part)}")} needs a wall to hang on. Put a back wall there first.",
        { AsTile: Tile.Platform } => "A platform goes on wall track, or beside another platform.",
        { AsTile: Tile.Cart } => "A cart goes on ground track. More of it goes beside it, with track under that too.",
        _ => null,
    };

    public static string InFront(Part part) => $"Nothing can go in front of {(part.IsTrack() ? Of(part) : $"a {Of(part)}")}. Dig that up first.";

    /// <summary>What a generator is doing, or what keeps it from doing anything.</summary>
    /// <param name="power">What is made and asked for on the wires it touches. Null if it touches none.</param>
    public static string Running(Part part, bool isOn, Idle idle, (int Made, int Asked)? power) => idle switch
    {
        Idle.Covered => part == Part.SolarPanel ? "Something over it keeps the sun off." : "Something over it keeps the wind off.",
        Idle.TooLow => $"There is no wind so near the ground. It has to be {Upkeep.Windy} squares up.",
        Idle.TooDark => "The sun never comes up here. There are other places where it does.",
        Idle.Dry => "There is no water to turn it. It has to be in some, or right beside it.",
        Idle.Still => "Nothing is turning it. It needs a windmill on its wire: a wall spinner with sails, going round in the open.",
        _ when power is null => $"It has all it needs here, but it touches no wire. It would make {part.Power()}.",
        _ when !isOn => $"It has all it needs here. It makes {part.Power()}, for every wire that touches it.",
        _ => $"It makes {part.Power()}. {Balance(power.Value.Made, power.Value.Asked)}",
    };

    /// <summary>How things stand with the power on some wires.</summary>
    public static string Balance(int made, int asked) => $"On these wires there is {made} power, and the lamps that are on take {asked}.";

    /// <summary>What has been opened.</summary>
    public static string Of(Chest chest) => chest.Kind switch
    {
        StoreKind.Burner => Of(Part.Burner),
        StoreKind.Grinder => Of(Part.Grinder),
        StoreKind.Cart => "coal for the cart",
        _ => chest.IsDouble ? "double chest" : "chest",
    };

    /// <summary>What something that has things put in it is doing with them, and whether it is. A chest does nothing.</summary>
    public static (string Words, bool IsRunning)? Doing(Chest chest, Journey journey)
    {
        var at = new Spot(chest.X, chest.Row);
        var isOn = journey.FittingAt(at).IsOn;
        switch (chest.Kind)
        {
            case StoreKind.Burner:
                var power = journey.PowerAt(at);
                return (isOn && power is var (made, asked) ? $"It is burning. {Balance(made, asked)}"
                    : chest.Holds.Count == 0 ? $"It has no coal. One lasts {Upkeep.CoalTime / 60} minutes, and makes {Part.Burner.Power()} power."
                    : power is null ? "It touches no wire." : "It is ready, and burns when it is needed.", isOn);
            case StoreKind.Grinder:
                var idle = journey.WhyIdle(at, Part.Grinder);
                var raw = Grinding.All.Where(g => chest.Holds.GetValueOrDefault(g.Raw) >= g.Takes).ToArray();
                return (isOn ? "It is grinding." : idle != Idle.None ? Running(Part.Grinder, isOn, idle, null)
                    : raw.Length == 0 ? "It turns, with nothing in it to grind." : raw.All(g => chest.RoomFor(g.Makes) < g.Count) ? "It has no room left for what it makes." : "It is turning.", isOn);
            case StoreKind.Cart:
                return ($"One coal takes it {Upkeep.CoalWay} squares.", false);
            default:
                return null;
        }
    }

    /// <summary>Why something won't go in.</summary>
    public static string Refuses(StoreKind kind) => kind == StoreKind.Grinder
        ? $"It grinds only {string.Join(", ", Grinding.All.SkipLast(1).Select(g => Of(g.Raw)))} and {Of(Grinding.All[^1].Raw)}." : "It takes only coal.";

    /// <summary>What comes of grinding something.</summary>
    public static string Ground(Grinding g) => $"{Some(g.Raw, g.Takes)} makes {Some(g.Makes, g.Count)}";

    /// <summary>Why a button does nothing.</summary>
    public static string Unanswered(Stronghold land) => $"This is {Whose(land)} land, and nothing on it answers to you.";

    /// <summary>Who can get at what is in a chest, or in anything else.</summary>
    public static string Keeping(Stronghold? land, Mode mode, bool hasTeam) => land is null ? "This is wild land, so anyone can open it."
        : mode == Mode.Hardcore ? $"It opens only to you{(hasTeam ? " and your team" : "")}, but anyone can break it." : $"Nobody {(hasTeam ? "outside your team" : "else")} can open it or break it.";

    /// <summary>Why a chest won't open, or anything else that has things in it.</summary>
    public static string Shut(Stronghold land, Mode mode) =>
        $"This is {Whose(land)} land, and nothing on it opens to anybody else.{(mode == Mode.Hardcore ? " You could break it." : "")}";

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
        ClaimOutcome.Blighted => TooBlack,
        ClaimOutcome.Ruined => TooOld,
        ClaimOutcome.Lawless => TheirLand,
        _ => "",
    };

    public static string About(Mode mode) => mode == Mode.Hardcore
        ? "Hardcore: if you fall, all you carry stays where you fell for anyone to take, and your stronghold can be broken into."
        : "Normal: if you fall you keep all you carry, and nobody else can break what you build on your claim stone's land.";

    private static Item ItemOf(int code) => Item.TryRead((ushort)code, out var item) ? item : default;

    public static string Of(Quest quest) =>
        quest.Beast is { } beast ? $"Hunt {quest.Count} {Many(beast)}{(quest.Far > 0 ? $", {(quest.Far <= 8 ? "away" : quest.Far <= 24 ? "a long way" : "a very long way")} from town" : "")}" : $"Bring {quest.Count} {Of(quest.Tile)}";

    public static string Short(Quest quest) => quest.Beast is { } beast ? Many(beast) : Of(quest.Tile);

    public static string Reward(Quest quest) => $"+{quest.Land} land, {quest.Lamps} lamps, {quest.Experience} xp";

    /// <summary>What kind of country something is found in.</summary>
    public static string Where(Quest quest) => quest.Beast switch
    {
        BeastKind.Tusker => "In open country and mountains, where the sun is up.",
        BeastKind.Gloamhound => "Out in the open, where the sun is down.",
        BeastKind.Lampmoth => "In woods and marshes, and where fungus grows like trees.",
        BeastKind.Husk => "In burnt land, among crystals, or far below ground.",
        BeastKind.Skitter => "In caves, anywhere, and in hot sand.",
        BeastKind.Bandit or BeastKind.BanditArcher or BeastKind.BanditChief => "In holds of their own.",
        BeastKind.Skeleton or BeastKind.Ghast => "In any ruin that the darkness has got to.",
        BeastKind.Rabbit or BeastKind.Mouse or BeastKind.Bird or BeastKind.Butterfly => "Anywhere, all day and all night.",
        _ => quest.Tile switch
        {
            Tile.Wood => "Cut trees.",
            Tile.Stone => "Under the soil, anywhere.",
            Tile.Sand => "In dunes, and by water.",
            Tile.Umbrite => "Underground, wherever the darkness has got into the ore.",
            _ => "Underground. The rarer it is, the further from town.",
        },
    };

    public static string Of(Biome biome) => biome == Biome.Glowcaps ? "fungus woods" : biome == Biome.Ashes ? "burnt land" : biome == Biome.Shards ? "crystal woods" : biome.ToString().ToLowerInvariant();

    /// <summary>What there is to see of what one <see cref="Dial"/> is for.</summary>
    public static string Piece(Dial dial) => dial switch
    {
        Dial.Growth => "woods",
        Dial.Crags => "cliffs",
        _ => dial.ToString().ToLowerInvariant(),
    };

    private static bool IsMany(Dial dial) => dial is Dial.Trees or Dial.Growth or Dial.Hills or Dial.Crags or Dial.Caves;

    private const string TooBlack = "There is too little left here that isn't black. Nobody can call it theirs.";

    /// <summary>
    /// What Wick knows. One thing each time, starting with what is most use now. How to get from one dimension to another is
    /// for everybody to find out, so Wick has nothing to say about that.
    /// </summary>
    public static IReadOnlyList<string> Lore(bool hasClaim, double share) =>
    [
        hasClaim
            ? "Your land can't be split by shadow, so nobody can slip past your walls. They have to come over the border on foot."
            : "Find somewhere you like, stand where you'd make a home, take out your claim stone and set it down. Each of us gets one. If it's ever broken it comes back to your hand.",
        "Cut a few trees with your bare hands and make yourself a work bench. Everything starts there: tools, and then the benches for everything else.",
        "Everybody is good at something. Press K and say what you are. Anyone can work plain metal, but it takes a smith to enhance a pick, a fighter a blade and a warden a coat of mail. Builders bind brick.",
        "You've noticed, haven't you? The world isn't always the one you left. Some people never see it. You do, or you wouldn't be standing here.",
        "Before you leave anywhere worth coming back to, press N and make a card of it. You have one of this town already. Hold one up when you want to be there.",
        "You learn from every beast you bring down and every job you do. Put what you learn where you need it: the best gear in the world is only weight if you aren't able to use it.",
        "Nobody can carry everything. Strength helps, and so does a chest. What you can't hold lies at your feet, and it's anybody's until you come back for it.",
        "A bench can be bettered where it stands, and dug up and carried off without losing a thing. Stone needs coal to be made better, and so does every metal.",
        "A chest on your own land opens only to you and your team. Put two side by side and they're one big one. Out in the wild, anybody can help themselves.",
        "Each metal breaks the next one down: stone for copper, copper for iron, iron for silver, silver for gold, gold for crystal, and crystal for umbrite.",
        "Nobody ever found umbrite until the darkness came. Once it has the ore somewhere, all of that turns, coal and gold alike. It makes the best there is of anything, but a wooden haft won't hold it. It takes bone.",
        "There are people who wander about with things to trade. Have a room ready on your land, with walls all round, a door and a lamp, and sooner or later one will stay in it. They never stay long, and they don't say when they're off.",
        "A card in your deck is no use to anybody else. If you want to give one away, there are cryptographers who can seal a copy. Finding one is the trick.",
        "Far off from here, as far as there is, lives the darkness. There's only the one, and it spreads. Grass goes black, then the trees, then the ground under them, with green lightning in it.",
        share < 0.05 ? "They say the darkness is hardly awake yet. I'd use the time, if I were you."
            : share < 0.5 ? "I can feel it, you know. There is less of everything than there was. It's coming this way."
            : share < 0.85 ? "More than half of all there is has gone black. If it ever has all of this town, nobody lives through that. Nobody anywhere."
            : "Look about you. It's here. Once it has all of this town it kills everybody there is, so if anybody means to stop it, it has to be now.",
        "Where there's little left that isn't black, the land takes the life out of you. It can't stand a lamp, though. Hang one and stay close by it, and you can get your breath back.",
        "The darkness has a heart. Hurt that, and it draws back everywhere. Beat it, and we're rid of all of it for a while. It's out of reach until it has thrown all the lightning it has. Then it sinks, and that's when you go for it.",
        "It always goes back to where it came from, whether somebody beats it or it gets what it came for. And then it begins again. My grandmother saw it take this town, and here we are.",
        "Whatever you've built where the darkness has been is the worse for it. The first time that's soot and cracks. The next, the roof comes down, and after that it's a cave, and then a hill, and in the end there's only grass.",
        "Nothing you've built is ever lost while you'll still come back for it. Stand by your claim stone, press B, and for some wood and some stone you can have it just as it was.",
        "Two claim stones side by side hold as much as both. Press P and find somebody to team up with. Set yours to the east of theirs and the land grows east, to the west and it grows west.",
        "Dig up grass and you'll find tough stems in it. Wind copper round those and that's wire. It takes a builder to lay it, and a builder to see it.",
        "A builder can hang a platform on a track and ride it, swing a bridge down and turn a gate edge on. Wire them all to one button, or to something that watches for you.",
        "Wire carries nothing by itself. Stand a burner against it and feed it coal, or put wind, sun or water to work. A lamp takes a little of it, and an elevator a lot.",
        "Hang sails on a wall spinner, out where the wind is, and wire a grinder to it. Stone comes out as sand, and there's iron in deepstone if you've enough of it.",
        "There are ruins about, and nobody has been in most of them for a long time. Mind where you step in there. When the darkness gets into one, whoever died in it gets up again. Skeletons come on foot. Ghasts don't trouble with doors, or walls.",
        "Rabbits and mice, birds and butterflies: leave them be and they'll leave you be. But if one is black, with green in the cracks, it isn't what it was, and it will come for you.",
        "Bandits only come from close by. Once the darkness has got into them they'll go a good deal further for somebody's things, and they're harder to stop. You'll know them when you see them.",
        "A cart goes nowhere on an empty belly. Put coal in it, and it's a hundred squares for every lump.",
        "What you build throws echoes. Close by it's all still there, a little further and it's half a cave, and then there's nothing. Follow an echo and you'll find who built it.",
        "Anyone you can see through isn't quite where you are. The fainter they are, the further off.",
        "Armor wants hide, and tuskers and hounds have it. Shell comes from skitters and husks. Whatever you carry, you're wearing the best of it you're able to.",
        "Beasts can't follow you out of the world they're in. They won't come into town either.",
        "Do a job for Marrow or Tansy and your claim holds more land. Hang the lamps they give you where you dig.",
    ];

    public static string Greeting(Trade trade, bool anyTaken) => trade switch
    {
        Trade.Hunting => anyTaken ? "Still breathing? Good. Come back when it's done." : "Something is always eating something it shouldn't. Pick one.",
        _ => anyTaken ? "Shelves won't fill themselves. What have you got?" : "We are short of everything. Pick something you can carry.",
    };

    public static string Of(VendorKind kind) => kind.ToString().ToLowerInvariant();

    /// <summary>What a vendor has to say for themselves, and how long they mean to stay.</summary>
    /// <param name="isPassing">They are only passing through the town.</param>
    public static string Greeting(Stall stall, bool isPassing) =>
        $"{stall.Kind switch
        {
            VendorKind.Cryptographer => $"Show me a card of yours and I'll seal you a copy that anyone can use. It will cost you {Some(stall.Fee.What, stall.Fee.Count)}.",
            VendorKind.Prospector => "Metal, all of it dug by hand. Mostly my hands.",
            VendorKind.Trapper => "Everything here used to run faster than you do.",
            VendorKind.Gardener => "Mind the lamps, they're still growing.",
            _ => "If it whirrs, turns or rattles, I made it.",
        }} {(isPassing ? "I'm only passing through. If somebody had a room for me, with a door and a lamp, I'd stop a while."
            : stall.Stays switch
            {
                >= 7 => "I've only just put my things down.",
                >= 4 => "I'll be here a good while yet.",
                >= 2 => "I'll be off again before long.",
                _ => "I was just packing up.",
            })}";

    public static string Of(Deal deal) => $"{Some(deal.Gives, deal.Count)} for {Some(deal.Takes, deal.Price)}";

    /// <summary>What happened, in a few words and then in a few more.</summary>
    public static (string Title, string More) Of(Rounds rounds) => rounds.Last == Outcome.Beaten
        ? ("The heart is beaten", $"{(string.IsNullOrEmpty(rounds.By) ? "Somebody" : rounds.By)} beat the heart of the darkness, and the light is coming back everywhere. What it had already got to is the worse for it, but everything else is as it was. It will be a while before it comes again.")
        : ("The darkness has the town", "Nobody lived through it, and it has left the worlds in ruins. What people built is still there, though most of it is the worse for it. Now it is drawing back to where it came from, and it will begin again.");

    /// <summary>What has come of the darkness so far.</summary>
    public static string Past(Rounds rounds) => (rounds.Beaten, rounds.Taken) switch
    {
        (0, 0) => "It hasn't had the town yet, and nobody has beaten it.",
        (0, var taken) => $"It has had the town {Times(taken)}, and nobody has beaten it yet.",
        (var beaten, 0) => $"It has been beaten {Times(beaten)}, and has never had the town.",
        var (beaten, taken) => $"It has been beaten {Times(beaten)}, and has had the town {Times(taken)}.",
    };

    private static string Times(int n) => n switch { 1 => "once", 2 => "twice", _ => $"{n} times" };

    /// <summary>What is left to see of something that wants mending.</summary>
    public static string Of(Mend mend) => mend.Step switch
    {
        1 => "It still stands, with soot on it",
        2 => "A cave, with timbers in it",
        3 => "A small cave",
        _ => "Only a mound",
    };

    /// <summary>How far off something is, to the east or, if it is less than nothing, to the west.</summary>
    public static string Off(double squares) => (int)Math.Round(Math.Abs(squares)) is var far && far < 4 ? "right here" : $"{Count(far, "square")} {(squares < 0 ? "west" : "east")}";

    /// <summary>How far the darkness has got, as anybody could tell by looking about them.</summary>
    public static string Dread(Blight blight) => blight.IsEbbing ? "It is drawing back to where it came from." : blight.IsCleared ? "There is none of it anywhere, for now." : blight.Share switch
    {
        <= 0.01 => "It has hardly begun.",
        < 0.25 => "It has a little of what there is, a long way from the town.",
        < 0.5 => "It has more and more of what there is.",
        < 0.75 => "It has more than half of all there is.",
        < 0.9 => "There is hardly anywhere it hasn't touched.",
        _ => "It is in the town. There isn't much time.",
    };

    /// <summary>What to hold down to reach a row of the belt.</summary>
    public static string KeyFor(int row) => row switch { 0 => "Shift", 1 => "Ctrl", 2 => "Alt", _ => "" };

    /// <summary>Where in all of shadow a dimension is, as near as anybody could tell.</summary>
    public static string Whereabouts(DimensionId id) => id == DimensionId.Top ? "where the town is" : id == DimensionId.Bottom ? "where the darkness lives" : id.ClicksTo(DimensionId.Top) switch
    {
        <= 8 => "near the town",
        <= 24 => "some way from the town",
        <= 48 => "far from the town",
        <= 72 => "very far from the town",
        _ => "as far from the town as anybody goes",
    };

    /// <summary>What to call a card: whose land it is on if it is theirs, and otherwise what it is like there.</summary>
    /// <param name="isTheirs">It is on land of their own, or their team's.</param>
    public static string Of(Card card, Lands lands, bool isTheirs) =>
        lands.Town.Covers(card.Dimension, card.X) ? "the town" : isTheirs ? "your stronghold" : $"{Of(lands.At(card.Dimension, card.X).Ground.Biome)}, {Light[card.Dimension[Dial.Light]]}";

    /// <summary>What the light is like, all the way round.</summary>
    private static readonly string[] Light =
        ["noon", "midday", "afternoon", "golden hour", "sunset", "dusk", "nightfall", "deep night", "no light at all", "black night", "starlight", "first light", "sunrise", "early morning", "morning", "bright day"];

    public static string Count(int n, string what) => $"{n} {what}{(n == 1 ? "" : "s")}";
}
