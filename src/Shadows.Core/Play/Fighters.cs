using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>
/// How anyone on two legs who isn't a player gets about and fights: up and down ladders, over what is in the way or through it, and
/// with a sword or a bow. What they do it for is up to whoever sent them (<see cref="Bandits"/>, <see cref="Haunts"/>).
/// </summary>
internal sealed class Fighters(Lands lands, ClaimBook claims, Missiles missiles, Random random, ChestBook chests)
{
    private const double ArrowSpeed = 30, BetweenArrows = 1.7;
    private const double Reach = 3.4, BetweenBlows = 0.85, Winds = 0.18;

    /// <summary>A blow takes a moment to land, and whoever it was meant for may not be there any more.</summary>
    public static void Connect(Beast one, Duty duty, Journey? prey, double dt)
    {
        if (duty.Strikes is not { } left) return;
        duty.Strikes = left - dt;
        if (duty.Strikes > 0) return;
        duty.Strikes = null;
        if (prey is null) return;
        var dx = Land.Between(one.Body.X, prey.Body.X);
        if (Math.Abs(dx) < Reach + 0.4 && Math.Abs(prey.Body.Waist - one.Body.Waist) < 3) prey.Hurt(one.Harm, dx < 0 ? -1 : 1, Foe.Of(one));
    }

    /// <summary>One tick of a fight with somebody they can get at, or are on their way to.</summary>
    public void Fight(Beast one, Duty duty, Journey prey, double dt)
    {
        var body = one.Body;
        var (dx, dy) = (Land.Between(body.X, prey.Body.X), prey.Body.Waist - body.Waist);
        var way = dx < 0 ? -1 : 1;
        var isClear = IsClear(one.Dimension, (body.X, body.Eyes), (body.X + dx, prey.Body.Waist));
        if (one.Kind == BeastKind.BanditArcher)
        {
            if (isClear && Math.Abs(dx) > 3)
            {
                one.Way = way;
                if (duty.Reload <= 0)
                {
                    (duty.Reload, one.SinceSwing) = (BetweenArrows, 0);
                    var speed = Math.Min(ArrowSpeed, 10 + Math.Abs(dx) * 2);
                    // A little off now and then, or there would be no getting away from one.
                    missiles.Launch(MissileKind.Arrow, one.Dimension, body.X + way * 0.9, body.Eyes, way * speed, Missiles.Aim(dx, prey.Body.Waist - body.Eyes, speed) + (random.NextDouble() - 0.5) * 3, one.Harm, Foe.Of(one));
                }
                // One on a tower stays there. One in the open keeps their distance.
                var back = duty.Post is null && Math.Abs(dx) < 9 ? -way : duty.Post is null && Math.Abs(dx) > 22 ? way : 0;
                Step(one, back, back != 0, false, false, dt, way);
                return;
            }
            if (duty.Post is not null)
            {
                Step(one, 0, false, false, false, dt, way);
                return;
            }
        }
        if (Math.Abs(dx) < Reach && Math.Abs(dy) < 2.8 && isClear)
        {
            if (duty.Reload <= 0) (duty.Reload, duty.Strikes, one.SinceSwing) = (BetweenBlows, Winds, 0);
            // At arm's length, and not all in the same place.
            var (off, keeps) = (Math.Abs(dx), 1.9 + 0.4 * (one.Id % 3));
            Step(one, off < keeps - 0.3 ? -0.6f * way : off > keeps + 0.3 ? way : 0, false, false, false, dt, way);
            return;
        }
        Walk(one, duty, new Spot((int)Math.Floor(body.X + dx), (int)prey.Body.Feet - 1), dt, true);
    }

    /// <summary>One tick on the way to somewhere, by whatever ladder there is, and through whatever can be broken.</summary>
    public void Walk(Beast one, Duty duty, Spot to, double dt, bool isHurried)
    {
        var body = one.Body;
        var (dx, dy) = (Land.Between(body.X, to.X + 0.5), to.Row + 1 - body.Feet);
        var isOnLadder = lands.At(one.Dimension, body.Column) is var column && (column[(int)body.Waist] == Tile.Ladder || column[(int)Math.Floor(body.Feet + 0.4)] == Tile.Ladder);
        // Somewhere above or below, and not somewhere that a hill leads to.
        if (Math.Abs(dy) > 3.5 && (Math.Abs(dx) < 14 || isOnLadder))
        {
            if ((duty.Thinks -= dt) <= 0 || duty.Ladder is null) (duty.Ladder, duty.Thinks) = (LadderNear(one, dy > 0), 1.5);
            if (duty.Ladder is { } ladder)
            {
                var off = Land.Between(body.X, ladder + 0.5);
                if (Math.Abs(off) < 0.6) Step(one, 0, false, dy < 0, dy > 0, dt);
                else Step(one, Math.Sign(off), isHurried && Math.Abs(off) > 2, !body.Grounded && isOnLadder, false, dt);
                return;
            }
        }
        else duty.Ladder = null;
        var way = Math.Abs(dx) < 0.7 ? 0 : Math.Sign(dx);
        // Up against something, or right over what they are after with a floor in between.
        var isBlocked = one.Pushing && Math.Abs(body.SpeedX) < 0.5 && (way != 0 || dy > 3.5);
        duty.Stuck = isBlocked ? duty.Stuck + dt : Math.Max(0, duty.Stuck - 2 * dt);
        // They try to jump it first. Whoever is breaking through keeps their feet on the ground, and keeps at the same square.
        var wall = duty.Stuck > 0.9 ? Hinders(one, to, way) : null;
        Step(one, way, isHurried, wall is null && (isBlocked && way != 0 || dy < -3 && Math.Abs(dx) < 5 || body.SpeedY < 0), false, dt);
        one.Pushing = way != 0 || dy > 3.5;
        if (wall is { } through)
        {
            if (!body.Grounded) return;
            if (way == 0) duty.WentDown ??= new Spot(body.Column, through.Row);
            Break(one, duty, through, dt);
        }
        else if (duty.Stuck > 1.2 && body.Grounded && claims.At(one.Dimension, body.Column + 2 * way) is null)
        {
            // Out in the wild a cliff is only a matter of trying harder.
            body.Knock(way * 6, -Math.Min(44, 22 + 6 * duty.Stuck));
            duty.Stuck += 0.5;
        }
    }

