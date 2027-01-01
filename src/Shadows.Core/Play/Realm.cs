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
    /// <summary>You fell. Who: the person who did it. A: or the kind of beast, counted from 1, and with <see cref="Notice.Corrupted"/> added if the corruption had got into it. B: or the kind of trap. With none of those, it was the darkness.</summary>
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
    /// <summary>Land with so little left of it is nobody's to claim.</summary>
    Unclaimable,
    /// <summary>You are somewhere so corrupted that it does you harm.</summary>
    Blighted,
    /// <summary>A piece of where you are has been corrupted. A: which <see cref="Dial"/> is for it.</summary>
    Blackened,
    /// <summary>The corruption has a quarter more of everything than it had. A: how many quarters, or 0 if it has only just come back.</summary>
    Spreading,
    /// <summary>The town has lost a piece of itself. A: which <see cref="Dial"/> is for it. B: how many it has left.</summary>
    TownLosing,
    /// <summary>You have a card of your home, since you set your stone down there.</summary>
    HomeCard,
    /// <summary>You did a deal with a vendor. A: the item you have from it. B: how many.</summary>
    Traded,
    /// <summary>A cryptographer sealed a copy of a card of yours.</summary>
    Sealed,
    /// <summary>You put a card that somebody had sealed in your deck. Who: whose it was.</summary>
    Unsealed,
    /// <summary>This is a ruin, or too near one, and nobody can claim it.</summary>
    Ruined,
    /// <summary>Bandits have this land, or some too near it.</summary>
    Lawless,
    /// <summary>There are bandits near enough to where you have set your stone down that they will come raiding. A: 1 if there were none when you did, but the corruption has got to some who come from further off.</summary>
    BanditsNear,
    /// <summary>Bandits are coming for your stronghold. A: which way they come from, less than 0 for west. B: 1 if the corruption has got to them.</summary>
    RaidComing,
    /// <summary>One of them has been at a chest of yours, and is making off with what was in it.</summary>
    Plundered,
    /// <summary>There are none of them left. A: 0 if that is because they are all dead, 1 if some got away with things of yours, 2 if they have had enough.</summary>
    RaidOver,
    /// <summary>You helped bring down the chief of a hold, and it has fallen.</summary>
    HoldFallen,
    /// <summary>You helped bring down the last of the dead in a ruin.</summary>
    RuinQuiet,
    /// <summary>The corruption has the town, and has killed everyone. It is drawing back to where it came from, to begin again. A: how many times it has had it now.</summary>
    TownTaken,
    /// <summary>The heart of the darkness is beaten, and the corruption is drawing back. Who: everyone who had a hand in it. A: how many times it has been beaten now.</summary>
    HeartBeaten,
    /// <summary>The corruption has got to where your claim stone stands, and what is built there will be the worse for it.</summary>
    HomeOvertaken,
    /// <summary>There are things on your land that the corruption has had. A: how many. B: how far gone the worst of them is, in the steps of a <see cref="Mend"/>.</summary>
    HomeWorn,
    /// <summary>Something on your land is as it was built. Who: whoever saw to it, or nobody if it was you.</summary>
    Mended,
    /// <summary>You haven't what it takes to mend something, on you or in the chests on your land. A: how much more wood it needs. B: how much more stone.</summary>
    MendLacks,
    /// <summary>You have asked for a building of yours to be appraised. Go to it, and the assessor will come.</summary>
    InsuranceAsked,
    /// <summary>An assessor has come to look over what you would have insured.</summary>
    AppraisalStarted,
    /// <summary>An assessor is done, and the insurance salesman is here with a price. A: paper money.</summary>
    InsuranceQuoted,
    /// <summary>You haven't what it takes to pay the insurance salesman. A: how much more paper money.</summary>
    InsuranceLacks,
    /// <summary>Nothing was insured. A: 1 if what was to be insured was gone, or 0 if the salesman left before being paid.</summary>
    InsuranceLapsed,
    /// <summary>Your building is insured, and the insurance card is in your pack.</summary>
    Insured,
    /// <summary>An insured building is back as it was built. Who: whoever saw to it, or nobody if it was you.</summary>
    Rebuilt,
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
public sealed record Notice(NoticeKind Kind, string Who = "", int A = 0, int B = 0)
{
    /// <summary>What is added to a kind of beast when the corruption has got into it.</summary>
    public const int Corrupted = 128;
}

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
    /// <summary>They know that the corruption has got to their stronghold in this round, and what became of it in the last.</summary>
    internal bool ToldOfHome { get; set; }
    internal bool ToldOfWear { get; set; }
    /// <summary>What they have seen corrupted in the dimension they are in, a bit for each dial.</summary>
    internal (DimensionId Id, int Pieces) Lost { get; set; }
    /// <summary>The vendor they are talking to.</summary>
    internal Vendor? Hailed { get; set; }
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
    /// <summary>The seed of a world that nobody has given one, for looking at things and for tests. A world to play in gets a <see cref="NewSeed"/>.</summary>
    public const ulong Universe = 1;
    public const int LongestName = 16;

    /// <summary>Bundles a world will hold. Past that the oldest are gone, or an old world would fill up with them.</summary>
    internal const int MostBundles = 500;
    /// <summary>And how many of them can be one person's, or somebody could throw stones about until everyone else's things were gone.</summary>
    internal const int MostBundlesEach = 20;
    /// <summary>Ticks between one look at who is in the light of a lamp and the next. Nothing about it changes any faster.</summary>
    private const int Glance = 10;
    /// <summary>Columns either side in which others are worth telling a player about.</summary>
    private const int Earshot = 64;

    private readonly Dictionary<string, Remembered> _known = new(StringComparer.Ordinal);
    private readonly List<Traveller> _here = [];
    private readonly List<Journey> _journeys = [];
    private readonly List<Bundle> _bundles = [];
    private readonly List<DimensionId> _places = [];
    private readonly List<Passenger> _passengers = [];
    private readonly Dictionary<DimensionId, Func<int, int, Tile>> _tileLookups = [];
    private readonly Herd _herd;
    private readonly Darkness _darkness;
    private readonly Machinery _machinery;
    private readonly Engines _engines;
    private readonly Vendors _vendors;
    private readonly Missiles _missiles;
    private readonly Traps _traps;
    private readonly Bandits _bandits;
    private readonly Haunts _haunts;
    private readonly Critters _critters;
    private readonly Decay _decay;
    private readonly Insurers _insurers;
    private int _lastId, _lastBundle, _comings, _glance;

    public Realm(ulong seed = Universe, EditBook? edits = null, ClaimBook? claims = null, int roomy = Lands.Roomy, Random? random = null, Mode mode = Mode.Normal, double played = 0)
    {
        (Seed, Edits, Claims, Played) = (seed, edits ?? new EditBook(), claims ?? new ClaimBook(), played);
        Claims.Mode = mode;
        Lands = new Lands(new Land(seed), Edits, Claims, roomy);
        // Even what is rolled for from one moment to the next comes from the seed.
        random ??= new Random((int)Noise.Hash(seed, (int)played, 0, 77));
        _herd = new Herd(Lands, Claims, random);
        _darkness = new Darkness(Lands, random);
        _vendors = new Vendors(seed, Lands, Edits, Claims);
        _engines = new Engines(Lands, Chests);
        _machinery = new Machinery(Lands, Claims, _engines);
        _missiles = new Missiles(Lands);
        _traps = new Traps(Lands, _missiles);
        var fighters = new Fighters(Lands, Claims, _missiles, random, Chests);
        _bandits = new Bandits(Lands, Claims, _herd, Chests, fighters, Sealed, random, Tell, Leave);
        _haunts = new Haunts(Lands, _herd, fighters, _missiles, random, Tell);
        _critters = new Critters(Lands, Claims, _herd, random);
        _decay = new Decay(Lands, Edits, Claims, Chests, Leave);
        _insurers = new Insurers(Lands, Claims, _vendors, _decay, Policies, Tell, Spill);
        Chests.Hoard = Unearth;
    }

    public ulong Seed { get; }

    /// <summary>
    /// Tells this world from every other, even one with the same seed. What was built there isn't the same, and whoever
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
    /// <summary>The heart of the darkness, or null while there is none.</summary>
    public Heart? Heart => _darkness.Heart;
    /// <summary>How often the darkness has come, and what came of it.</summary>
    public Rounds Rounds { get; internal set; }
    /// <summary>Seconds that anybody has been playing.</summary>
    public double Played { get; private set; }
    /// <summary>What is on every sealed card.</summary>
    public SealedBook Sealed { get; } = new();
    /// <summary>What is on every insurance card, and the plans they bring back.</summary>
    public PolicyBook Policies { get; } = new();
    /// <summary>Everyone with things to trade, wherever they are.</summary>
    public IReadOnlyList<Vendor> Vendors => _vendors.Here;
    internal Vendors Wanderers => _vendors;
    internal Insurers Insurers => _insurers;
    internal DarknessState DarknessKept { get => _darkness.State; set => _darkness.State = value; }
    /// <summary>Goes up whenever anyone's <see cref="Company"/> may have changed.</summary>
    public int CompanyChanges => _comings + Claims.Teams.Changes;
    internal IReadOnlyList<Bundle> Bundles => _bundles;
    internal Bandits Outlaws => _bandits;

    /// <summary>Raised with something to tell one player.</summary>
    public event Action<Traveller, Notice>? Told;

    /// <summary>Where someone new arrives: the town square, unless the realm says otherwise.</summary>
    public (DimensionId Id, int X)? Arrivals { get; init; }

    /// <summary>The row to arrive at, when that is not the ground: for scenes under the bottom fold.</summary>
    public int? ArrivalRow { get; init; }

    /// <summary>A claim stone that stands where people arrive and is nobody's yet. Whoever comes first has it, and begins beside it.</summary>
    public Spot? Homestead { get; init; }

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

    /// <summary>How many times the darkness has had the town, and everything that was built, before anybody came. It has only just begun again.</summary>
    public int Lost
    {
        init
        {
            for (var n = 0; n < value; n++)
            {
                Lands.Blight.State = new(Blight.Most, Blight.Most);
                EndRound(Outcome.Taken);
            }
            if (value > 0) Lands.Blight.State = new(0, 0, IsWaste: true);
        }
    }

    /// <summary>A seed for a new world. All that is left to chance in one follows from it: its land and its town, what the corruption takes first, and who comes by.</summary>
    /// <remarks>Ten digits at most, so that one person can read it out to another.</remarks>
    public static ulong NewSeed() => (ulong)Random.Shared.NextInt64(1, 10_000_000_000);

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
            journey = new Journey(clean, Lands, Claims, id, x, Chests, ArrivalRow);
            if (Homestead is { } stone && Claims.At(id, stone.X) is null && Claims.Place(clean, id, stone.X, stone.Row) == ClaimOutcome.Granted) journey.GoHome();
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
                if (journey.TryKeepHome()) Told?.Invoke(t, new(NoticeKind.HomeCard));
                if (_bandits.AreNear(land.Dimension)) Told?.Invoke(t, new(NoticeKind.BanditsNear));
                break;
            case ClaimOutcome.Apart: Told?.Invoke(t, new(NoticeKind.SetBeside)); break;
            case ClaimOutcome.Widest: Told?.Invoke(t, new(NoticeKind.Widest)); break;
            case ClaimOutcome.StoneInUse: Told?.Invoke(t, new(NoticeKind.StoneInUse)); break;
            case ClaimOutcome.TooClose: Told?.Invoke(t, new(NoticeKind.TooClose)); break;
            case ClaimOutcome.InShadow: Told?.Invoke(t, new(NoticeKind.InShadow)); break;
            case ClaimOutcome.Blighted: Told?.Invoke(t, new(NoticeKind.Unclaimable)); break;
            case ClaimOutcome.Ruined: Told?.Invoke(t, new(NoticeKind.Ruined)); break;
            case ClaimOutcome.Lawless: Told?.Invoke(t, new(NoticeKind.Lawless)); break;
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
        if (_here.Count > 0)
        {
            Played += dt;
            _vendors.Step(dt);
            _insurers.Step(_here, dt);
        }
        foreach (var t in _here) if (t.Hailed is { } vendor && VendorBy(t, vendor.Visit) != vendor) t.Hailed = null;
        var standing = _here.Where(t => t.Journey.Fallen <= 0).ToArray();
        Rouse(standing);
        _bandits.Step(_journeys, dt);
        _haunts.Step(_journeys, dt);
        _critters.Step(_journeys, dt);
        _herd.Step(_journeys, dt);
        _traps.Step(_journeys, dt);
        _missiles.Step(_journeys, dt);
        foreach (var t in standing) _decay.Visit(t.Journey.Here, t.Journey.Body.X, t.Journey.Body.Feet);
        Spread(standing, dt);
        foreach (var t in standing)
            if (t.Journey.Fallen > 0) Fall(t);
        _machinery.Signal(_journeys, _herd.All);
        if (_machinery.IsRunning)
        {
            _passengers.Clear();
            foreach (var journey in _journeys) _passengers.Add(journey.AsPassenger);
            foreach (var beast in _herd.All)
                if (!beast.Nature.IsGhostly) _passengers.Add(new Passenger(beast.Body, beast.Dimension, TileAtOf(beast.Dimension)));
            _machinery.Step(_passengers, dt);
            _passengers.Clear();
        }
        _places.Clear();
        foreach (var journey in _journeys) _places.Add(journey.Here);
        _engines.Step(_places, dt);
    }

    /// <summary>One lookup for a dimension, kept so that running machines don't make a new one for every beast every tick.</summary>
    private Func<int, int, Tile> TileAtOf(DimensionId id)
    {
        if (!_tileLookups.TryGetValue(id, out var at)) _tileLookups[id] = at = (x, row) => Lands.At(id, x)[row];
        return at;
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

    /// <summary>Someone turns to a vendor who is beside them, by which visit it is, or to nobody.</summary>
    public void Hail(Traveller t, int? visit) => t.Hailed = visit is { } v ? VendorBy(t, v) : null;

    /// <summary>Does a deal with whoever they are talking to, if both have what it takes.</summary>
    public void Barter(Traveller t, int which)
    {
        if (t.Hailed is not { } vendor || VendorBy(t, vendor.Visit) != vendor || which < 0 || which >= vendor.Deals.Count || vendor.Left[which] <= 0) return;
        var deal = vendor.Deals[which];
        if (!t.Journey.Pack.TryTake(deal.Takes, deal.Price)) return;
        vendor.Sell(which);
        t.Journey.Gain(deal.Gives, deal.Count);
        Told?.Invoke(t, new(NoticeKind.Traded, A: deal.Gives.Code, B: deal.Count));
        Spill(t);
    }

    /// <summary>
    /// Has a cryptographer make a copy of one of someone's cards that anybody can use. They keep the card it was made from.
    /// There is no need of one of the town, since everybody has that.
    /// </summary>
    public void Seal(Traveller t, int which)
    {
        if (t.Hailed is not { Kind: VendorKind.Cryptographer } vendor || VendorBy(t, vendor.Visit) != vendor || which <= 0 || t.Journey.Deck[which] is not { } card) return;
        if (t.Journey.Pack[vendor.Fee.What] < vendor.Fee.Count || Sealed.Make(new(card, t.Name)) is not { } made) return;
        t.Journey.Pack.TryTake(vendor.Fee.What, vendor.Fee.Count);
        t.Journey.Gain(made);
        Told?.Invoke(t, new(NoticeKind.Sealed));
        Spill(t);
    }

    /// <summary>Puts a sealed card that someone carries in their own deck. That is all the use there is in it.</summary>
    public void Unseal(Traveller t, Item item)
    {
        if (Sealed[item] is not { } on || t.Journey.Pack[item] == 0) return;
        if (!t.Journey.Deck.TryAdd(on.Card))
        {
            Told?.Invoke(t, new(NoticeKind.DeckFull));
            return;
        }
        t.Journey.Pack.TryTake(item, 1);
        Sealed.Spend(item);
        Told?.Invoke(t, new(NoticeKind.Unsealed, on.Maker));
    }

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

    /// <summary>
    /// Mends something on the land of somebody who is at their claim stone, if they have what it takes. That comes out of
    /// their pack first, and then out of the chests on that land.
    /// </summary>
    public void Mend(Traveller t, Spot at)
    {
        if (t.Journey.AtStone is not { } land || Play.Mend.On(land, Lands, Policies, t.Name, t.Journey.Pack).FirstOrDefault(m => m.At == at) is not { } mend) return;
        if (mend.IsInsured)
        {
            if (Policies[mend.Card] is not { } policy || _decay.Rebuild(land.Dimension, policy.Shape) is not { } rebuilt) return;
            t.Journey.Pack.TryTake(mend.Card);
            Policies.Spend(mend.Card);
            foreach (var (item, count) in rebuilt) t.Journey.Gain(item, count);
            foreach (var o in Team(t.Name)) Told?.Invoke(o, new(NoticeKind.Rebuilt, o == t ? "" : t.Name));
            Spill(t);
            return;
        }
        Chest[] stores = [.. Chests.Filled.Where(c => c.Kind == StoreKind.Chest && c.Dimension == land.Dimension && land.Covers(c.X))];
        int Lacks(Item item) => mend.Needs.Where(n => n.Item == item).Sum(n => Math.Max(0, n.Count - t.Journey.Pack[item] - stores.Sum(s => s.Holds.GetValueOrDefault(item))));
        if ((Lacks(Tile.Wood), Lacks(Tile.Stone)) is var (wood, stone) && wood + stone > 0)
        {
            Told?.Invoke(t, new(NoticeKind.MendLacks, A: wood, B: stone));
            return;
        }
        if (_decay.PutRight(land, mend) is not { } over) return;
        foreach (var (item, count) in mend.Needs)
        {
            var left = count - Math.Min(count, t.Journey.Pack[item]);
            if (left < count) t.Journey.Pack.TryTake(item, count - left);
            foreach (var store in stores)
                if (Math.Min(left, store.Holds.GetValueOrDefault(item)) is > 0 and var taken && store.TryTake(item, taken)) left -= taken;
        }
        foreach (var (item, count) in over) t.Journey.Gain(item, count);
        foreach (var o in Team(t.Name)) Told?.Invoke(o, new(NoticeKind.Mended, o == t ? "" : t.Name));
        Spill(t);
    }

    public void PutIn(Traveller t, Item item, int count) => t.Journey.PutIn(item, count);

    public void TakeOut(Traveller t, Item item, int count) => t.Journey.TakeOut(item, count);

    /// <summary>Sees someone off land they aren't wanted on, or are shut in on. Where walls can be dug through there is no need of it.</summary>
    public void ShowOut(Traveller t)
    {
        if (Mode == Mode.Normal) t.Journey.TryLeaveLand();
    }

    /// <summary>Somebody pays the insurance salesman for what was appraised.</summary>
    public void Insure(Traveller t) => _insurers.Pay(t);

    /// <summary>Talking to a villager hands in whatever has been done for them, or asks the insurance agent to come and appraise a building.</summary>
    public void Talk(Traveller t, Trade trade)
    {
        if (!IsBeside(t, trade)) return;
        if (trade == Trade.Insurance)
        {
            _insurers.Request(t);
            return;
        }
        while (t.Quests.HandIn(trade, t.Journey.Pack) is { } done)
        {
            Claims.Grow(t.Name, done.Land);
            t.Journey.Gain(Tile.Lamp, done.Lamps);
            Told?.Invoke(t, new(NoticeKind.QuestDone, A: done.Land, B: done.Lamps));
            Learn(t, done.Experience);
        }
        Spill(t);
    }

    /// <summary>Takes a quest on.</summary>
    public void Take(Traveller t, Trade trade, int which)
    {
        if (!IsBeside(t, trade)) return;
        var offers = t.Quests.Offers(Seed, t.Name, trade);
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
                    Health = (float)Math.Clamp(beast.Health / beast.FullHealth, 0, 1), Swing = (float)beast.Swing, Grounded = beast.Body.Grounded, IsCorrupted = beast.IsCorrupted, Rides = Machinery.UnderfootOf(Lands, beast.Dimension, beast.Body),
                };
        foreach (var vendor in _vendors.Here)
            if (IsNear(t, vendor.Dimension, vendor.At.X))
                yield return new Sighting(vendor.Visit, null, vendor.Name, vendor.Dimension, vendor.At.X + 0.5, vendor.At.Row + 1, vendor.Visit % 2 == 0 ? 1 : -1) { Vendor = vendor.Kind, Looks = Looks.Of(vendor.Name) };
        foreach (var bundle in _bundles)
            if (IsNear(t, bundle.Dimension, bundle.X))
                yield return new Sighting(bundle.Id, null, bundle.Whose, bundle.Dimension, bundle.X, bundle.Feet, 1) { IsBundle = true };
    }

    /// <summary>The heart of the darkness, if it is near enough for a player to see.</summary>
    internal Heart? HeartNear(Traveller t) => Heart is { } heart && IsNear(t, DimensionId.Bottom, heart.X) ? heart : null;

    /// <summary>Everything in the air that is near enough for a player to see.</summary>
    internal IEnumerable<Flight> FlightsAround(Traveller t) => _missiles.All.Where(f => IsNear(t, f.Dimension, f.X));

    /// <summary>Every trap near a player that is at anything.</summary>
    internal IEnumerable<Snare> SnaresAround(Traveller t) => _traps.All.Where(s => IsNear(t, s.Dimension, s.At.X));

    private static bool IsNear(Traveller t, DimensionId id, double x) => id.ClicksTo(t.Journey.Here) <= Sight.Reach && Math.Abs(Land.Between(t.Journey.Body.X, x)) <= Earshot;

    /// <summary>Everything that can move and is near enough for a player to see.</summary>
    internal IEnumerable<Machine> MachinesAround(Traveller t) =>
        Lands.Machines.All.Where(m => IsNear(t, m.Dimension, m.Motion.At.X));

    /// <summary>Has a vendor come to an empty room in a dimension, if there is one there. For setting a scene; they find their own way otherwise.</summary>
    public Vendor? Invite(VendorKind kind, DimensionId id) => _vendors.Invite(kind, id);

    /// <summary>Puts a beast in the world. For setting a scene; beasts find their own way in otherwise.</summary>
    public Beast Loose(BeastKind kind, DimensionId id, double x, double feet) =>
        kind.IsBandit() ? _bandits.Loose(kind, id, x, feet) : kind.IsUndead() ? _haunts.Loose(kind, id, x, feet) : kind.IsSmall() ? _critters.Loose(kind, id, x, feet) : _herd.Add(kind, id, x, feet);

    /// <summary>Has bandits come for a player's stronghold now, if there are any near enough to it. They find their own time otherwise.</summary>
    public bool Raid(string player) => Claims.StrongholdOf(player) is { } land && _bandits.Send(land, _journeys);

    /// <summary>Has them come once that player has been at home for so many seconds.</summary>
    public void ExpectRaid(string player, double seconds) => _bandits.Expect(player, seconds);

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

    /// <summary>A vendor who is near enough for someone to talk to.</summary>
    private Vendor? VendorBy(Traveller t, int visit) =>
        t.Journey.Fallen <= 0 && _vendors.Here.FirstOrDefault(v => v.Visit == visit) is { } vendor && vendor.Dimension == t.Journey.Here
            && Math.Abs(Land.Between(vendor.At.X + 0.5, t.Journey.Body.X)) <= Play.Vendors.EarShot && Math.Abs(vendor.At.Row + 1 - t.Journey.Body.Feet) <= Play.Vendors.EarShot ? vendor : null;

    private void Fall(Traveller t)
    {
        var journey = t.Journey;
        Told?.Invoke(t, new(NoticeKind.Fell, journey.Foe.Name, journey.Foe.Kind is { } kind ? (int)kind + 1 + (journey.Foe.IsCorrupted ? Notice.Corrupted : 0) : 0, (int)journey.Foe.Trap));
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
            Wound(beast, weapon.Harm, t.Name, Land.Between(body.X, beast.Body.X) < 0 ? -1 : 1);
        }
        if (here == DimensionId.Bottom && Heart is not null && Hits(_darkness.Body) && HurtHeart(weapon.Harm, t.Name)) return;
        foreach (var other in _here)
        {
            if (other == t || Claims.Teams.AreTogether(t.Name, other.Name) || !_herd.IsFair(other.Journey, here) || IsPeaceful(t.Journey) || IsPeaceful(other.Journey) || !Hits(other.Journey.Body)) continue;
            var way = Land.Between(body.X, other.Journey.Body.X) < 0 ? -1 : 1;
            if (!other.Journey.Hurt(weapon.Harm, way, new Foe(t.Name)) || other.Journey.Fallen <= 0) continue;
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

    /// <summary>Somebody has struck a beast, and whoever did has a share in it if that was the end of it.</summary>
    internal void Wound(Beast beast, double by, string who, int way = 1)
    {
        beast.Health -= by;
        beast.HurtBy.Add(who);
        beast.Flinch(way);
        if (beast.Health <= 0) Share(beast);
    }

    /// <summary>Somebody has struck the heart of the darkness. Returns whether that was all it could take.</summary>
    internal bool HurtHeart(double by, string who)
    {
        if (!_darkness.Hurt(by, who)) return false;
        EndRound(Outcome.Beaten, string.Join(", ", _here.Where(t => _darkness.HurtBy.Contains(t.Name)).Select(t => t.Name)));
        return true;
    }

    /// <summary>One tick of the corruption, and of whoever is on land that it has.</summary>
    private void Spread(Traveller[] standing, double dt)
    {
        var (before, had, blight) = (Lands.Blight.Reach, Lands.Blight.OfTown, Lands.Blight);
        _darkness.Step(_journeys, dt);
        if (blight.HasTown && !blight.IsEbbing) EndRound(Outcome.Taken);
        else if (blight.OfTown > had && blight.Last is { } piece) Tell(new(NoticeKind.TownLosing, A: (int)piece, B: DimensionId.Dials - blight.OfTown));
        else if (Quarters(blight.Reach) > Quarters(before)) Tell(new(NoticeKind.Spreading, A: Quarters(blight.Reach)));

        var isGlancing = ++_glance % Glance == 0;
        foreach (var t in standing)
        {
            var (journey, at) = (t.Journey, t.Journey.Body.Column);
            var pieces = blight.PiecesAt(journey.Here, at);
            if (blight.IsEbbing)
            {
                t.Lost = (journey.Here, pieces);
                continue;
            }
            if (isGlancing) TellOfHome(t);
            var isCommon = Claims.At(journey.Here, at) is { IsCommon: true };
            // Whoever sees it happen is told what it was. Whoever comes to where it has happened already can see for themselves.
            var seen = t.Lost.Id == journey.Here ? t.Lost.Pieces : pieces;
            if ((pieces & ~seen) is var lost and not 0 && !isCommon) Told?.Invoke(t, new(NoticeKind.Blackened, A: System.Numerics.BitOperations.TrailingZeroCount(lost)));
            t.Lost = (journey.Here, seen | pieces);
            // Nobody comes to any harm of it in the town, even once most of that is gone, or whoever has only just come would have nowhere to be.
            // And in a normal world a claim stone looks after whoever is on its land, though it can do nothing for the land itself.
            if (isCommon || IsPeaceful(journey) || blight.HarmAt(journey.Here, at) is var harm && harm <= 0) continue;
            if (!t.ToldOfBlight)
            {
                t.ToldOfBlight = true;
                Told?.Invoke(t, new(NoticeKind.Blighted));
            }
            if (isGlancing) t.IsInLight = journey.IsInLight();
            if (!t.IsInLight) journey.Wither(Darkness.Wither * harm * dt);
        }

        static int Quarters(double reach) => (int)Math.Floor(4 * reach / Blight.Most);
    }

    /// <summary>
    /// The darkness has the town, or its heart is beaten. Every building nobody came to is a step further gone, and it
    /// draws back to where it came from. If it was the town that fell, everyone falls with it, and the land is laid waste.
    /// </summary>
    private void EndRound(Outcome how, string by = "")
    {
        Rounds = Rounds.With(how, by);
        _bandits.Clear();
        _herd.Scatter();
        _traps.Clear();
        _missiles.Clear();
        _decay.Wear();
        _darkness.TurnBack(laysWaste: how == Outcome.Taken);
        foreach (var t in _here) (t.ToldOfHome, t.ToldOfWear) = (false, false);
        Tell(how == Outcome.Taken ? new(NoticeKind.TownTaken, A: Rounds.Taken) : new(NoticeKind.HeartBeaten, by, Rounds.Beaten));
        if (how == Outcome.Taken) foreach (var t in _here) t.Journey.Perish();
    }

    /// <summary>Tells somebody what has become of their stronghold, once in every round and whenever they come back to the world.</summary>
    private void TellOfHome(Traveller t)
    {
        if (t.ToldOfHome && t.ToldOfWear || Claims.HomeOf(t.Name) is not { } home) return;
        if (!t.ToldOfWear)
        {
            t.ToldOfWear = true;
            if (Play.Mend.On(Claims.StrongholdOf(home.Holder)!, Lands) is { Count: > 0 } worn) Told?.Invoke(t, new(NoticeKind.HomeWorn, A: worn.Count, B: worn[0].Step));
        }
        if (t.ToldOfHome || Lands.Blight.HarmAt(home.Dimension, home.X) <= 0) return;
        t.ToldOfHome = true;
        Told?.Invoke(t, new(NoticeKind.HomeOvertaken));
    }

    private void Tell(Notice notice)
    {
        foreach (var t in _here.ToArray()) Told?.Invoke(t, notice);
    }

    /// <summary>Tells one player something, if they are here.</summary>
    private void Tell(string player, Notice notice)
    {
        if (_here.Find(t => t.Name == player) is { } t) Told?.Invoke(t, notice);
    }

    /// <summary>Has any mine that somebody comes near made ready for them.</summary>
    private void Rouse(Traveller[] standing)
    {
        foreach (var t in standing)
            foreach (var site in Lands.Sites.In(t.Journey.Here))
                if (site.Kind == SiteKind.Mine && site.IsNear(t.Journey.Body.Column, MineWorks.Near) && Lands.Sites.Start(site.Key)) MineWorks.Start(Lands, Chests, site);
    }

    /// <summary>What there is in a chest that has been there all along, the first time that anybody looks. Null if there is none there, or somebody has.</summary>
    private IReadOnlyList<(Item Item, int Count)>? Unearth(DimensionId id, Spot at) =>
        Lands.Sites.Unfound(id, at) is { } worth && Lands.Sites.At(id, at.X) is { } site && Lands.Sites.Find(id, at) ? Hoards.In(Lands, site, at, worth, card => Sealed.Make(new(card, Hoards.LongGone))) : null;

    private void Share(Beast beast)
    {
        if (beast.Kind.IsBandit()) _bandits.Fell(beast);
        else if (beast.Kind.IsUndead()) _haunts.Fell(beast);
        foreach (var hunter in _here.Where(t => beast.HurtBy.Contains(t.Name) && t.Journey.Fallen <= 0))
        {
            if (beast.Nature.Leaves.Count > 0)
            {
                foreach (var (good, count) in beast.Nature.Leaves)
                    if (count > 0)
                    {
                        hunter.Journey.Gain(good, count);
                        Told?.Invoke(hunter, new(NoticeKind.Spoils, A: ((Item)good).Code, B: count));
                    }
                Spill(hunter);
            }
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
