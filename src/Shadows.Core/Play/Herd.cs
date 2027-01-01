using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>One beast, alive.</summary>
public sealed class Beast
{
    internal Beast(int id, BeastKind kind, DimensionId dimension, double x, double feet, bool isCorrupted = false)
    {
        (Id, Kind, Dimension, IsCorrupted) = (id, kind, dimension, isCorrupted);
        Nature = isCorrupted ? Bestiary.Corrupted(kind) : Bestiary.Of(kind);
        Body = new Body(x, feet, Nature.Build);
        Health = FullHealth = Nature.Health * Bestiary.Toughness(dimension);
    }

    public int Id { get; }
    public BeastKind Kind { get; }
    public Nature Nature { get; }
    /// <summary>Beasts can't walk in shadow. They live and die in one dimension.</summary>
    public DimensionId Dimension { get; }
    public Body Body { get; }
    public double FullHealth { get; }
    public double Health { get; internal set; }
    /// <summary>What a blow from it does to anyone with no armor.</summary>
    public double Harm => Nature.Harm * Bestiary.Fierceness(Dimension);
    /// <summary>It comes from somewhere that the corruption has got to.</summary>
    public bool IsCorrupted { get; }
    /// <summary>It has nothing against anybody, and won't have as long as nobody hurts it.</summary>
    public bool IsGentle => Kind.IsSmall() && !IsCorrupted && HurtBy.Count == 0;
    /// <summary>How far through a swing it is, if it is something that has a weapon to swing. At rest that is 1.</summary>
    public double Swing => Math.Min(1, SinceSwing / SwingTime);

    /// <summary>What there is to learn from bringing it down.</summary>
    public int Experience => (int)(FullHealth / 4);

    /// <summary>Everyone who has drawn blood. A kill counts for all of them.</summary>
    internal HashSet<string> HurtBy { get; } = new(StringComparer.Ordinal);
    internal double Mood { get; set; }
    internal int Way { get; set; } = 1;
    internal bool Pushing { get; set; }
    /// <summary>It is on its way out of somebody's reach, or up in the air if that is where it goes for that.</summary>
    internal bool IsOff { get; set; }
    internal double Stunned { get; set; }

    private const double SwingTime = 0.36;
    internal double SinceSwing { get; set; } = SwingTime;
    /// <summary>What it does with itself, if that is anything but what beasts do.</summary>
    internal Action<Beast, IReadOnlyCollection<Journey>, double>? Mind { get; init; }
    /// <summary>What it is there for, if it is somebody who is there for anything.</summary>
    internal Duty? Duty { get; init; }

    /// <summary>It has been hit, and that puts it off whatever it was about to do.</summary>
    internal void Flinch(int way)
    {
        (Stunned, var push) = Nature.IsSteady ? (0.08, 4) : (0.28, 12);
        Body.Knock(way * push, Nature.Flies ? 0 : Nature.IsSteady ? -3 : -9);
        if (!Nature.IsSteady && Duty is { } duty) duty.Strikes = null;
    }
}

/// <summary>
/// Every beast awake near a player: where they come from, what they do, and when they are forgotten. Those with a mind of their own
/// are in it too, but what they do is up to whoever that is (<see cref="Bandits"/>, <see cref="Haunts"/>, <see cref="Critters"/>).
/// </summary>
internal sealed class Herd(Lands lands, ClaimBook claims, Random random)
{
    /// <summary>Beasts one player's surroundings will hold.</summary>
    private const int Crowd = 4;
    private const int Sight = 34;
    private const int Lost = 130;
    /// <summary>Rows above and below someone that they might be able to see.</summary>
    private const int SightTall = 34;
    private const double BetweenArrivals = 2.5;

    private readonly List<Beast> _all = [];
    private double _untilArrival = BetweenArrivals;
    private int _lastId;

    public IReadOnlyList<Beast> All => _all;

    public void Step(IReadOnlyCollection<Journey> people, double dt)
    {
        // Whoever has come out raiding is seen to by whoever sent them.
        _all.RemoveAll(b => b.Health <= 0 || b.Duty?.Raid is null && !people.Any(p => IsAbout(p, b.Dimension, b.Body.X)));
        foreach (var beast in _all) Live(beast, people, dt);
        if ((_untilArrival -= dt) > 0) return;
        _untilArrival = BetweenArrivals;
        foreach (var person in people) if (person.Fallen <= 0) Arrive(person, people);
    }

    /// <summary>Whether somebody is near enough to a place for anything there to matter.</summary>
    private static bool IsAbout(Journey person, DimensionId id, double x) => person.Here.ClicksTo(id) <= Dimensions.Sight.Reach && Math.Abs(Land.Between(x, person.Body.X)) < Lost;

    /// <summary>All of them are gone.</summary>
    public void Scatter() => _all.Clear();

