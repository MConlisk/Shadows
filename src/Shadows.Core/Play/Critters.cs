using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>
/// The small ones: rabbits, mice, birds and butterflies. There are some of them wherever in shadow anybody goes, by day and by
/// night, on somebody's own land and in the town as well as in the wild. They keep out of everybody's way and have nothing against
/// anyone, but whoever hurts one had better see it through, since from then on it goes for them.
///
/// Where the corruption does harm it does that to them too. What it has got into is far harder to bring down than it looks, and
/// goes for anybody it sees.
/// </summary>
internal sealed class Critters(Lands lands, ClaimBook claims, Herd herd, Random random)
{
    /// <summary>How many there are round one player in one dimension, and in all of those that they can see into.</summary>
    private const int Crowd = 6, CrowdOfAll = 14;
    /// <summary>The same for those the corruption has got into, and one in how many of them comes or goes when it might. Nobody could stand up to six of those at a time, with another behind every one.</summary>
    private const int Swarm = 3, Lag = 4;
    /// <summary>Columns to each side of somebody that those are counted in.</summary>
    private const int Round = 65;
    private const double BetweenArrivals = 1.3;
    /// <summary>With nobody any nearer than this they come a little closer, or nobody would ever see them.</summary>
    private const int Apart = 24;
    /// <summary>How far under something that flies the ground can be for it to know that it is there.</summary>
    private const int Looks = 16;

    private double _untilArrival = BetweenArrivals;

    public void Step(IReadOnlyCollection<Journey> people, double dt)
    {
        if ((_untilArrival -= dt) > 0) return;
        _untilArrival = BetweenArrivals;
        foreach (var person in people) if (person.Fallen <= 0) Arrive(person, people);
    }

    /// <summary>Puts one somewhere, for whoever needs one there.</summary>
    public Beast Loose(BeastKind kind, DimensionId id, double x, double feet) => Add(kind, id, x, feet, IsCorrupting(id, (int)Math.Floor(x)));

    private Beast Add(BeastKind kind, DimensionId id, double x, double feet, bool isCorrupted) => herd.Add(new Beast(herd.NextId, kind, id, x, feet, isCorrupted) { Mind = Live });

    private bool IsCorrupting(DimensionId id, int x) => lands.Blight.HarmAt(id, x) > 0;

    /// <summary>They come from where nobody is looking, as beasts do.</summary>
    private void Arrive(Journey person, IReadOnlyCollection<Journey> people)
    {
        var id = person.Curtain.Heading;
        Beast[] near = [.. herd.All.Where(b => b.Kind.IsSmall() && b.Dimension.ClicksTo(id) <= Dimensions.Sight.Reach && Math.Abs(Land.Between(b.Body.X, person.Body.X)) < Round)];
        if (near.Length >= CrowdOfAll || near.Count(b => b.Dimension == id) >= Crowd)
        {
            // One that nobody has got to see makes room for another, or whichever were on the wrong side of a cliff would be the only ones that ever came.
            if (random.Next(Lag) == 0 && near.Where(b => b.HurtBy.Count == 0 && !Herd.IsSeen(people, b.Dimension, b.Body.Column, (int)b.Body.Feet)).MaxBy(b => Math.Abs(Land.Between(b.Body.X, person.Body.X))) is { } hidden) herd.Dismiss(hidden);
            return;
        }
        // From whichever side there are fewer on.
        var lean = near.Sum(b => Math.Sign(Land.Between(b.Body.X, person.Body.X)));
        var x = Land.Around(person.Body.Column + (lean == 0 ? random.Next(2) * 2 - 1 : Math.Sign(lean)) * (Curtain.Reach + random.Next(2, 12)));

        var (column, isCorrupted) = (lands.At(id, x), IsCorrupting(id, x));
        // What the corruption has got into is no more welcome than any beast is.
        if (isCorrupted && (claims.At(id, x) is not null || lands.Town.Covers(id, x) || near.Count(b => b.IsCorrupted) >= Swarm || random.Next(Lag) > 0)) return;
        var isBelow = (int)person.Body.Feet - lands.At(person.Here, person.Body.Column).Surface >= Bestiary.Below;
        var site = lands.Sites.At(id, x);
        if (site is { IsDeep: false } && isBelow) return;
        if ((isBelow ? Herd.FloorNear(column, (int)person.Body.Feet) : column.Surface) is not { } row || Herd.IsSeen(people, id, x, row)) return;
        // Nothing gets in where there is a roof on. Over the top of it, though, is anybody's.
        var kinds = Bestiary.SmallOnes(isBelow, isWet: column[row - 1] == Tile.Water || site is { IsUnder: false } && !isBelow);
        // Whichever there are fewest of, so that wherever anybody goes there are some of each.
        var kind = kinds.MinBy(k => 10 * near.Count(b => b.Dimension == id && b.Kind == k) + random.Next(10));
        Add(kind, id, x + 0.5, row - (Bestiary.Of(kind).Flies ? isBelow ? 1 : 5 : 0), isCorrupted);
    }

