using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

public enum NoticeKind : byte
{
    /// <summary>Your land is yours. A: how many columns.</summary>
    Claimed,
    StoneInUse,
    TooClose,
    InShadow,
    /// <summary>Your claim stone is in your hands again. Who: whoever broke it, or nobody if it was you.</summary>
    StoneBack,
    /// <summary>What you dug was only an echo.</summary>
    Echo,
    QuestTaken,
    /// <summary>You have as many quests as you can take.</summary>
    LogFull,
    /// <summary>A: columns gained on each side. B: lamps.</summary>
    QuestDone,
    /// <summary>You fell. Who: the person who did it. A: or the kind of beast, counted from 1. With neither, it was the darkness.</summary>
    Fell,
    /// <summary>You brought someone down. Who: them.</summary>
    Felled,
    /// <summary>A hunt moved on by one. A: how many in all. B: out of how many.</summary>
    Counted,
    /// <summary>A beast you helped bring down left something. A: the item. B: how many.</summary>
    Spoils,
    /// <summary>A: the item. B: how many.</summary>
    Made,
    /// <summary>A bench is better than it was. A: which station. B: its level now.</summary>
    Upgraded,
    /// <summary>Everything you carried is lying where you fell. Who: the dimension that is in.</summary>
    Dropped,
    /// <summary>You picked up what someone left lying. Who: them. A: 0 for all of it, 1 if some was too much to carry, 2 if all of it was.</summary>
    Found,
    /// <summary>You dug up a chest, and have what was in it. A: 1 if half of it still stands, and holds what it can.</summary>
    Emptied,
    /// <summary>Someone broke a chest on your land and has what was in it. Who: them.</summary>
    Robbed,
    /// <summary>You can't carry any more, and what you couldn't is at your feet.</summary>
    Spilled,
    /// <summary>You have reached a new level. A: which.</summary>
    Levelled,
    /// <summary>This is your team's land already, and a stone adds to it only beside one that is there.</summary>
    SetBeside,
    /// <summary>A claim stone has been set beside your team's. Who: whose, or nobody if it is yours. A: how many columns there are now. B: how many it added.</summary>
    Combined,
    /// <summary>A teammate's claim stone is gone from where it stood. Who: whose. A: how many columns went with it. B: 1 if it was broken, and not taken up.</summary>
    TeamStoneGone,
    /// <summary>Someone would like to be in a team with you. Who: them. A: 1 if it is their team you would be in.</summary>
    TeamAsked,
    /// <summary>Your team has someone new. Who: them. A: 1 if it is you who are new, and then Who is whoever you agreed it with.</summary>
    TeamJoined,
    /// <summary>Someone has left your team. Who: them. A: 1 if whoever leads it sent them away.</summary>
    TeamLeft,
    /// <summary>You are on your own again. Who: whoever sent you away, or nobody if you left.</summary>
    TeamOver,
    TeamFull,
    /// <summary>You are both in teams. Who: the other one.</summary>
    TeamElsewhere,
    /// <summary>Your team's stronghold is as wide as one can be.</summary>
    Widest,
    /// <summary>You pressed a button, and there is nothing for it to set off. A: 1 if there is a wire, but nothing on it.</summary>
    Unwired,
    /// <summary>You told a detector what to look for. A: which kind of <see cref="Part"/> it is now.</summary>
    Noticing,
    /// <summary>You pressed a button, and what it should turn hasn't the room to. A: which <see cref="MachineKind"/> it is.</summary>
    NoRoom,
    /// <summary>You pressed a button, and there isn't the power for what it sets off. A: 0 if no generator is wired to it, 1 if none of them can run, 2 if they can't make enough. B: how much they can.</summary>
    NoPower,
    /// <summary>You pressed a button, and a cart hasn't the coal to come. A: how much more it needs.</summary>
    NoFuel,
    /// <summary>You made a card of where you are. A: how many you have now.</summary>
    Snapped,
    /// <summary>You have as many cards as anyone can.</summary>
    DeckFull,
    /// <summary>Corrupted land is nobody's to claim.</summary>
    Unclaimable,
    /// <summary>You have walked onto corrupted land.</summary>
    Blighted,
    /// <summary>The corruption has come nearer to the town. A: how many clicks it is off.</summary>
    Nearing,
    /// <summary>The corruption has the town.</summary>
    TownTaken,
    /// <summary>The corruption had the town, and doesn't any more.</summary>
    TownFreed,
    /// <summary>The heart of the darkness has been beaten. Who: whoever did it.</summary>
    HeartBeaten,
    /// <summary>The heart of the darkness beats again.</summary>
    HeartBack,
}

/// <summary>How someone stands with you.</summary>
public enum Bond : byte { Stranger, You, Teammate, AskedYou, AskedByYou }

/// <summary>Someone you play with, or could.</summary>
/// <param name="IsHere">They are playing right now.</param>
/// <param name="HasTeam">They are in a team, yours or another.</param>
public readonly record struct Person(string Name, Bond Bond, bool IsHere, bool HasTeam);

/// <summary>Things lying in the world for whoever comes by: what someone let go of, couldn't carry, or had on them when they fell in a hardcore world.</summary>
internal sealed record Bundle(int Id, string Whose, DimensionId Dimension, double X, double Feet, IReadOnlyList<(Item Item, int Count)> Holds);