    /// <summary>Puts a beast somewhere, for whoever needs one there.</summary>
    public Beast Add(BeastKind kind, DimensionId id, double x, double feet) => Add(new Beast(NextId, kind, id, x, feet));

    internal Beast Add(Beast beast)
    {
        if (!beast.Nature.IsGhostly) beast.Body.LiftClear((c, r) => lands.At(beast.Dimension, c)[r]);
        _all.Add(beast);
        return beast;
    }

    /// <summary>A number that nothing has had yet.</summary>
    internal int NextId => ++_lastId;

    /// <summary>One of them has gone where nobody can see it.</summary>
    internal void Dismiss(Beast beast) => _all.Remove(beast);

    /// <summary>
    /// Beasts follow the first rule of shadow too: nothing appears where somebody is looking. They start past the edge
    /// of sight, in whatever dimension lies there, and walk in.
    /// </summary>
    private void Arrive(Journey person, IReadOnlyCollection<Journey> people)
    {
        var x = person.Body.Column + (random.Next(2) * 2 - 1) * (Curtain.Reach + random.Next(2, 12));
        var id = person.Curtain.Heading;
        if (_all.Count(b => b.Mind is null && b.Dimension == id && Math.Abs(Land.Between(b.Body.X, person.Body.X)) < Lost / 2.0) >= Crowd) return;
        if (claims.At(id, x) is not null || lands.Town.Keeps(id, x) || lands.Town.Covers(person.Here, person.Body.Column)) return;

        var column = lands.At(id, x);
        var depth = (int)person.Body.Feet - lands.At(person.Here, person.Body.Column).Surface;
        // Whatever has moved into a ruin has done so where it goes deep enough to be a cave.
        if (lands.Sites.At(id, x) is { } site && !(site.IsUnder && depth < Bestiary.Below) && !(site.IsDeep && depth >= Bestiary.Below)) return;
        var row = depth < Bestiary.Below ? column.Surface : FloorNear(column, (int)person.Body.Feet);
        if (row is null || column[row.Value - 1] == Tile.Water) return;
        var kinds = Bestiary.LivingIn(id, column.Ground.Biome, row.Value - column.Surface).ToArray();
        var kind = kinds[random.Next(kinds.Length)];
        if (IsSeen(people, id, x, row.Value)) return;
        Add(kind, id, x + 0.5, row.Value - (Bestiary.Of(kind).Flies ? 6 : 0));
    }

    /// <summary>Whether anybody might be looking at a place, wherever in shadow they are.</summary>
    internal static bool IsSeen(IReadOnlyCollection<Journey> people, DimensionId id, int x, int row) =>
        people.Any(p => p.Here.ClicksTo(id) <= Dimensions.Sight.Reach && Math.Abs(Land.Between(p.Body.X, x)) <= Curtain.Reach && Math.Abs(p.Body.Feet - row) < SightTall);

    /// <summary>Has everybody up and at their post who guards a place, but for those who are dead, those who are there already, and those so far from anyone that they would be forgotten again.</summary>
    internal void Muster(Site site, IReadOnlyCollection<Journey> people, Action<int, Spot, Post> call)
    {
        for (var post = 0; post < site.Posts.Count; post++)
            if (!lands.Sites.IsSlain(site, post) && people.Any(p => IsAbout(p, site.Dimension, site.Posts[post].At.X)) && !_all.Exists(b => b.Duty is { Post: { } theirs } duty && theirs == post && duty.Hold?.Key == site.Key)) call(post, site.Posts[post].At, site.Posts[post].Post);
    }

    /// <summary>Somewhere in a cave with room to stand.</summary>
    internal static int? FloorNear(Column column, int row)
    {
        for (var off = 0; off < 40; off++)
            foreach (var r in new[] { row + off, row - off })
                if (r > column.Surface + Bestiary.Below && column[r].IsSolid() && column[r - 1] == Tile.Air && column[r - 2] == Tile.Air && column[r - 3] == Tile.Air) return r;
        return null;
    }

    private void Live(Beast beast, IReadOnlyCollection<Journey> people, double dt)
    {
        beast.Mood -= dt;
        beast.Stunned -= dt;
        if (beast.Stunned > 0)
        {
            Tile TileAt(int x, int row) => lands.At(beast.Dimension, x)[row];
            var (body, moving) = (beast.Body, Machinery.BoxesNear(lands, beast.Dimension, beast.Body.X));
            if (beast.Nature.IsGhostly) body.Drift(0, 0, dt);
            else if (beast.Nature.Flies) body.Fly(TileAt, moving, 0, 0, dt);
            else body.Step(TileAt, moving, 0, false, false, dt);
            return;
        }
        if (beast.Mind is { } mind)
        {
            mind(beast, people, dt);
            return;
        }

        Go(beast, PreyOf(beast, people, _ => true), dt);
    }