    /// <summary>What there is to break through on the way to somewhere, if it can be broken: whoever holds the land, that is only so in a hardcore world.</summary>
    private Spot? Hinders(Beast one, Spot to, int way)
    {
        if (claims.Mode != Mode.Hardcore || one.Duty?.Raid is null) return null;
        var (body, half) = (one.Body, one.Body.Build.HalfWidth);
        var (x, feet) = ((int)Math.Floor(body.X + way * (half + 0.5)), (int)Math.Ceiling(body.Feet - 0.01));
        // Down, everything that they are standing on. Along, at head height first, or they would only make a step for themselves.
        Spot[] squares = way == 0 ? [new((int)Math.Floor(body.X), feet), new((int)Math.Floor(body.X - half + 0.01), feet), new((int)Math.Floor(body.X + half - 0.01), feet)] : [new(x, feet - 2), new(x, feet - 1), new(x, feet - 3)];
        foreach (var at in squares)
            if (claims.At(one.Dimension, at.X) is { IsCommon: false } && lands.At(one.Dimension, at.X) is var column && column[at.Row].IsSolid() && IsBreakable(column, at.Row)) return at;
        return null;
    }

    private static bool IsBreakable(Column column, int row) => column[row] is var tile && tile != Tile.ClaimStone && !tile.IsBench() && !column.IsCarried(row) && tile.DigTime() is not null;

    private void Break(Beast one, Duty duty, Spot wall, double dt)
    {
        if (duty.Breaking != wall) (duty.Breaking, duty.Broken) = (wall, 0);
        if (duty.Reload <= 0) (duty.Reload, one.SinceSwing) = (0.5, 0);
        // They are as slow about it as anybody else with poor tools who digs up what is somebody else's. What the walls are made of is what counts.
        var takes = lands.At(one.Dimension, wall.X)[wall.Row].DigTime() is { } time ? time * ClaimBook.SiegeSlowness / (one.IsCorrupted ? 1.5 : 1) : double.PositiveInfinity;
        if ((duty.Broken += dt) < takes) return;
        duty.Breaking = null;
        var tile = lands.At(one.Dimension, wall.X)[wall.Row];
        if (tile.IsChest())
        {
            duty.Loot.AddRange(chests.Break(one.Dimension, wall.X, wall.Row, tile));
            if (tile.OtherHalf() is { } off && lands.At(one.Dimension, wall.X + off)[wall.Row].OtherHalf() == -off) lands.Change(one.Dimension, wall.X + off, wall.Row, Tile.Chest);
        }
        lands.Change(one.Dimension, wall.X, wall.Row, Tile.Air);
    }

    private int? LadderNear(Beast one, bool isDown)
    {
        var (body, row) = (one.Body, (int)Math.Floor(one.Body.Feet + (isDown ? 0.4 : -1.5)));
        for (var off = 0; off < 40; off++)
        {
            if (lands.At(one.Dimension, body.Column + off)[row] == Tile.Ladder) return body.Column + off;
            if (off != 0 && lands.At(one.Dimension, body.Column - off)[row] == Tile.Ladder) return body.Column - off;
        }
        return null;
    }

    public void Step(Beast one, float walk, bool run, bool jump, bool down, double dt, int? facing = null)
    {
        one.Body.Step((x, row) => lands.At(one.Dimension, x)[row], Machinery.BoxesNear(lands, one.Dimension, one.Body.X), walk, run, jump || one.Body.Swimming, dt, down);
        if (facing is { } way) one.Body.Face(way);
    }

    /// <summary>Whether nothing solid is between two places.</summary>
    public bool IsClear(DimensionId id, (double X, double Row) from, (double X, double Row) to)
    {
        var (dx, dy) = (to.X - from.X, to.Row - from.Row);
        var steps = (int)Math.Ceiling(Math.Max(Math.Abs(dx), Math.Abs(dy)) * 1.5);
        for (var n = 1; n < steps; n++)
            if (lands.At(id, (int)Math.Floor(from.X + dx * n / steps))[(int)Math.Floor(from.Row + dy * n / steps)].IsSolid()) return false;
        return true;
    }
}