/// <summary>Something one player should be told. The words are for their own screen to choose.</summary>
public sealed record Notice(NoticeKind Kind, string Who = "", int A = 0, int B = 0);

/// <summary>Someone in the realm right now.</summary>
public sealed class Traveller
{
    internal Traveller(int id, string key, Journey journey, QuestLog quests) => (Id, Key, Journey, Quests) = (id, key, journey, quests);

    public int Id { get; }
    /// <summary>Proof of who they are, whatever they call themselves.</summary>
    public string Key { get; }
    public string Name => Journey.Name;
    public Journey Journey { get; }
    public QuestLog Quests { get; }
    /// <summary>What they keep to hand. The arranging is all theirs, and this is only kept for them.</summary>
    public Belt Belt { get; internal set; } = Belt.Empty;
    internal bool ToldOfEchoes { get; set; }
    internal bool ToldOfBlight { get; set; }
    /// <summary>They are in the light of a lamp, or were when last it was looked into.</summary>
    internal bool IsInLight { get; set; }
}

/// <summary>What is kept of a player between visits.</summary>
internal sealed record Remembered(string Key, string Name, DimensionId Here, double X, double Feet, double Health, IReadOnlyList<(Item Item, int Count)> Pack, int Finished, IReadOnlyList<(Quest Quest, int Slain)> Quests, CharacterState Character = default, Belt? Belt = null, IReadOnlyList<Card>? Cards = null);

public enum Entry
{
    Welcome,
    BadName,
    /// <summary>Someone else goes by that name here.</summary>
    NameTaken,
    AlreadyHere,
}

/// <summary>
/// One world and everyone in it. This is where the rules are kept, on whichever computer is the host: players only ever
/// say what they want (<see cref="Intent"/>), and what happens is decided here.
/// </summary>
public sealed class Realm
{
    /// <summary>One set of dimensions for everybody, so a combination means the same place in every realm.</summary>
    public const ulong Universe = 1;
    public const int LongestName = 16;

    /// <summary>Bundles a world will hold. Past that the oldest are gone, or an old world would fill up with them.</summary>
    internal const int MostBundles = 500;
    /// <summary>And how many of them can be one person's, or somebody could throw stones about until everyone else's things were gone.</summary>
    internal const int MostBundlesEach = 20;
    /// <summary>Ticks between one look at who is in the light of a lamp and the next. Nothing about it changes any faster.</summary>
    private const int Glance = 10;
    /// <summary>Clicks between one word to everybody of how near the corruption is and the next.</summary>
    private const int Milestone = 8;
    /// <summary>What there is for everyone who hurt the heart of the darkness, once it is beaten.</summary>
    private const int Crystals = 20, Renown = 800;
    /// <summary>Columns either side in which others are worth telling a player about.</summary>
    private const int Earshot = 64;

    private readonly Dictionary<string, Remembered> _known = new(StringComparer.Ordinal);
    private readonly List<Traveller> _here = [];
    private readonly List<Journey> _journeys = [];
    private readonly List<Bundle> _bundles = [];
    private readonly Herd _herd;
    private readonly Darkness _darkness;
    private readonly Machinery _machinery;
    private readonly Engines _engines;
    private int _lastId, _lastBundle, _comings, _glance;

    public Realm(ulong seed = Universe, EditBook? edits = null, ClaimBook? claims = null, int roomy = Lands.Roomy, Random? random = null, Mode mode = Mode.Normal)
    {
        (Seed, Edits, Claims) = (seed, edits ?? new EditBook(), claims ?? new ClaimBook());
        Claims.Mode = mode;
        Lands = new Lands(new Land(seed), Edits, Claims, roomy);
        random ??= new Random();
        _herd = new Herd(Lands, Claims, random);
        _darkness = new Darkness(Lands, random);
        Lands.Blight.Reach = Darkness.AtFirst;
        _engines = new Engines(Lands, Chests);
        _machinery = new Machinery(Lands, Claims, _engines);
    }

    public ulong Seed { get; }

    /// <summary>
    /// Tells this world from every other. The land is the same in all of them, but not what was built there, and whoever
    /// remembers what they saw has to know where it was.
    /// </summary>
    public ulong World { get; internal set; } = (ulong)Random.Shared.NextInt64(long.MinValue, long.MaxValue);

    public Mode Mode => Claims.Mode;
    public EditBook Edits { get; }
    public ClaimBook Claims { get; }
    public ChestBook Chests { get; } = new();
    public Lands Lands { get; }
    public Town Town => Lands.Town;
    public IReadOnlyList<Traveller> Here => _here;
    public IReadOnlyList<Beast> Beasts => _herd.All;
    /// <summary>The heart of the darkness, or null while it is beaten.</summary>
    public Heart? Heart => _darkness.Heart;
    internal DarknessState DarknessKept { get => _darkness.State; set => _darkness.State = value; }
    /// <summary>Goes up whenever anyone's <see cref="Company"/> may have changed.</summary>
    public int CompanyChanges => _comings + Claims.Teams.Changes;
    internal IReadOnlyList<Bundle> Bundles => _bundles;