    private void Live(Beast one, IReadOnlyCollection<Journey> people, double dt)
    {
        if (herd.PreyOf(one, people, p => one.IsCorrupted || one.HurtBy.Contains(p.Name)) is { } prey)
        {
            herd.Go(one, prey, dt);
            return;
        }
        Journey? near = null;
        var least = double.MaxValue;
        foreach (var p in people)
        {
            if (p.Here != one.Dimension) continue;
            var apart = Math.Abs(Land.Between(one.Body.X, p.Body.X));
            if (apart >= least) continue;
            least = apart;
            near = p;
        }
        var dx = near is null ? 0 : Land.Between(one.Body.X, near.Body.X);
        // Somebody lying where they fell frightens nothing.
        var isNear = near is { Fallen: <= 0 } && Math.Abs(near.Body.Feet - one.Body.Feet) < 7 && Math.Abs(dx) < Shyness(one.Kind);
        // One way or the other, and more often toward somebody a long way off.
        var way = near is not null && Math.Abs(dx) > Apart && random.NextDouble() < 0.7 ? Math.Sign(dx) : random.Next(2) * 2 - 1;
        switch (one.Kind)
        {
            case BeastKind.Bird: Fly(one, isNear ? -Math.Sign(dx) : 0, way, dt); break;
            case BeastKind.Butterfly: Flit(one, way, dt); break;
            default: Scurry(one, isNear ? -Math.Sign(dx) : 0, way, dt); break;
        }
    }

    /// <summary>How near anybody may come before one of them makes off.</summary>
    private static double Shyness(BeastKind kind) => kind switch { BeastKind.Rabbit => 7, BeastKind.Mouse => 4.5, BeastKind.Bird => 8, _ => 0 };

    /// <summary>A little way at a time, with a rest in between.</summary>
    /// <param name="from">Which way is away from somebody who is too near, or 0 if nobody is.</param>
    private void Scurry(Beast one, int from, int way, double dt)
    {
        var (body, isRabbit) = (one.Body, one.Kind == BeastKind.Rabbit);
        if (from != 0 && !one.IsOff) (one.Way, one.IsOff, one.Mood) = (from, true, 0.7 + 0.8 * random.NextDouble());
        else if (one.Mood <= 0)
        {
            one.IsOff = false;
            (one.Way, one.Mood) = one.Way != 0 ? (0, isRabbit ? 0.6 + 2 * random.NextDouble() : 0.3 + 1.3 * random.NextDouble()) : (way, 0.4 + random.NextDouble());
        }
        var isBlocked = one.Pushing && one.Way != 0 && body.SpeedX == 0;
        // Up against something it can't get over, it tries the other way.
        if (isBlocked && body.Grounded && random.NextDouble() < 3 * dt) one.Way = -one.Way;
        var hops = isRabbit && one.Way != 0 && body.Grounded;
        body.Step((x, row) => lands.At(one.Dimension, x)[row], Machinery.BoxesNear(lands, one.Dimension, body.X), one.Way, one.IsOff || !isRabbit, hops || isBlocked || body.Swimming, dt);
        one.Pushing = one.Way != 0;
    }

    /// <summary>Up when somebody comes too near or it feels like it, along for a while, and down again.</summary>
    private void Fly(Beast bird, int from, int way, double dt)
    {
        var (body, build) = (bird.Body, bird.Nature.Build);
        if (from != 0 && (!bird.IsOff || bird.Mood < 0.5)) (bird.Way, bird.IsOff, bird.Mood) = (from, true, 1.5 + 2 * random.NextDouble());
        else if (!bird.IsOff && bird.Mood <= 0) (bird.Way, bird.IsOff, bird.Mood) = random.NextDouble() < 0.4 ? (way, true, 2 + 3 * random.NextDouble()) : (bird.Way, false, 1 + 3 * random.NextDouble());
        if (!bird.IsOff)
        {
            Go(bird, 0, 6, dt);
            return;
        }
        if (bird.Pushing && body.SpeedX == 0) bird.Way = -bird.Way;
        bird.Pushing = true;
        var (under, isWet) = Under(bird);
        if (bird.Mood <= 0 && !isWet)
        {
            Go(bird, bird.Way * build.Walk * 0.6, 5, dt);
            if (body.Grounded) (bird.IsOff, bird.Pushing, bird.Mood) = (false, false, 1.5 + 4 * random.NextDouble());
            return;
        }
        // As high as it likes to be, and no two like the same.
        Go(bird, bird.Way * (from != 0 ? build.Run : build.Walk), Math.Clamp(under - 6 - bird.Id % 4 - body.Feet, -6, 3), dt);
    }

    /// <summary>Here and there, never far from the ground and never quite the same way for long.</summary>
    private void Flit(Beast butterfly, int way, double dt)
    {
        var body = butterfly.Body;
        if (butterfly.Mood <= 0) (butterfly.Way, butterfly.Mood) = (way, 0.6 + 1.6 * random.NextDouble());
        if (butterfly.Pushing && body.SpeedX == 0) butterfly.Way = -butterfly.Way;
        butterfly.Pushing = true;
        var wobble = Math.Sin(butterfly.Id + 7 * butterfly.Mood);
        Go(butterfly, butterfly.Way * butterfly.Nature.Build.Walk * (0.75 + 0.25 * wobble), Math.Clamp(Under(butterfly).Row - 2 - butterfly.Id % 3 * 0.8 - body.Feet, -3, 3) + 2.4 * wobble, dt);
    }

    private void Go(Beast one, double x, double y, double dt) => one.Body.Fly((c, row) => lands.At(one.Dimension, c)[row], Machinery.BoxesNear(lands, one.Dimension, one.Body.X), x, y, dt);

    /// <summary>What is under something that flies: the ground, or water, or as far down as it looks.</summary>
    private (int Row, bool IsWet) Under(Beast one)
    {
        var (column, from) = (lands.At(one.Dimension, one.Body.Column), (int)Math.Ceiling(one.Body.Feet - 0.01));
        for (var row = from; row < from + Looks; row++)
        {
            if (column[row] == Tile.Water) return (row, true);
            if (column[row].IsSolid()) return (row, false);
        }
        return (from + Looks, false);
    }
}
