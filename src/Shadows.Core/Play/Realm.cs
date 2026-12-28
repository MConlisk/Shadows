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
    /// <summary>You fell. Who: the person who did it. A: or the kind of beast, counted from 1.</summary>
    Fell,
    /// <summary>You brought someone down. Who: them.</summary>
    Felled,
    /// <summary>A hunt moved on by one. A: how many in all. B: out of how many.</summary>
    Counted,
}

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
    internal bool ToldOfEchoes { get; set; }
}

/// <summary>What is kept of a player between visits.</summary>
internal sealed record Remembered(string Key, string Name, DimensionId Here, double X, double Feet, double Health, IReadOnlyList<(Tile Tile, int Count)> Pack, int Finished, IReadOnlyList<(Quest Quest, int Slain)> Quests);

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

    /// <summary>The key of the one player in a save from before realms had many. The realm's owner is who that was.</summary>
    internal const string Unkeyed = "";

    private const double BladeHarm = 10, BladeOnPeople = 12, BladeWidth = 1.9;
    /// <summary>Columns either side in which others are worth telling a player about.</summary>
    private const int Earshot = 64;

    private readonly Dictionary<string, Remembered> _known = new(StringComparer.Ordinal);
    private readonly List<Traveller> _here = [];
    private readonly List<Journey> _journeys = [];
    private readonly Herd _herd;
    private int _lastId;

    public Realm(ulong seed = Universe, EditBook? edits = null, ClaimBook? claims = null, int roomy = Lands.Roomy, Random? random = null)
    {
        (Seed, Edits, Claims) = (seed, edits ?? new EditBook(), claims ?? new ClaimBook());
        Lands = new Lands(new Land(seed), Edits, Claims, roomy);
        _herd = new Herd(Lands, Claims, random ?? new Random());
    }

    public ulong Seed { get; }
    public EditBook Edits { get; }
    public ClaimBook Claims { get; }
    public Lands Lands { get; }
    public Town Town => Lands.Town;
    public IReadOnlyList<Traveller> Here => _here;
    public IReadOnlyList<Beast> Beasts => _herd.All;

    /// <summary>Raised with something to tell one player.</summary>
    public event Action<Traveller, Notice>? Told;

    /// <summary>Where someone new arrives: the town square, unless the realm says otherwise.</summary>
    public (DimensionId Id, int X)? Arrivals { get; init; }

    /// <summary>What someone new arrives with.</summary>
    public IReadOnlyList<(Tile Tile, int Count)> Gifts { get; init; } = [];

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
    /// <param name="owner">They are playing on the host itself.</param>
    public Entry Join(string key, string name, bool owner, out Traveller? traveller)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        traveller = null;
        if (CleanName(name) is not { } clean) return Entry.BadName;
        if (_here.Exists(t => t.Key == key)) return Entry.AlreadyHere;
        if (owner && !_known.ContainsKey(key) && _known.Remove(Unkeyed, out var before)) _known[key] = before with { Key = key };
        bool Clashes(string other) => other.Equals(clean, StringComparison.OrdinalIgnoreCase);
        if (_known.Values.Any(o => o.Key != key && Clashes(o.Name))) return Entry.NameTaken;
        // Land can be held by someone never met here, and taking their name would take it from them.
        var known = _known.TryGetValue(key, out var r);
        if (Claims.All.Any(c => c.Holder != r?.Name && Clashes(c.Holder))) return Entry.NameTaken;

        Journey journey;
        var quests = new QuestLog();
        if (known && r is not null)
        {
            if (r.Name != clean) Claims.Rename(r.Name, clean);
            var pack = new Pack();
            pack.Replace(r.Pack);
            journey = new Journey(clean, Lands, Claims, r.Here, r.X, r.Feet, pack, r.Health);
            quests.Restore(r.Finished, r.Quests);
        }
        else
        {
            var (id, x) = Arrivals ?? (Town.Dimension, Town.Middle);
            journey = new Journey(clean, Lands, Claims, id, x);
            foreach (var (tile, count) in Gifts) journey.Pack.Add(tile, count);
        }
        traveller = new Traveller(++_lastId, key, journey, quests);
        _known[key] = Remember(traveller);
        _here.Add(traveller);
        _journeys.Add(journey);
        return Entry.Welcome;
    }

    public void Leave(Traveller traveller)
    {
        if (!_here.Remove(traveller)) return;
        _journeys.Remove(traveller.Journey);
        // Someone who only looked in leaves nothing behind, not even their name taken.
        if (HasDoneNothing(traveller)) _known.Remove(traveller.Key);
        else _known[traveller.Key] = Remember(traveller);
    }

    private bool HasDoneNothing(Traveller t)
    {
        var (id, x) = Arrivals ?? (Town.Dimension, Town.Middle);
        return t.Journey.Here == id && Math.Abs(Land.Between(x, t.Journey.Body.X)) < 100 && t.Quests is { Finished: 0, Taken.Count: 0 }
            && Claims.Of(t.Name) is null && Gifts.Count == 0 && t.Journey.Pack.Counts.All(c => c.Value == 0);
    }

    /// <summary>One tick of one player doing what they want.</summary>
    public void Act(Traveller t, Intent want)
    {
        var journey = t.Journey;
        journey.Step(want, Journey.Tick);
        switch (journey.Claimed)
        {
            case ClaimOutcome.Granted when Claims.Of(t.Name) is { } land: Told?.Invoke(t, new(NoticeKind.Claimed, A: land.West + land.East + 1)); break;
            case ClaimOutcome.StoneInUse: Told?.Invoke(t, new(NoticeKind.StoneInUse)); break;
            case ClaimOutcome.TooClose: Told?.Invoke(t, new(NoticeKind.TooClose)); break;
            case ClaimOutcome.InShadow: Told?.Invoke(t, new(NoticeKind.InShadow)); break;
        }
        if (journey.Unclaimed is { } holder && _here.Find(o => o.Name == holder) is { } owner)
            Told?.Invoke(owner, new(NoticeKind.StoneBack, owner == t ? "" : t.Name));
        if (journey.DugEcho && !t.ToldOfEchoes)
        {
            t.ToldOfEchoes = true;
            Told?.Invoke(t, new(NoticeKind.Echo));
        }
        if (journey.Swung is { } at) Strike(t, at);
    }

    /// <summary>One tick of everything that isn't a player.</summary>
    public void Step(double dt = Journey.Tick)
    {
        var standing = _here.Where(t => t.Journey.Fallen <= 0).ToArray();
        _herd.Step(_journeys, dt);
        foreach (var t in standing)
            if (t.Journey is { Fallen: > 0, Foe.Kind: { } kind }) Told?.Invoke(t, new(NoticeKind.Fell, A: (int)kind + 1));
    }

    /// <summary>Talking to a villager hands in whatever has been done for them.</summary>
    public void Talk(Traveller t, Trade trade)
    {
        if (!IsBeside(t, trade)) return;
        while (t.Quests.HandIn(trade, t.Journey.Pack) is { } done)
        {
            Claims.Grow(t.Name, done.Land);
            Told?.Invoke(t, new(NoticeKind.QuestDone, A: done.Land, B: done.Lamps));
        }
    }

    public void Take(Traveller t, Trade trade, int which)
    {
        if (!IsBeside(t, trade)) return;
        var offers = t.Quests.Offers(t.Name, trade);
        if (which < 0 || which >= offers.Count) return;
        if (t.Quests.TryTake(offers[which])) Told?.Invoke(t, new(NoticeKind.QuestTaken));
        else if (t.Quests.Taken.Count >= QuestLog.Most) Told?.Invoke(t, new(NoticeKind.LogFull));
    }

    public void GiveUp(Traveller t, int which) => t.Quests.TryGiveUp(which);

    /// <summary>Everyone and everything else a player might be able to see.</summary>
    public IEnumerable<Sighting> Around(Traveller t)
    {
        var (here, x) = (t.Journey.Here, t.Journey.Body.X);
        bool Near(DimensionId id, Body body) => id.ClicksTo(here) <= Sight.Reach && Math.Abs(Land.Between(x, body.X)) <= Earshot;
        foreach (var other in _here)
            if (other != t && Near(other.Journey.Here, other.Journey.Body))
                yield return new Sighting(other.Id, null, other.Name, other.Journey.Here, other.Journey.Body.X, other.Journey.Body.Feet, other.Journey.Body.Facing)
                {
                    Health = (float)(other.Journey.Health / Journey.FullHealth), Swing = (float)other.Journey.Swing, Grounded = other.Journey.Body.Grounded,
                };
        foreach (var beast in _herd.All)
            if (Near(beast.Dimension, beast.Body))
                yield return new Sighting(beast.Id, beast.Kind, "", beast.Dimension, beast.Body.X, beast.Body.Feet, beast.Body.Facing)
                {
                    Health = (float)Math.Clamp(beast.Health / beast.FullHealth, 0, 1), Grounded = beast.Body.Grounded,
                };
    }

    /// <summary>Puts a beast in the world. For setting a scene; beasts find their own way in otherwise.</summary>
    public Beast Loose(BeastKind kind, DimensionId id, double x, double feet) => _herd.Add(kind, id, x, feet);

    internal IEnumerable<Remembered> Everybody()
    {
        foreach (var t in _here) _known[t.Key] = Remember(t);
        return _known.Values;
    }

    internal bool Recall(Remembered r) =>
        CleanName(r.Name) == r.Name && !_known.Values.Any(o => o.Name.Equals(r.Name, StringComparison.OrdinalIgnoreCase)) && new QuestLog().Restore(r.Finished, r.Quests) && _known.TryAdd(r.Key, r);

    private bool IsBeside(Traveller t, Trade trade) => t.Journey.Fallen <= 0 && Town.Beside(t.Journey.Here, t.Journey.Body.X, t.Journey.Body.Feet)?.Trade == trade;

    /// <summary>A blade hits whatever is in front of it, in this dimension, with no wall between.</summary>
    private void Strike(Traveller t, Spot at)
    {
        var (body, here) = (t.Journey.Body, t.Journey.Here);
        if (Town.Covers(here, body.Column)) return;
        var (dx, dy) = (at.X + 0.5 - body.X, at.Row + 0.5 - body.Waist);
        var far = Math.Max(0.01, Math.Sqrt(dx * dx + dy * dy));
        var reach = Math.Min(far, Journey.BladeReach - BladeWidth);
        var (tipX, tipY) = (body.X + dx / far * reach, body.Waist + dy / far * reach);

        foreach (var beast in _herd.All)
        {
            if (beast.Dimension != here || beast.Health <= 0 || !Hits(beast.Body)) continue;
            var way = Land.Between(body.X, beast.Body.X) < 0 ? -1 : 1;
            beast.Health -= BladeHarm;
            beast.HurtBy.Add(t.Name);
            beast.Stunned = 0.28;
            beast.Body.Knock(way * 12, beast.Nature.Flies ? 0 : -9);
            if (beast.Health <= 0) Share(beast);
        }
        foreach (var other in _here)
        {
            if (other == t || !_herd.IsFair(other.Journey, here) || !Hits(other.Journey.Body)) continue;
            var way = Land.Between(body.X, other.Journey.Body.X) < 0 ? -1 : 1;
            if (!other.Journey.Hurt(BladeOnPeople, way, t.Name, null) || other.Journey.Fallen <= 0) continue;
            Told?.Invoke(other, new(NoticeKind.Fell, t.Name));
            Told?.Invoke(t, new(NoticeKind.Felled, other.Name));
        }

        bool Hits(Body target)
        {
            var offX = Math.Max(0, Math.Abs(Land.Between(tipX, target.X)) - target.Build.HalfWidth);
            var offY = Math.Max(0, Math.Abs(tipY - target.Waist) - target.Build.Height / 2);
            if (offX * offX + offY * offY > BladeWidth * BladeWidth) return false;
            var (alongX, alongY) = (Land.Between(body.X, target.X), target.Waist - body.Waist);
            var steps = (int)Math.Ceiling(Math.Max(Math.Abs(alongX), Math.Abs(alongY)) * 2);
            for (var n = 1; n < steps; n++)
                if (t.Journey.TileAt((int)Math.Floor(body.X + alongX * n / steps), (int)Math.Floor(body.Waist + alongY * n / steps)).IsSolid()) return false;
            return true;
        }
    }

    private void Share(Beast beast)
    {
        foreach (var hunter in _here.Where(t => beast.HurtBy.Contains(t.Name)))
        {
            if (!hunter.Quests.Slew(beast.Kind, beast.Dimension.ClicksTo(Town.Dimension))) continue;
            var (quest, slain) = hunter.Quests.Taken.First(q => q.Quest.Beast == beast.Kind);
            Told?.Invoke(hunter, new(NoticeKind.Counted, A: slain, B: quest.Count));
        }
    }

    private static Remembered Remember(Traveller t) => new(t.Key, t.Name, t.Journey.Here, t.Journey.Body.X, t.Journey.Body.Feet,
        t.Journey.Fallen > 0 ? Journey.FullHealth : t.Journey.Health, [.. t.Journey.Pack.Counts.Select(c => (c.Key, c.Value))], t.Quests.Finished, [.. t.Quests.Taken]);
}