    /// <summary>Raised with something to tell one player.</summary>
    public event Action<Traveller, Notice>? Told;

    /// <summary>Where someone new arrives: the town square, unless the realm says otherwise.</summary>
    public (DimensionId Id, int X)? Arrivals { get; init; }

    /// <summary>What someone new arrives with. Whatever is too much for them to carry is at their feet.</summary>
    public IReadOnlyList<(Item Item, int Count)> Gifts { get; init; } = [];

    /// <summary>What someone new has learnt already.</summary>
    public int Schooling { get; init; }

    /// <summary>What someone new is already, if the realm is for one kind of person.</summary>
    public CharacterClass Calling { get; init; }

    /// <summary>What someone new has put the points they came with into, one for each time it is named. It takes a calling.</summary>
    public IReadOnlyList<AttributeKind> Practice { get; init; } = [];

    /// <summary>How far the corruption has come already.</summary>
    public double Corruption { init => Lands.Blight.Reach = value; }

    /// <summary>Trims a name to something that can be shown, or null if nothing is left to call them by.</summary>
    public static string? CleanName(string? name)
    {
        var kept = string.Join(' ', new string([.. (name ?? "").Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_' or '\'')]).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return kept.Length == 0 ? null : kept.Length <= LongestName ? kept : kept[..LongestName].TrimEnd();
    }

    /// <summary>
    /// Lets someone in, and gives them back everything they left with. They are known by their key and not their name, so
    /// nobody can take over a stronghold by typing its owner's name.
    /// </summary>
    public Entry Join(string key, string name, out Traveller? traveller)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        traveller = null;
        if (CleanName(name) is not { } clean) return Entry.BadName;
        if (_here.Exists(t => t.Key == key)) return Entry.AlreadyHere;
        bool Clashes(string other) => other.Equals(clean, StringComparison.OrdinalIgnoreCase);
        if (_known.Values.Any(o => o.Key != key && Clashes(o.Name))) return Entry.NameTaken;
        // Land can be held by someone never met here, and taking their name would take it from them.
        var known = _known.TryGetValue(key, out var r);
        if (Claims.All.Select(c => c.Holder).Concat(Claims.Teams.All.SelectMany(t => t)).Any(n => n != r?.Name && Clashes(n))) return Entry.NameTaken;