    /// <summary>The nearest person whom a beast could see and get at, if it has anything against any of them.</summary>
    internal Journey? PreyOf(Beast beast, IReadOnlyCollection<Journey> people, Func<Journey, bool> isFoe)
    {
        Journey? nearest = null;
        var least = double.MaxValue;
        foreach (var p in people)
        {
            if (!IsFair(p, beast.Dimension)) continue;
            var apart = Math.Abs(Land.Between(beast.Body.X, p.Body.X));
            if (apart >= Sight || Math.Abs(p.Body.Feet - beast.Body.Feet) >= Sight * 0.7 || !isFoe(p)) continue;
            if (apart < least)
            {
                least = apart;
                nearest = p;
            }
        }
        return nearest;
    }

    /// <summary>One tick of a beast that is after somebody, or after nobody and only wandering about.</summary>
    internal void Go(Beast beast, Journey? prey, double dt)
    {
        Tile TileAt(int x, int row) => lands.At(beast.Dimension, x)[row];
        var (body, moving) = (beast.Body, Machinery.BoxesNear(lands, beast.Dimension, beast.Body.X));
        var (dx, dy) = prey is null ? (0.0, 0.0) : (Land.Between(body.X, prey.Body.X), prey.Body.Waist - body.Waist);

        if (beast.Nature.Flies) Flutter(beast, TileAt, moving, prey is not null, dx, dy, dt);
        else Prowl(beast, TileAt, moving, prey is not null, dx, dy, dt);

        // Having struck, it hangs back a moment.
        if (prey is not null && body.Touches(prey.Body) && prey.Hurt(beast.Harm, dx < 0 ? -1 : 1, Foe.Of(beast))) beast.Stunned = 0.6;
    }

    /// <summary>Someone who can be reached: in the same dimension, on their feet, and not in the town.</summary>
    public bool IsFair(Journey person, DimensionId from) => person.Here == from && person.Fallen <= 0 && !lands.Town.Covers(person.Here, person.Body.Column);

    /// <summary>
    /// Whether a beast is about to come closer to the town than it may. None sets foot in it, and those that are nothing but
    /// beasts keep well away from it.
    /// </summary>
    private bool IsTooClose(Beast beast)
    {
        var (town, next) = (lands.Town, beast.Body.Column + beast.Way * 3);
        return town.Covers(beast.Dimension, next) || beast.Mind is null && town.Keeps(beast.Dimension, next) && beast.Way == Math.Sign(Land.Between(next, town.Middle));
    }

    private void Prowl(Beast beast, Func<int, int, Tile> tileAt, IReadOnlyList<Box> moving, bool hunting, double dx, double dy, double dt)
    {
        var body = beast.Body;
        if (hunting)
        {
            // A charge can't be steered, so a tusker can be stepped aside from.
            if (beast.Kind != BeastKind.Tusker || beast.Mood <= 0)
            {
                if (Math.Abs(dx) > 0.4) beast.Way = Math.Sign(dx);
                if (beast.Kind == BeastKind.Tusker) beast.Mood = 1.1;
            }
        }
        else if (beast.Mood <= 0) (beast.Way, beast.Mood) = (random.Next(-1, 2), 1 + 3 * random.NextDouble());

        if (IsTooClose(beast)) beast.Way = -beast.Way;
        var blocked = beast.Pushing && beast.Way != 0 && body.SpeedX == 0;
        // A rabbit has no other way of getting about, and nor has a slime.
        var hops = beast.Kind == BeastKind.Slime && beast.Way != 0;
        var leap = beast.Kind == BeastKind.Rabbit || beast.Kind == BeastKind.Gloamhound && Math.Abs(dx) is > 3 and < 8 && random.NextDouble() < 3 * dt;
        var climb = dy < -3 && Math.Abs(dx) < 7 && random.NextDouble() < 2 * dt;
        body.Step(tileAt, moving, beast.Way * (hunting ? 1 : 0.5f), hunting, blocked || hops || (hunting && (leap || climb)) || body.SpeedY < 0 || body.Swimming, dt);
        beast.Pushing = beast.Way != 0;
    }

    private void Flutter(Beast beast, Func<int, int, Tile> tileAt, IReadOnlyList<Box> moving, bool hunting, double dx, double dy, double dt)
    {
        if (beast.Mood <= 0) (beast.Way, beast.Mood) = (random.Next(2) * 2 - 1, 0.5 + random.NextDouble());
        var speed = hunting ? beast.Nature.Build.Run : beast.Nature.Build.Walk;
        if (IsTooClose(beast)) (hunting, beast.Way) = (false, -beast.Way);
        var far = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
        // Never quite straight at you.
        if (hunting) beast.Body.Fly(tileAt, moving, dx / far * speed, dy / far * speed + beast.Way * 4, dt);
        else beast.Body.Fly(tileAt, moving, beast.Way * speed, Math.Clamp(lands.At(beast.Dimension, beast.Body.Column).Surface - 7 - beast.Body.Feet, -3, 3), dt);
    }
}
