using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>How long it is until somebody's stronghold may be raided, in seconds that they are at home.</summary>
internal sealed record RaidDue(string Holder, double Left);

/// <summary>What somebody who isn't a player is there for, bandit or dead, and how far they have got with it.</summary>
internal sealed class Duty(Site? hold = null)
{
    /// <summary>Where they belong, if they belong anywhere.</summary>
    public Site? Hold => hold;
    /// <summary>Which of the posts there is theirs, or null if they have come out raiding.</summary>
    public int? Post { get; init; }
    /// <summary>Where that is.</summary>
    public Spot Stand { get; init; }
    public Raid? Raid { get; init; }
    /// <summary>They lead the others, and have the way home on them.</summary>
    public bool IsLeader { get; init; }

    /// <summary>What they have taken from somebody.</summary>
    public List<(Item Item, int Count)> Loot { get; } = [];
    /// <summary>They have what they came for, or have had enough.</summary>
    public bool IsLeaving { get; set; }

    /// <summary>Seconds until they can strike or shoot again, and until a blow they have begun lands.</summary>
    public double Reload { get; set; }
    public double? Strikes { get; set; }
    /// <summary>What they are after, where nobody is in the way.</summary>
    public Spot? Goal { get; set; }
    public double Thinks { get; set; }
    /// <summary>They have somebody in sight.</summary>
    public bool IsRoused { get; set; }
    /// <summary>For something that floats, how long it has been at it.</summary>
    public double Floats { get; set; }
    /// <summary>The nearest ladder to where they want to go up or down.</summary>
    public int? Ladder { get; set; }
    /// <summary>Seconds that they have been getting nowhere, and at a chest.</summary>
    public double Stuck { get; set; }
    public double Rummages { get; set; }
    /// <summary>What they are breaking through, and how far along that is.</summary>
    public Spot? Breaking { get; set; }
    public double Broken { get; set; }
    /// <summary>Where they first dug down into something, which is the way out of it again.</summary>
    public Spot? WentDown { get; set; }
}

/// <summary>Some bandits who have come for somebody's stronghold.</summary>
internal sealed class Raid(string holder, Site hold, int way)
{
    /// <summary>Whose stone it was that they came for. Any of a team's.</summary>
    public string Holder => holder;
    public Site Hold => hold;
    /// <summary>Which side they came from, and will leave by.</summary>
    public int Way => way;
    public List<Beast> Raiders { get; } = [];
    public double Lasted { get; set; }
    /// <summary>Seconds that nobody has been home.</summary>
    public double Alone { get; set; }
    /// <summary>They got away with something.</summary>
    public bool TookAny { get; set; }
}