        Journey journey;
        var quests = new QuestLog();
        if (known && r is not null)
        {
            if (r.Name != clean) Claims.Rename(r.Name, clean);
            var pack = new Pack();
            pack.Replace(r.Pack);
            var character = new Character();
            character.TryRestore(r.Character);
            journey = new Journey(clean, Lands, Claims, r.Here, r.X, r.Feet, pack, r.Health, Chests, character);
            quests.Restore(r.Finished, r.Quests);
            journey.Deck.Restore(r.Cards ?? []);
        }
        else
        {
            var (id, x) = Arrivals ?? (Town.Dimension, Town.Middle);
            journey = new Journey(clean, Lands, Claims, id, x, Chests);
            foreach (var (item, count) in Gifts) journey.Gain(item, count);
            journey.Character.Learn(Schooling);
            if (Calling != CharacterClass.None) journey.Character.TryChoose(Calling);
            foreach (var kind in Practice) journey.Character.TryRaise(kind);
            journey.Correct(journey.Character.FullHealth, 0);
            journey.Character.Dress(Looks.Of(clean));
        }
        traveller = new Traveller(++_lastId, key, journey, quests) { Belt = r?.Belt ?? Belt.Empty };
        _known[key] = Remember(traveller);
        _here.Add(traveller);
        _journeys.Add(journey);
        _comings++;
        return Entry.Welcome;
    }

    public void Leave(Traveller traveller)
    {
        if (!_here.Remove(traveller)) return;
        _journeys.Remove(traveller.Journey);
        _comings++;
        Claims.Teams.Forget(traveller.Name);
        // Someone who only looked in leaves nothing behind, not even their name taken.
        if (HasDoneNothing(traveller)) _known.Remove(traveller.Key);
        else _known[traveller.Key] = Remember(traveller);
    }

    private bool HasDoneNothing(Traveller t)
    {
        var (id, x) = Arrivals ?? (Town.Dimension, Town.Middle);
        return t.Journey.Here == id && Math.Abs(Land.Between(x, t.Journey.Body.X)) < 100 && t.Quests is { Finished: 0, Taken.Count: 0 }
            && Claims.Of(t.Name) is null && t.Journey.Team.Count == 0 && t.Journey.Deck.Taken.Count == 0 && Gifts.Count == 0 && t.Journey.Pack.Counts.Count == 0 && t.Journey.Character is { Experience: 0, Class: CharacterClass.None };
    }

    /// <summary>One tick of one player doing what they want.</summary>
    public void Act(Traveller t, Intent want)
    {
        var journey = t.Journey;
        journey.Step(want, Journey.Tick);
        switch (journey.Claimed)
        {
            case ClaimOutcome.Granted when Claims.StrongholdOf(t.Name) is { } land:
                if (land.Claims.Count == 1) Told?.Invoke(t, new(NoticeKind.Claimed, A: land.Wide));
                else foreach (var o in Team(t.Name)) Told?.Invoke(o, new(NoticeKind.Combined, o == t ? "" : t.Name, land.Wide, land.Wide - land.Without(t.Name)!.Wide));
                break;
            case ClaimOutcome.Apart: Told?.Invoke(t, new(NoticeKind.SetBeside)); break;
            case ClaimOutcome.Widest: Told?.Invoke(t, new(NoticeKind.Widest)); break;
            case ClaimOutcome.StoneInUse: Told?.Invoke(t, new(NoticeKind.StoneInUse)); break;
            case ClaimOutcome.TooClose: Told?.Invoke(t, new(NoticeKind.TooClose)); break;
            case ClaimOutcome.InShadow: Told?.Invoke(t, new(NoticeKind.InShadow)); break;
            case ClaimOutcome.Blighted: Told?.Invoke(t, new(NoticeKind.Unclaimable)); break;
        }
        if (journey.Unclaimed is var (claim, lost)) TellOfStone(claim.Holder, lost, t.Name == claim.Holder ? "" : t.Name);
        if (journey.DugEcho && !t.ToldOfEchoes)
        {
            t.ToldOfEchoes = true;
            Told?.Invoke(t, new(NoticeKind.Echo));
        }
        if (journey.Emptied is var (halfIsLeft, on))
        {
            Told?.Invoke(t, new(NoticeKind.Emptied, A: halfIsLeft ? 1 : 0));
            if (on is not null && !Claims.IsTheirs(t.Name, on))
                foreach (var robbed in _here.Where(o => Claims.IsTheirs(o.Name, on))) Told?.Invoke(robbed, new(NoticeKind.Robbed, t.Name));
        }
        Spill(t);
        if (journey.Swung is { } at) Strike(t, at);
    }

    /// <summary>One tick of everything that isn't a player.</summary>
    public void Step(double dt = Journey.Tick)
    {
        var standing = _here.Where(t => t.Journey.Fallen <= 0).ToArray();
        _herd.Step(_journeys, dt);
        Spread(standing, dt);
        foreach (var t in standing)
            if (t.Journey.Fallen > 0) Fall(t);
        _machinery.Signal(_journeys, _herd.All);
        if (_machinery.IsRunning) _machinery.Step([.. _journeys.Select(j => j.AsPassenger), .. _herd.All.Select(b => new Passenger(b.Body, b.Dimension, (x, row) => Lands.At(b.Dimension, x)[row]))], dt);
        _engines.Step(_journeys.Select(j => j.Here), dt);
    }

    /// <summary>What someone is, once and for all.</summary>
    public void Choose(Traveller t, CharacterClass who) => t.Journey.Character.TryChoose(who);

    public void Dress(Traveller t, Looks looks) => t.Journey.Character.Dress(looks);

    public void Arrange(Traveller t, Belt belt) => t.Belt = belt;

    /// <summary>Makes a card of where someone is, for their deck.</summary>
    public void Snap(Traveller t)
    {
        if (t.Journey.Fallen > 0) return;
        var isMade = t.Journey.TrySnap();
        Told?.Invoke(t, isMade ? new(NoticeKind.Snapped, A: t.Journey.Deck.All.Count) : new(NoticeKind.DeckFull));
    }

    /// <summary>Throws one of someone's cards away.</summary>
    public void Discard(Traveller t, int which) => t.Journey.Deck.TryDiscard(which);

    /// <summary>Puts one of someone's points into an attribute.</summary>
    public void Raise(Traveller t, AttributeKind kind) => t.Journey.Character.TryRaise(kind);

    /// <summary>Lets go of so many of something, or as many as they have. It lies at their feet, for anyone.</summary>
    public void Drop(Traveller t, Item item, int count)
    {
        count = Math.Min(count, t.Journey.Pack[item]);
        if (t.Journey.Fallen <= 0 && count > 0 && t.Journey.Pack.TryTake(item, count)) Lay(t, [(item, count)]);
    }

    /// <summary>Picks up whatever lies beside someone, what is worth most first, and leaves what is too much to carry.</summary>
    public void PickUp(Traveller t)
    {
        var journey = t.Journey;
        if (journey.Fallen > 0) return;
        var beside = _bundles.Where(b => journey.IsBeside(b.Dimension, b.X, b.Feet)).OrderBy(b => Math.Abs(Land.Between(b.X, journey.Body.X))).ToArray();
        var tookAny = false;
        foreach (var bundle in beside)
        {
            var (left, took) = (new List<(Item Item, int Count)>(), false);
            foreach (var (item, count) in bundle.Holds.OrderByDescending(h => h.Item))
            {
                var held = Math.Min(count, journey.RoomFor(item));
                if (held < count) left.Add((item, count - held));
                if (held == 0) continue;
                journey.Pack.Add(item, held);
                took = true;
            }
            if (!took) continue;
            if (left.Count == 0) _bundles.Remove(bundle);
            else _bundles[_bundles.IndexOf(bundle)] = bundle with { Holds = left };
            Told?.Invoke(t, new(NoticeKind.Found, bundle.Whose, left.Count == 0 ? 0 : 1));
            tookAny = true;
        }
        if (beside.Length > 0 && !tookAny) Told?.Invoke(t, new(NoticeKind.Found, beside[0].Whose, 2));
    }

    /// <summary>Makes something, if they are at the right bench and have what it takes.</summary>
    public void Make(Traveller t, int which)
    {
        if (which < 0 || which >= Craft.All.Length) return;
        var recipe = Craft.All[which];
        if (t.Journey.TryMake(recipe)) Told?.Invoke(t, new(NoticeKind.Made, A: recipe.Makes.Code, B: recipe.Count));
    }

    public void Upgrade(Traveller t, Station station)
    {
        if (t.Journey.TryUpgrade(station) is { } level) Told?.Invoke(t, new(NoticeKind.Upgraded, A: (int)station, B: level));
    }

    /// <summary>Puts something in whatever stands at a spot to keep it in, for a world that is made ready before anybody comes.</summary>
    public void Stock(DimensionId id, Spot at, Item item, int count)
    {
        if (Chests.Of(Lands, id, at) is not { } store || !store.Takes(item)) throw new ArgumentException($"There is nothing at {at} that would keep {item}.", nameof(at));
        store.Add(item, count);
    }

    /// <summary>Opens the chest at a spot for someone, or whatever else has things put in it, or with no spot, shuts the one they have open.</summary>
    public void Open(Traveller t, Spot? at) => t.Journey.Open(at);

    /// <summary>Presses a button for someone, or has a detector look for something else.</summary>
    public void Work(Traveller t, Spot at)
    {
        if (!t.Journey.CanWork(at)) return;
        var (id, fitting) = (t.Journey.Curtain.At(at.X), t.Journey.FittingAt(at));
        if (fitting.Part == Part.Button)
        {
            if (_machinery.Press(id, at) is { } why) Told?.Invoke(t, why);
            return;
        }
        Lands.Fit(id, at.X, at.Row, fitting.With(fitting.Part.Next()));
        Told?.Invoke(t, new(NoticeKind.Noticing, A: (int)fitting.Part.Next()));
    }

    public void PutIn(Traveller t, Item item, int count) => t.Journey.PutIn(item, count);

    public void TakeOut(Traveller t, Item item, int count) => t.Journey.TakeOut(item, count);

    /// <summary>Sees someone off land they aren't wanted on, or are shut in on. Where walls can be dug through there is no need of it.</summary>
    public void ShowOut(Traveller t)
    {
        if (Mode == Mode.Normal) t.Journey.TryLeaveLand();
    }

    /// <summary>Talking to a villager hands in whatever has been done for them.</summary>
    public void Talk(Traveller t, Trade trade)
    {
        if (!IsBeside(t, trade)) return;
        while (t.Quests.HandIn(trade, t.Journey.Pack) is { } done)
        {
            Claims.Grow(t.Name, done.Land);
            t.Journey.Gain(Tile.Lamp, done.Lamps);
            Told?.Invoke(t, new(NoticeKind.QuestDone, A: done.Land, B: done.Lamps));
            Learn(t, done.Experience);
        }
        Spill(t);
    }

    /// <summary>Takes a quest on, unless the corruption has the town. Then there is only one thing anybody there wants done.</summary>
    public void Take(Traveller t, Trade trade, int which)
    {
        if (!IsBeside(t, trade) || Lands.Blight.HasTown) return;
        var offers = t.Quests.Offers(t.Name, trade);
        if (which < 0 || which >= offers.Count) return;
        if (t.Quests.TryTake(offers[which])) Told?.Invoke(t, new(NoticeKind.QuestTaken));
        else if (t.Quests.Taken.Count >= QuestLog.Most) Told?.Invoke(t, new(NoticeKind.LogFull));
    }

    public void GiveUp(Traveller t, int which) => t.Quests.TryGiveUp(which);

    /// <summary>
    /// Everyone a player might want to know of: their own team, whoever leads it first, or only themselves if they have
    /// none, and then whoever else is playing.
    /// </summary>
    public IReadOnlyList<Person> Company(Traveller t)
    {
        var (teams, team) = (Claims.Teams, t.Journey.Team);
        var ours = team.Select(n => new Person(n, n == t.Name ? Bond.You : Bond.Teammate, _here.Exists(o => o.Name == n), true));
        var others = _here.Where(o => o != t && !team.Contains(o.Name)).OrderBy(o => o.Name, StringComparer.OrdinalIgnoreCase).Select(o => new Person(o.Name,
            teams.HasAsked(o.Name, t.Name) ? Bond.AskedYou : teams.HasAsked(t.Name, o.Name) ? Bond.AskedByYou : Bond.Stranger, true, o.Journey.Team.Count > 0));
        return [.. team.Count > 0 ? ours : [new Person(t.Name, Bond.You, true, false)], .. others];
    }

    /// <summary>Someone would like to be in a team with someone else who is here. If the other has asked them already, they are.</summary>
    public void TeamUp(Traveller t, string with)
    {
        if (_here.Find(o => o.Name == with) is not { } other || other == t) return;
        var hasTeam = t.Journey.Team.Count > 0;
        var (newcomer, host) = hasTeam ? (other, t) : (t, other);
        switch (Claims.Teams.Ask(t.Name, with))
        {
            case TeamOutcome.Asked: Told?.Invoke(other, new(NoticeKind.TeamAsked, t.Name, hasTeam ? 1 : 0)); break;
            case TeamOutcome.Full: Told?.Invoke(t, new(NoticeKind.TeamFull)); break;
            case TeamOutcome.Elsewhere: Told?.Invoke(t, new(NoticeKind.TeamElsewhere, with)); break;
            case TeamOutcome.Joined:
                foreach (var o in Team(t.Name)) Told?.Invoke(o, o == newcomer ? new(NoticeKind.TeamJoined, host.Name, 1) : new(NoticeKind.TeamJoined, newcomer.Name));
                break;
        }
    }

    /// <summary>
    /// Takes someone out of a team: anyone may leave, and whoever leads it may send others away. A stone that stood with
    /// the team's goes with whoever it belongs to, and the land it added goes wild. One that stands alone stays.
    /// </summary>
    public void PartWith(Traveller t, string who)
    {
        var team = t.Journey.Team;
        if (!team.Contains(who) || (who != t.Name && team[0] != t.Name)) return;
        if (Claims.StrongholdOf(who) is { Claims.Count: > 1 } land && land.Of(who) is { } claim)
        {
            Claims.Remove(who);
            var above = Lands.At(claim.Dimension, claim.X)[claim.Row - 1];
            Lands.Change(claim.Dimension, claim.X, claim.Row, above == Tile.Water ? Tile.Water : Tile.Air);
            TellOfStone(who, land.Wide - (land.Without(who)?.Wide ?? 0), "");
        }
        Traveller[] left = [.. Team(who).Where(o => o.Name != who)];
        Claims.Teams.Leave(who);
        foreach (var o in left) Told?.Invoke(o, new(NoticeKind.TeamLeft, who, who == t.Name ? 0 : 1));
        if (_here.Find(o => o.Name == who) is { } gone) Told?.Invoke(gone, new(NoticeKind.TeamOver, gone == t ? "" : t.Name));
    }

    /// <summary>Everyone and everything else a player might be able to see.</summary>
    public IEnumerable<Sighting> Around(Traveller t)
    {
        foreach (var other in _here)
            if (other != t && IsNear(t, other.Journey.Here, other.Journey.Body.X))
                yield return new Sighting(other.Id, null, other.Name, other.Journey.Here, other.Journey.Body.X, other.Journey.Body.Feet, other.Journey.Body.Facing)
                {
                    Health = (float)(other.Journey.Health / other.Journey.Character.FullHealth), Swing = (float)other.Journey.Swing, Grounded = other.Journey.Body.Grounded,
                    Outfit = Outfit.Of(other.Journey), Looks = other.Journey.Character.Looks, Rides = Machinery.UnderfootOf(Lands, other.Journey.Here, other.Journey.Body),
                };
        foreach (var beast in _herd.All)
            if (IsNear(t, beast.Dimension, beast.Body.X))
                yield return new Sighting(beast.Id, beast.Kind, "", beast.Dimension, beast.Body.X, beast.Body.Feet, beast.Body.Facing)
                {
                    Health = (float)Math.Clamp(beast.Health / beast.FullHealth, 0, 1), Grounded = beast.Body.Grounded, Rides = Machinery.UnderfootOf(Lands, beast.Dimension, beast.Body),
                };
        foreach (var bundle in _bundles)
            if (IsNear(t, bundle.Dimension, bundle.X))
                yield return new Sighting(bundle.Id, null, bundle.Whose, bundle.Dimension, bundle.X, bundle.Feet, 1) { IsBundle = true };
    }

    /// <summary>The heart of the darkness, if it is near enough for a player to see.</summary>
    internal Heart? HeartNear(Traveller t) => Heart is { } heart && IsNear(t, DimensionId.Bottom, heart.X) ? heart : null;

    private static bool IsNear(Traveller t, DimensionId id, double x) => id.ClicksTo(t.Journey.Here) <= Sight.Reach && Math.Abs(Land.Between(t.Journey.Body.X, x)) <= Earshot;

    /// <summary>Everything that can move and is near enough for a player to see.</summary>
    internal IEnumerable<Machine> MachinesAround(Traveller t) =>
        Lands.Machines.All.Where(m => IsNear(t, m.Dimension, m.Motion.At.X));

    /// <summary>Puts a beast in the world. For setting a scene; beasts find their own way in otherwise.</summary>
    public Beast Loose(BeastKind kind, DimensionId id, double x, double feet) => _herd.Add(kind, id, x, feet);

    internal IEnumerable<Remembered> Everybody()
    {
        foreach (var t in _here) _known[t.Key] = Remember(t);
        return _known.Values;
    }

    /// <summary>Leaves something lying in the world.</summary>
    internal void Leave(string whose, DimensionId id, double x, double feet, IReadOnlyList<(Item Item, int Count)> holds)
    {
        if (_bundles.Count >= MostBundles) _bundles.RemoveAt(0);
        _bundles.Add(new Bundle(++_lastBundle, whose, id, x, feet, holds));
    }

    internal bool Recall(Remembered r) =>
        CleanName(r.Name) == r.Name && new Character().TryRestore(r.Character) && !_known.Values.Any(o => o.Name.Equals(r.Name, StringComparison.OrdinalIgnoreCase)) && new QuestLog().Restore(r.Finished, r.Quests) && _known.TryAdd(r.Key, r);

    /// <summary>Whoever is here of someone's team, them too, or only them if they have none.</summary>
    private Traveller[] Team(string player) => [.. _here.Where(o => Claims.Teams.AreTogether(player, o.Name))];

    /// <param name="by">Whoever broke it, or nobody if its owner took it up.</param>
    private void TellOfStone(string owner, int lost, string by)
    {
        foreach (var o in Team(owner)) Told?.Invoke(o, o.Name == owner ? new(NoticeKind.StoneBack, by) : new(NoticeKind.TeamStoneGone, owner, lost, by.Length > 0 ? 1 : 0));
    }

    private bool IsBeside(Traveller t, Trade trade) => t.Journey.Fallen <= 0 && Town.Beside(t.Journey.Here, t.Journey.Body.X, t.Journey.Body.Feet)?.Trade == trade;

    private void Fall(Traveller t)
    {
        var journey = t.Journey;
        Told?.Invoke(t, journey.Foe.Kind is { } kind ? new(NoticeKind.Fell, A: (int)kind + 1) : new(NoticeKind.Fell, journey.Foe.Name));
        if (Mode != Mode.Hardcore || journey.Pack.Counts.Count == 0) return;
        Lay(t, journey.Pack.List);
        journey.Pack.Replace([]);
        Told?.Invoke(t, new(NoticeKind.Dropped, journey.Here.ToString()));
    }

    /// <summary>Lays things on the ground under someone, along with anything of theirs that is lying there already. So a heap keeps up with whoever goes on digging.</summary>
    private void Lay(Traveller t, IReadOnlyList<(Item Item, int Count)> holds)
    {
        var (journey, x, row) = (t.Journey, t.Journey.Body.X, (int)Math.Ceiling(t.Journey.Body.Feet - 0.01));
        var column = journey.ColumnAt(journey.Body.Column);
        while (row < Column.Height && !column[row].IsSolid()) row++;
        var theirs = _bundles.Where(b => b.Whose == t.Name).ToList();
        if (theirs.Find(b => b.Dimension == journey.Here && Journey.AreClose((b.X, b.Feet), (x, row))) is { } near)
        {
            _bundles.Remove(near);
            holds = [.. near.Holds.Concat(holds).GroupBy(h => h.Item).Select(g => (g.Key, g.Sum(h => h.Count)))];
        }
        else if (theirs.Count >= MostBundlesEach) _bundles.Remove(theirs[0]);
        Leave(t.Name, journey.Here, x, row, holds);
    }

    /// <summary>Whatever someone came by and couldn't carry is laid at their feet, and not lost.</summary>
    private void Spill(Traveller t)
    {
        if (t.Journey.TakeSpilled() is not { Count: > 0 } spilled) return;
        Lay(t, [.. spilled.GroupBy(h => h.Item).Select(g => (g.Key, g.Sum(h => h.Count)))]);
        Told?.Invoke(t, new(NoticeKind.Spilled));
    }

    private void Learn(Traveller t, int experience)
    {
        if (t.Journey.Character.Learn(experience)) Told?.Invoke(t, new(NoticeKind.Levelled, A: t.Journey.Character.Level));
    }

    /// <summary>In a normal world a claim keeps the peace on its land, or its stone would guard a stronghold's walls and nobody in it.</summary>
    private bool IsPeaceful(Journey journey) => Mode == Mode.Normal && journey.Ground is not null;

    /// <summary>A swing hits whatever is in front of it, in this dimension, with no wall between, but never a teammate.</summary>
    private void Strike(Traveller t, Spot at)
    {
        var (body, here, weapon) = (t.Journey.Body, t.Journey.Here, Weapon.Of(t.Journey.Held));
        if (Town.Covers(here, body.Column)) return;
        var (dx, dy) = (at.X + 0.5 - body.X, at.Row + 0.5 - body.Waist);
        var far = Math.Max(0.01, Math.Sqrt(dx * dx + dy * dy));
        var reach = Math.Min(far, weapon.Reach - weapon.Width);
        var (tipX, tipY) = (body.X + dx / far * reach, body.Waist + dy / far * reach);

        foreach (var beast in _herd.All)
        {
            if (beast.Dimension != here || beast.Health <= 0 || !Hits(beast.Body)) continue;
            var way = Land.Between(body.X, beast.Body.X) < 0 ? -1 : 1;
            beast.Health -= weapon.Harm;
            beast.HurtBy.Add(t.Name);
            beast.Stunned = 0.28;
            beast.Body.Knock(way * 12, beast.Nature.Flies ? 0 : -9);
            if (beast.Health <= 0) Share(beast);
        }
        if (here == DimensionId.Bottom && Heart is not null && Hits(_darkness.Body) && _darkness.Hurt(weapon.Harm, t.Name)) Beat();
        foreach (var other in _here)
        {
            if (other == t || Claims.Teams.AreTogether(t.Name, other.Name) || !_herd.IsFair(other.Journey, here) || IsPeaceful(t.Journey) || IsPeaceful(other.Journey) || !Hits(other.Journey.Body)) continue;
            var way = Land.Between(body.X, other.Journey.Body.X) < 0 ? -1 : 1;
            if (!other.Journey.Hurt(weapon.Harm, way, t.Name, null) || other.Journey.Fallen <= 0) continue;
            Fall(other);
            Told?.Invoke(t, new(NoticeKind.Felled, other.Name));
        }

        bool Hits(Body target)
        {
            var offX = Math.Max(0, Math.Abs(Land.Between(tipX, target.X)) - target.Build.HalfWidth);
            var offY = Math.Max(0, Math.Abs(tipY - target.Waist) - target.Build.Height / 2);
            if (offX * offX + offY * offY > weapon.Width * weapon.Width) return false;
            var (alongX, alongY) = (Land.Between(body.X, target.X), target.Waist - body.Waist);
            var steps = (int)Math.Ceiling(Math.Max(Math.Abs(alongX), Math.Abs(alongY)) * 2);
            for (var n = 1; n < steps; n++)
            {
                var spot = new Spot((int)Math.Floor(body.X + alongX * n / steps), (int)Math.Floor(body.Waist + alongY * n / steps));
                // A shut door stops a blow from either side, but not the one somebody is standing in.
                if (t.Journey.TileAt(spot.X, spot.Row).IsSolid() && !body.Covers(spot) && !target.Covers(spot)) return false;
            }
            return true;
        }
    }

    /// <summary>One tick of the corruption, and of whoever is on land that it has.</summary>
    private void Spread(Traveller[] standing, double dt)
    {
        var (before, had, blight) = (Lands.Blight.Reach, Lands.Blight.HasTown, Lands.Blight);
        if (_darkness.Step(_journeys, dt)) Tell(new(NoticeKind.HeartBack));
        else if (blight.HasTown != had) Tell(new(had ? NoticeKind.TownFreed : NoticeKind.TownTaken));
        else if (!blight.HasTown && blight.Reach > before && Math.Floor(blight.Reach / Milestone) > Math.Floor(before / Milestone)) Tell(new(NoticeKind.Nearing, A: (int)Math.Ceiling(blight.FromTown)));

        var isGlancing = ++_glance % Glance == 0;
        foreach (var t in standing)
        {
            // Nobody comes to any harm of it in the town, even once it is there, or whoever has only just come would have nowhere to be.
            var (journey, at) = (t.Journey, t.Journey.Body.Column);
            if (!blight.IsOn(journey.Here, at) || Claims.At(journey.Here, at) is { IsCommon: true }) continue;
            if (!t.ToldOfBlight)
            {
                t.ToldOfBlight = true;
                Told?.Invoke(t, new(NoticeKind.Blighted));
            }
            if (isGlancing) t.IsInLight = journey.IsInLight();
            if (!t.IsInLight) journey.Wither(Darkness.Wither * dt);
        }
    }

    /// <summary>The heart of the darkness is beaten. Everyone who had a hand in it gets their share, and everyone hears of it.</summary>
    private void Beat()
    {
        var who = _here.Where(t => _darkness.HurtBy.Contains(t.Name)).ToArray();
        Tell(new(NoticeKind.HeartBeaten, string.Join(", ", who.Select(t => t.Name))));
        foreach (var t in who)
        {
            t.Journey.Gain(Tile.Crystal, Crystals);
            Told?.Invoke(t, new(NoticeKind.Spoils, A: ((Item)Tile.Crystal).Code, B: Crystals));
            Spill(t);
            Learn(t, Renown);
        }
        _darkness.HurtBy.Clear();
    }

    private void Tell(Notice notice)
    {
        foreach (var t in _here.ToArray()) Told?.Invoke(t, notice);
    }

    private void Share(Beast beast)
    {
        foreach (var hunter in _here.Where(t => beast.HurtBy.Contains(t.Name) && t.Journey.Fallen <= 0))
        {
            var (good, count) = beast.Nature.Leaves;
            hunter.Journey.Gain(good, count);
            Told?.Invoke(hunter, new(NoticeKind.Spoils, A: ((Item)good).Code, B: count));
            Spill(hunter);
            Learn(hunter, beast.Experience);
            if (!hunter.Quests.Slew(beast.Kind, beast.Dimension.ClicksTo(Town.Dimension))) continue;
            var (quest, slain) = hunter.Quests.Taken.First(q => q.Quest.Beast == beast.Kind);
            Told?.Invoke(hunter, new(NoticeKind.Counted, A: slain, B: quest.Count));
        }
    }

    /// <summary>Someone who leaves while lying where they fell is remembered where they would have woken.</summary>
    private static Remembered Remember(Traveller t) => Remember(t, t.Journey.Fallen > 0 ? (t.Journey.WakesAt.Id, t.Journey.WakesAt.X + 0.5, t.Journey.WakesAt.Row) : (t.Journey.Here, t.Journey.Body.X, t.Journey.Body.Feet));

    private static Remembered Remember(Traveller t, (DimensionId Id, double X, double Feet) at) => new(t.Key, t.Name, at.Id, at.X, at.Feet,
        t.Journey.Fallen > 0 ? t.Journey.Character.FullHealth : t.Journey.Health, t.Journey.Pack.List, t.Quests.Finished, [.. t.Quests.Taken], t.Journey.Character.State, t.Belt, t.Journey.Deck.Taken);
}