/// <summary>
/// People who live by taking what others have. They have holds of their own (<see cref="SiteKind.Hold"/>), and guard
/// them. And they go raiding, but never far: only to a stronghold in the very dimension their hold is in, or one that is a
/// single click from it. So whoever would be left in peace can look for a place with none near, or go and see to it that there are none.
/// That is no help for ever, though: those whom the corruption has got into come from up to three clicks off, and there are more places
/// that near than anybody could look through.
///
/// A raid only ever comes while somebody is at home, so nobody comes back to an empty house. In a hardcore world raiders break
/// their way in and carry things off, and what they took is in their hold for whoever goes after it. In a normal world a claim
/// stone keeps every wall whole and every chest shut, against them as against anyone, and all they can do is fight.
///
/// Once the corruption has got to a hold, everyone who lives there is the worse for it: they are harder to bring down, and
/// quicker, and hit harder, and more of them come.
///
/// When the chief of a hold is dead it has fallen, for good. No more raids come from there, and anyone may claim the land.
/// </summary>
/// <param name="tell">Tells a player something, if they are here.</param>
/// <param name="leave">Leaves something lying in the world.</param>
internal sealed class Bandits(Lands lands, ClaimBook claims, Herd herd, ChestBook chests, Fighters fighters, SealedBook cards, Random random,
    Action<string, Notice> tell, Action<string, DimensionId, double, double, IReadOnlyList<(Item Item, int Count)>> leave)
{
    /// <summary>Whose the things are that a bandit had on them.</summary>
    public const string Whose = "the bandits";

    /// <summary>Columns from a hold that somebody has to be within for anyone in it to be up and about.</summary>
    private const int Wakes = 90;
    /// <summary>How far anyone in a hold will go after somebody, and anyone in a raid.</summary>
    private const int Guards = 60;
    private const int Sees = 40, SeesTall = 24;

    /// <summary>Seconds at home before the first raid, and between one and the next.</summary>
    private const int FirstLeast = 600, FirstMost = 1200, NextLeast = 1200, NextMost = 2400;
    /// <summary>Columns from a stronghold that still count as being at home.</summary>
    private const int Home = 30;
    private const int MostRaiders = 10;
    /// <summary>Seconds that a raid goes on for before they have had enough, and that they wait about for anyone to come back.</summary>
    private const double Patience = 150, Lingers = 20;
    /// <summary>How long it takes them to go through a chest, and the most of one thing they take.</summary>
    private const double Rummage = 2.5;
    private const int MostTaken = 40, Piles = 3;
    private const double Tending = 0.5;

    /// <summary>Seconds before they look again for whoever might come from further off.</summary>
    private const double Scouting = 45;

    private readonly Dictionary<string, double> _due = new(StringComparer.Ordinal);
    private readonly Dictionary<DimensionId, (Site? Hold, double Until)> _further = [];
    private double _time;
    private readonly List<Raid> _raids = [];
    private double _untilTended;

    /// <summary>Who is raiding whom at the moment.</summary>
    public IReadOnlyList<Raid> Raids => _raids;

    public IReadOnlyList<RaidDue> State
    {
        get => [.. _due.Where(d => claims.StrongholdOf(d.Key) is not null).Select(d => new RaidDue(d.Key, d.Value))];
        set
        {
            _due.Clear();
            foreach (var (holder, left) in value) _due[holder] = left;
        }
    }

    public static bool IsSound(IReadOnlyList<RaidDue> state) => state.All(d => d is { Holder.Length: > 0 and <= Realm.LongestName, Left: >= 0 and <= NextMost }) && state.Select(d => d.Holder).Distinct().Count() == state.Count;

    /// <summary>Has whoever would raid somebody do so once they have been at home for so many seconds.</summary>
    public void Expect(string holder, double seconds) => _due[holder] = seconds;

    /// <summary>Everyone is gone, and whatever they were making off with is left where they were.</summary>
    public void Clear()
    {
        foreach (var raider in _raids.SelectMany(r => r.Raiders)) if (raider.Duty is { Loot.Count: > 0 } duty) Drop(raider.Dimension, raider.Body.X, raider.Body.Feet, duty.Loot);
        _raids.Clear();
    }

    /// <summary>Whether there are any bandits near enough to somewhere to come raiding.</summary>
    public bool AreNear(DimensionId id) => lands.Sites.HoldsBeside(id).Any() || FurtherFrom(id) is not null;

    /// <summary>
    /// A hold two or three clicks off, that the corruption has got to. There may be others. Whoever asks again soon gets the same
    /// answer, as long as that still stands.
    /// </summary>
    private Site? FurtherFrom(DimensionId id)
    {
        if (_further.TryGetValue(id, out var known) && known.Until > _time && known.Hold is var hold && (hold is null || IsAstray(hold))) return hold;
        // It spreads from the one place in every dimension, so if it does no harm there it does none anywhere in it.
        hold = lands.Sites.HoldFurtherFrom(id, there => lands.Blight.HarmAt(there, lands.Blight.Root) > 0, IsAstray, random.Next());
        _further[id] = (hold, _time + Scouting);
        return hold;

        bool IsAstray(Site far) => lands.Sites.Stands(far) && lands.HasGone(far);
    }

    public void Step(IReadOnlyCollection<Journey> people, double dt)
    {
        _time += dt;
        foreach (var raid in _raids) Go(raid, people, dt);
        _raids.RemoveAll(r => r.Raiders.Count == 0);
        if ((_untilTended -= dt) > 0) return;
        _untilTended = Tending;
        foreach (var person in people)
        {
            if (person.Fallen > 0) continue;
            foreach (var id in new[] { person.Here, person.Curtain.Heading }.Distinct())
                foreach (var hold in lands.Sites.In(id)) if (lands.Sites.Stands(hold) && hold.IsNear(person.Body.Column, Wakes)) Wake(hold, people);
        }
        foreach (var land in claims.Strongholds.ToArray())
        {
            var holder = land.Claims[0].Holder;
            // However it is that a team has come to be, its land is only due for one raid at a time.
            var due = land.Claims.Select(c => c.Holder).FirstOrDefault(_due.ContainsKey) ?? holder;
            if (_raids.Exists(r => land.Of(r.Holder) is not null) || !people.Any(p => IsHome(p, land))) continue;
            if (!AreNear(land.Dimension))
            {
                _due.Remove(due);
                continue;
            }
            if (!_due.TryGetValue(due, out var left))
            {
                left = random.Next(FirstLeast, FirstMost);
                // There was nobody to be told of when they claimed it.
                if (!lands.Sites.HoldsBeside(land.Dimension).Any()) Warn(land.Claims[0].Holder, new(NoticeKind.BanditsNear, A: 1));
            }
            _due[due] = Math.Max(0, left - Tending);
            if (_due[due] > 0) continue;
            _due[due] = random.Next(NextLeast, NextMost);
            Send(land, people);
        }
    }

    /// <summary>A bandit has been brought down. What they had on them is left where they fell, and if it was the chief of a hold, that has fallen with them.</summary>
    public void Fell(Beast bandit)
    {
        var (duty, body) = (bandit.Duty, bandit.Body);
        List<(Item Item, int Count)> holds = [.. Hoards.OnBandit(bandit.Dimension, bandit.Kind, bandit.IsCorrupted, random)];
        if (duty is not null)
        {
            holds.AddRange(duty.Loot);
            duty.Loot.Clear();
            // Whoever brings down the leader of a raid can find out where it came from.
            if (duty is { IsLeader: true, Hold: { } from } && cards.Make(new(new Card(from.Dimension, Land.Around(from.First - 6), lands.GroundAt(from.Dimension, from.First - 6)), Whose)) is { } way) holds.Add((way, 1));
        }
        Drop(bandit.Dimension, body.X, body.Feet, holds);
        if (duty is not { Post: { } post, Hold: { } hold }) return;
        lands.Sites.Slay(hold.Key, 1UL << post);
        if (bandit.Kind != BeastKind.BanditChief || !lands.Sites.Fall(hold.Key)) return;
        foreach (var who in bandit.HurtBy) tell(who, new(NoticeKind.HoldFallen));
    }

    /// <summary>Has bandits raid somebody's stronghold, if there is a hold near enough to it for any to come from, and somewhere for them to come from out of sight.</summary>
    public bool Send(Stronghold land, IReadOnlyCollection<Journey> people)
    {
        // One in the same dimension before any other.
        Site[] near = [.. lands.Sites.HoldsBeside(land.Dimension), .. FurtherFrom(land.Dimension) is { } further ? new[] { further } : []];
        if (near.Length == 0) return false;
        Site[] here = [.. near.Where(h => h.Dimension == land.Dimension)];
        var hold = here.Length > 0 ? here[random.Next(here.Length)] : near[random.Next(near.Length)];
        var (isCorrupted, home) = (lands.HasGone(hold), people.Count(p => IsHome(p, land)));
        var way = random.Next(2) * 2 - 1;
        if ((StartFrom(land, way, people) ?? StartFrom(land, way = -way, people)) is not { } from) return false;

        var raid = new Raid(land.Claims[0].Holder, hold, way);
        var count = Math.Min(MostRaiders, 1 + Math.Clamp(land.Wide / 60, 1, 4) + Math.Max(1, home) + (isCorrupted ? 2 : 0));
        for (var n = 0; n < count; n++)
        {
            var (x, kind) = (from + way * 2 * n, n % 3 == 2 ? BeastKind.BanditArcher : BeastKind.Bandit);
            var raider = Enlist(kind, land.Dimension, x + 0.5, lands.At(land.Dimension, x).Surface, isCorrupted, new Duty(hold) { Raid = raid, IsLeader = n == 0 });
            raid.Raiders.Add(raider);
        }
        _raids.Add(raid);
        Warn(raid, new(NoticeKind.RaidComing, A: way, B: isCorrupted ? 1 : 0));
        return true;
    }

    /// <summary>A bandit who belongs nowhere, for setting a scene.</summary>
    public Beast Loose(BeastKind kind, DimensionId id, double x, double feet) => Enlist(kind, id, x, feet, lands.Blight.HarmAt(id, (int)Math.Floor(x)) > 0, new Duty());

    private Beast Enlist(BeastKind kind, DimensionId id, double x, double feet, bool isCorrupted, Duty duty)
    {
        var bandit = herd.Add(new Beast(herd.NextId, kind, id, x, feet, isCorrupted) { Duty = duty, Mind = Live });
        bandit.Way = random.Next(2) * 2 - 1;
        return bandit;
    }

    /// <summary>Has everyone in a hold at their post who isn't dead.</summary>
    private void Wake(Site hold, IReadOnlyCollection<Journey> people) => herd.Muster(hold, people, (post, at, what) => Enlist(what switch { Post.Archer => BeastKind.BanditArcher, Post.Chief => BeastKind.BanditChief, _ => BeastKind.Bandit },
        hold.Dimension, at.X + 0.5, at.Row + 1, lands.HasGone(hold), new Duty(hold) { Post = post, Stand = at }));

    /// <summary>Somebody whose stronghold it is, who is on it or as good as.</summary>
    private bool IsHome(Journey person, Stronghold land) =>
        person.Fallen <= 0 && person.Here == land.Dimension && Land.Around(person.Body.Column - land.First + Home) < land.Wide + 2 * Home && claims.IsTheirs(person.Name, land);

    /// <summary>Somewhere to one side of a stronghold where there is dry land, and nobody to see who turns up on it.</summary>
    private int? StartFrom(Stronghold land, int way, IReadOnlyCollection<Journey> people)
    {
        var edge = way < 0 ? land.First : land.First + land.Wide - 1;
        for (var past = 6; past < 260; past += 3)
        {
            var x = edge + way * past;
            if (people.Any(p => p.Here.ClicksTo(land.Dimension) <= Dimensions.Sight.Reach && Math.Abs(Land.Between(p.Body.X, x)) <= Curtain.Reach + 4)) continue;
            if (claims.At(land.Dimension, x) is not null || lands.Sites.At(land.Dimension, x) is { IsUnder: false } || lands.Town.Covers(land.Dimension, x)) return null;
            if (lands.At(land.Dimension, x) is var column && column[column.Surface - 1] != Tile.Water) return x;
        }
        return null;
    }

    /// <summary>One tick of a raid as a whole.</summary>
    private void Go(Raid raid, IReadOnlyCollection<Journey> people, double dt)
    {
        var land = claims.StrongholdOf(raid.Holder);
        raid.Lasted += dt;
        raid.Alone = land is not null && people.Any(p => IsHome(p, land)) ? 0 : raid.Alone + dt;
        var fallen = raid.Raiders.RemoveAll(r => r.Health <= 0);
        // With nothing they can take or break, they have had enough of it sooner.
        var isEnough = land is null || raid.Lasted > (claims.Mode == Mode.Hardcore ? Patience : Patience / 2) || raid.Alone > Lingers;
        foreach (var raider in raid.Raiders.ToArray())
        {
            var duty = raider.Duty!;
            duty.IsLeaving |= isEnough;
            var isAway = land is null || (raid.Way < 0 ? Land.Between(raider.Body.Column, land.First) : Land.Between(land.First + land.Wide, raider.Body.Column)) > 10;
            var isSeen = people.Any(p => p.Here.ClicksTo(raider.Dimension) <= Dimensions.Sight.Reach && Math.Abs(Land.Between(p.Body.X, raider.Body.X)) <= Curtain.Reach + 2);
            // Out of sight they are as good as home. And nobody chases anyone round the world for ever.
            if (!(duty.IsLeaving && ((isAway && !isSeen) || raid.Lasted > 2 * Patience))) continue;
            if (duty.Loot.Count > 0)
            {
                Stash(duty);
                raid.TookAny = true;
            }
            raid.Raiders.Remove(raider);
            herd.Dismiss(raider);
            fallen = 0;
        }
        if (raid.Raiders.Count == 0) Warn(raid, new(NoticeKind.RaidOver, A: raid.TookAny ? 1 : fallen > 0 ? 0 : 2));
    }

    private void Warn(Raid raid, Notice notice) => Warn(raid.Holder, notice);

    /// <summary>Tells everybody whose stronghold somebody's is.</summary>
    private void Warn(string holder, Notice notice)
    {
        var theirs = claims.StrongholdOf(holder)?.Claims.SelectMany(c => claims.Teams.Of(c.Holder).Append(c.Holder)) ?? [holder];
        foreach (var who in theirs.Distinct().ToArray()) tell(who, notice);
    }

    /// <summary>Puts what somebody brought home where everything else is that was ever taken, for whoever comes after it.</summary>
    private void Stash(Duty duty)
    {
        if (duty.Hold is not { } hold) return;
        foreach (var (at, _) in hold.Chests.OrderByDescending(c => c.Worth))
        {
            if (duty.Loot.Count == 0) return;
            if (lands.At(hold.Dimension, at.X)[at.Row] is not (Tile.Chest or Tile.ChestWest or Tile.ChestEast) || chests.Of(lands, hold.Dimension, at) is not { } chest) continue;
            foreach (var (item, count) in duty.Loot.ToArray())
            {
                var kept = Math.Min(count, chest.RoomFor(item));
                if (kept <= 0) continue;
                chest.Add(item, kept);
                duty.Loot.Remove((item, count));
                if (kept < count) duty.Loot.Add((item, count - kept));
            }
        }
        if (duty.Loot.Count > 0) Drop(hold.Dimension, hold.Middle + 0.5, lands.GroundAt(hold.Dimension, hold.Middle), duty.Loot);
        duty.Loot.Clear();
    }

    private void Drop(DimensionId id, double x, double feet, IEnumerable<(Item Item, int Count)> holds)
    {
        var (column, row) = (lands.At(id, (int)Math.Floor(x)), Math.Clamp((int)Math.Ceiling(feet - 0.01), 1, Column.Height - 1));
        while (row < Column.Height && !column[row].IsSolid()) row++;
        leave(Whose, id, x, row, [.. holds.GroupBy(h => h.Item).Select(g => (g.Key, g.Sum(h => h.Count)))]);
    }

    /// <summary>One tick of one bandit, who is on their feet.</summary>
    private void Live(Beast bandit, IReadOnlyCollection<Journey> people, double dt)
    {
        var (body, duty) = (bandit.Body, bandit.Duty!);
        duty.Reload -= dt;
        bandit.SinceSwing += dt;
        Journey? prey = null;
        var closest = double.MaxValue;
        foreach (var p in people)
        {
            if (!herd.IsFair(p, bandit.Dimension)) continue;
            var apart = Math.Abs(Land.Between(body.X, p.Body.X));
            if (apart >= Sees || Math.Abs(p.Body.Feet - body.Feet) >= SeesTall || !IsTheirs(p) || apart >= closest) continue;
            closest = apart;
            prey = p;
        }
        Fighters.Connect(bandit, duty, prey, dt);

        if (duty.IsLeaving && duty.Raid is { } raid)
        {
            // Nobody stops to fight with their arms full.
            if (duty.WentDown is { } hole && body.Feet > hole.Row + 0.5)
            {
                // Out by the way they came in, up the rope they left there.
                var off = Land.Between(body.X, hole.X + 0.5);
                if (Math.Abs(off) < 0.6 && body.Grounded) body.Knock(0, -Math.Min(44, Math.Sqrt(124 * (body.Feet - hole.Row + 2.5))));
                else fighters.Step(bandit, body.Grounded ? Math.Sign(off) : 0, false, true, false, dt);
                return;
            }
            fighters.Walk(bandit, duty, new Spot(body.Column + raid.Way * 40, (int)body.Feet - 1), dt, true);
            return;
        }
        if (prey is not null && (duty.Raid is null || Math.Abs(Land.Between(body.X, prey.Body.X)) < 24 || claims.Mode == Mode.Normal))
        {
            fighters.Fight(bandit, duty, prey, dt);
            return;
        }
        if (duty.Raid is { } raiding)
        {
            Plunder(bandit, duty, raiding, dt);
            return;
        }
        if (duty.Post is null)
        {
            // Nowhere to be.
            if ((bandit.Mood -= dt) <= 0) (bandit.Way, bandit.Mood) = (random.Next(-1, 2), 1 + 3 * random.NextDouble());
            fighters.Step(bandit, 0.5f * bandit.Way, false, false, false, dt);
            return;
        }
        // Back to where they ought to be, and a look round now and then.
        if (Math.Abs(Land.Between(body.X, duty.Stand.X + 0.5)) > 1.2 || Math.Abs(body.Feet - duty.Stand.Row - 1) > 1.5) fighters.Walk(bandit, duty, duty.Stand, dt, false);
        else fighters.Step(bandit, 0, false, false, false, dt);

        // Whoever keeps to a hold leaves off once somebody is well away from it.
        bool IsTheirs(Journey p) => duty.Post is null || duty.Hold!.IsNear(p.Body.Column, Guards);
    }

    /// <summary>With nobody in the way, they go for whatever is kept there.</summary>
    private void Plunder(Beast bandit, Duty duty, Raid raid, double dt)
    {
        if (claims.StrongholdOf(raid.Holder) is not { } land) return;
        if ((duty.Thinks -= dt) <= 0)
        {
            duty.Thinks = 4;
            // Where nothing can be taken they look for somebody to fight.
            var store = claims.Mode == Mode.Hardcore ? chests.Filled.Where(c => IsWorthIt(c, land)).MinBy(c => Math.Abs(Land.Between(bandit.Body.X, c.X)) + 2 * Math.Abs(c.Row - bandit.Body.Feet)) : null;
            duty.Goal = store is null ? new Spot(land.Claims[0].X, land.Claims[0].Row) : new Spot(store.X, store.Row);
        }
        if (duty.Goal is not { } goal) return;
        if (chests.Find(land.Dimension, goal) is { } chest && IsWorthIt(chest, land) && Math.Abs(Land.Between(goal.X + 0.5, bandit.Body.X)) < 3 && Math.Abs(goal.Row - bandit.Body.Waist) < 3.5)
        {
            fighters.Step(bandit, 0, false, false, false, dt);
            if ((duty.Rummages += dt) < Rummage) return;
            foreach (var (item, count) in chest.List.OrderByDescending(h => h.Item).Take(Piles).ToArray())
            {
                var taken = Math.Min(MostTaken, (count + 1) / 2);
                if (chest.TryTake(item, taken)) duty.Loot.Add((item, taken));
            }
            (duty.IsLeaving, duty.Rummages) = (duty.Loot.Count > 0, 0);
            if (duty.IsLeaving) Warn(raid, new(NoticeKind.Plundered));
            return;
        }
        duty.Rummages = 0;
        fighters.Walk(bandit, duty, goal, dt, true);

        bool IsWorthIt(Chest c, Stronghold on) => c is { Kind: StoreKind.Chest, Holds.Count: > 0 } && c.Dimension == on.Dimension && on.Covers(c.X) && !lands.At(c.Dimension, c.X).IsCarried(c.Row);
    }
}
