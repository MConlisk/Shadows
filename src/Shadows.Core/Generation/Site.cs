using Shadows.Core.Dimensions;
using Shadows.Core.Worlds;

namespace Shadows.Core.Generation;

/// <summary>What somebody built before any player came. Sent and saved as a byte: add new ones at the end.</summary>
public enum SiteKind : byte
{
    /// <summary>Water that still stands where water once ran.</summary>
    Fountain,
    /// <summary>A few stones on end, and a way down between them.</summary>
    Shrine,
    Watchtower,
    /// <summary>A long way down on a cart, to what there was to dig for.</summary>
    Mine,
    /// <summary>A little of it above the ground, and all the rest under it.</summary>
    Fortress,
    /// <summary>Bandits live here.</summary>
    Hold,
    /// <summary>A keep of black glass raised in the bottom fold by whatever held the dark before anyone came.</summary>
    DemonFortress,
    /// <summary>The halls of the kingdom of chaos, under the bottom fold of the dimension where the darkness lives.</summary>
    KingdomOfChaos,
    /// <summary>Where the throne of darkness stands, in that same fold, in a lot of its own.</summary>
    ThroneOfDarkness,
}

/// <summary>
/// A ruin, or a stronghold of bandits. Like the town it is part of the land and not something anybody did, so it is the same
/// for everyone and there is nothing to save or send but what has become of it since.
///
/// It is whole, as claimed land is: no border between two dimensions ever falls inside one, so whoever comes to it through
/// shadow comes to the outside of it (<see cref="ClaimBook.Cuts"/>). It stands in one dimension and casts no echo.
/// </summary>
public sealed class Site
{
    private const int Headroom = 34, Footing = 5;

    private readonly Lazy<Drawing> _drawing;
    private readonly Lazy<int[]> _ground;
    private readonly Lazy<Spot[]> _traps;
    private readonly Lazy<(Spot At, Post Post)[]> _posts;
    private readonly Tile _vein;

    internal Site(SiteKind kind, DimensionId dimension, int first, int level, Tile vein, Func<Drawing> draw, Dice dead, Func<int, int> natural)
    {
        (Kind, Dimension, First, Level, _vein) = (kind, dimension, Land.Around(first), level, vein);
        _drawing = new(draw);
        _ground = new(() => Levelled(_drawing.Value.Yard, natural));
        _traps = new(() => [.. _drawing.Value.Sketch.FindAll(Tiles.IsTrap).Select(Placed)]);
        _posts = new(() => [.. (IsHold ? _drawing.Value.Sketch.Posts : Blueprints.Haunt(Kind, _drawing.Value, dead)).Select(p => (OnGround(Placed(p.At)), p.Post))]);
    }

    public SiteKind Kind { get; }
    public DimensionId Dimension { get; }
    /// <summary>The column furthest west, and how many there are.</summary>
    public int First { get; }
    public int Wide => Blueprints.WideOf(Kind);
    /// <summary>The row of the ground at the door.</summary>
    public int Level { get; }

    /// <summary>Which one it is, of all there are.</summary>
    public (DimensionId Id, int First) Key => (Dimension, First);

    public bool IsHold => Kind == SiteKind.Hold;

    /// <summary>It was built under the bottom fold, in an island of obsidian, and the land above it is left as it was.</summary>
    public bool IsUnder => Kind is SiteKind.DemonFortress or SiteKind.KingdomOfChaos or SiteKind.ThroneOfDarkness;

    /// <summary>It goes a long way down, and things have moved in. So does every keep under the bottom fold.</summary>
    public bool IsDeep => IsUnder || Kind is SiteKind.Mine or SiteKind.Fortress;

    /// <summary>The column in front of the way in.</summary>
    public int Door => Land.Around(First + _drawing.Value.Door);

    public int Middle => Land.Around(First + Wide / 2);

    /// <summary>What there is in it to find, and how much that is worth: 0 for hardly anything, up to 3.</summary>
    internal IEnumerable<(Spot At, int Worth)> Chests => _drawing.Value.Sketch.Chests.Select(c => (Placed(c.At), c.Worth));

    /// <summary>Every trap that was built into it.</summary>
    internal IReadOnlyList<Spot> Traps => _traps.Value;

    /// <summary>Where whoever is there to guard it stands. In a hold that is the bandits, and in a ruin the dead, who only get up once the corruption has it.</summary>
    internal IReadOnlyList<(Spot At, Post Post)> Posts => _posts.Value;

    /// <summary>Every square that track runs through, in order.</summary>
    internal IEnumerable<Spot> Track => _drawing.Value.Sketch.Track.Select(Placed);

    /// <summary>The columns of it that have a button, from the top of it down.</summary>
    internal IEnumerable<int> Stops => _drawing.Value.Sketch.Stops.Select(c => Placed(new(c, 0)).X);

    /// <summary>Whether a column is part of it, however far up or down.</summary>
    public bool Covers(int x) => Land.Around(x - First) < Wide;

    public bool IsNear(int x, int within) => Land.Around(x - First + within) < Wide + 2 * within;

    /// <summary>The row of the top of what was built, and the row of the bottom.</summary>
    public int Top => Level + _drawing.Value.Sketch.Top;
    public int Bottom => Level + _drawing.Value.Sketch.Bottom;

    /// <summary>Whether this stands at a row: a keep under the bottom fold only at its own depth, and anything else at every row.</summary>
    public bool IsAtDepth(int row, int within = 0) => !IsUnder || row >= Top - within && row <= Bottom + within;

    /// <summary>Whether somebody at a square is near it. A keep under the bottom fold is only near to somebody at its own depth.</summary>
    public bool IsNear(int x, int row, int within) => IsNear(x, within) && IsAtDepth(row, within);

    /// <summary>What was put in a square when it was built, or null if that is still as the land made it.</summary>
    internal Tile? this[Spot at] => _drawing.Value.Sketch[Land.Around(at.X - First), at.Row - Level]?.Tile is { } tile ? Made(tile) : null;

    /// <summary>Whether a square is in one of its rooms.</summary>
    internal bool IsInside(Spot at) => Covers(at.X) && _drawing.Value.Sketch[Land.Around(at.X - First), at.Row - Level] is { IsRoom: true };

    /// <summary>Where the ground is in a column that was levelled for it, or null for one that wasn't, or for one under the bottom fold.</summary>
    internal int? GroundAt(int x) => IsUnder ? null : Within(x) is { } c ? _ground.Value[c] : null;

    /// <summary>Which column of the levelled yard a column is, if it is in it.</summary>
    private int? Within(int x)
    {
        var c = Land.Around(x - First) - _drawing.Value.Yard.First;
        return c >= 0 && c < _drawing.Value.Yard.Wide ? c : null;
    }

    /// <summary>Builds as much of it as there is in a freshly made column.</summary>
    internal void Lay(Column column)
    {
        if (IsUnder && Within(column.X) is { } at)
        {
            // Cut the top of the island level for the yard, and carry it down in rock so the keep stands in the island.
            var ground = _ground.Value[at];
            for (var row = ground - 1; row > 0 && column[row].IsSolid(); row--) column.Set(row, Tile.Air);
            for (var row = ground - Headroom; row < ground; row++) column.Set(row, Tile.Air);
            var bottom = Math.Max(ground, Level + _drawing.Value.Sketch.Bottom);
            for (var row = ground; row <= bottom; row++)
                if (row < ground + Footing || !column[row].IsSolid()) column.Set(row, row < ground + Footing ? Tile.Obsidian : Tile.Deepstone);
            for (var row = bottom + 1; row < Column.Height - 6 && !column[row].IsSolid(); row++) column.Set(row, Tile.Deepstone);
        }
        else if (!IsUnder && GroundAt(column.X) is { } ground)
        {
            // The same as is on top of it here already.
            var country = Country.Of(column.Ground.Biome);
            var (cover, earthy) = (country.Cover, country.Earthy);
            for (var row = Math.Min(ground, column.Surface) - Headroom; row < ground; row++) column.Set(row, Tile.Air);
            for (var row = ground; row < Math.Max(ground, column.Surface) + Footing; row++)
                if (row < ground + Footing || column[row].IsOpen()) column.Set(row, row == ground ? cover : row < ground + Footing - 2 ? earthy : Tile.Stone);
            (column.Surface, column.TreeKind) = (ground, Town.NoTree);
        }
        var (sketch, c) = (_drawing.Value.Sketch, Land.Around(column.X - First));
        for (var r = sketch.Top; r <= sketch.Bottom; r++)
        {
            if (Level + r is <= 0 or >= Column.Height - 6 || sketch[c, r] is not var (tile, isRoom)) continue;
            column.Set(Level + r, Made(tile));
            if (isRoom) column.SetIndoors(Level + r);
        }
    }

    /// <summary>What something in the drawing really is here: every mine was dug for something else.</summary>
    private Tile Made(Tile drawn) => drawn == Blueprints.Vein ? _vein : drawn;

    private Spot Placed(Spot at) => new(Land.Around(First + _drawing.Value.Sketch.Turned(at.X)), Level + at.Row);

    /// <summary>Out of doors, where nothing was drawn, somebody stands on whatever the ground is there. Their shoulders have to fit too.</summary>
    private Spot OnGround(Spot at)
    {
        if (this[at] is not null) return at;
        var ground = int.MaxValue;
        for (var x = at.X - 1; x <= at.X + 1; x++) ground = Math.Min(ground, GroundAt(x) ?? Level);
        return at with { Row = ground - 1 };
    }

    /// <summary>Level all the way, but for a slope at each end that meets the land outside.</summary>
    private int[] Levelled((int First, int Wide) yard, Func<int, int> natural)
    {
        var ground = new int[yard.Wide];
        Array.Fill(ground, Level);
        var (west, east) = (natural(First + yard.First - 1), natural(First + yard.First + yard.Wide));
        for (var n = 0; n < Blueprints.Apron; n++)
        {
            var share = (n + 1) / (Blueprints.Apron + 1f);
            ground[n] = (int)MathF.Round(west + (Level - west) * share);
            ground[^(n + 1)] = (int)MathF.Round(east + (Level - east) * share);
        }
        return ground;
    }
}

/// <summary>
/// Where every <see cref="Site"/> is. A dimension is divided into lots, and there is one in some of them. What is in a lot
/// is a matter of chance, but always the same chance, so there is nothing here but what somebody has asked after already.
///
/// There is nothing much near the town, and no bandits at all. Further out they keep together: in one part of shadow there
/// are hardly any, and in another there are some wherever anybody goes.
/// </summary>
public sealed class Sites(Land land)
{
    /// <summary>Columns to a lot. One of them has to be room enough for the longest mine there is.</summary>
    private const int Lot = 512;
    private const int Lots = Land.Width / Lot;
    /// <summary>How many places are looked at in a lot, for the one where the ground is most level.</summary>
    private const int Tries = 5;
    /// <summary>How likely there is to be a ruin in a lot.</summary>
    private const float Ruined = 0.16f;
    /// <summary>How likely there is to be a hold in a dimension, in most of shadow and in the parts of it that belong to bandits. How much of it does.</summary>
    private const float Few = 0.008f, Many = 0.32f, Lawless = 0.25f;
    /// <summary>How likely there is to be a demon fortress in a lot of the bottom fold that has nothing else in it.</summary>
    private const float Fortressed = 0.14f;
    /// <summary>Clicks from the town that no bandit comes any nearer than.</summary>
    public const int Peaceful = 4;
    private const int Remembered = 4096;
    /// <summary>Clicks from the town that it can still be seen from, one way or another.</summary>
    private const int Echoes = 5;

    // Out of a hundred, and how many clicks from the town there has to be before there are any.
    private static readonly (SiteKind Kind, int Share, int From)[] Ruins =
        [(SiteKind.Fountain, 28, 0), (SiteKind.Shrine, 25, 1), (SiteKind.Watchtower, 22, 2), (SiteKind.Mine, 14, 3), (SiteKind.Fortress, 11, 5)];
    private static readonly SiteKind[] BottomKinds = [SiteKind.KingdomOfChaos, SiteKind.ThroneOfDarkness];

    private readonly Dictionary<DimensionId, Site[]> _known = [];

    /// <summary>Every one there is in a dimension.</summary>
    public IReadOnlyList<Site> In(DimensionId id)
    {
        if (_known.TryGetValue(id, out var sites)) return sites;
        if (_known.Count >= Remembered) _known.Clear();
        return _known[id] = [.. Find(id)];
    }

    /// <summary>The one that a column is part of.</summary>
    public Site? At(DimensionId id, int x)
    {
        foreach (var site in In(id)) if (site.Covers(x)) return site;
        return null;
    }

    /// <summary>The same place again, if there is one there.</summary>
    internal Site? Of((DimensionId Id, int First) key) => In(key.Id).FirstOrDefault(s => s.First == key.First);

    /// <summary>Every dimension that is no more than one click from another, and that one before the rest.</summary>
    internal static IEnumerable<DimensionId> Beside(DimensionId id)
    {
        yield return id;
        for (var d = 0; d < DimensionId.Dials; d++)
        {
            yield return id.Turn((Dial)d, 1);
            yield return id.Turn((Dial)d, -1);
        }
    }

    /// <summary>
    /// The hold in a dimension, if there is one, without the work of finding out about anything else there. Most have none,
    /// and that takes no time at all, so it is a way to look through thousands of them.
    /// </summary>
    internal Site? HoldIn(DimensionId id)
    {
        if (_known.TryGetValue(id, out var sites)) return Array.Find(sites, s => s.IsHold);
        return !land.IsWild && HoldLotOf(id) is { } lot ? Settle(land.Survey(id), SiteKind.Hold, lot, new Dice(land.Seed, id, lot)) : null;
    }

    /// <summary>
    /// Every dimension from two to three clicks from another, there being a couple of thousand, each no more than once.
    /// Where it starts and what comes after what is as good as any other way of doing it.
    /// </summary>
    /// <param name="roll">Two of these alike give the same order.</param>
    internal static IEnumerable<DimensionId> FurtherFrom(DimensionId id, int roll)
    {
        // A prime that doesn't go into how many there are comes to every one of them once, and not to any after one much like it.
        const int step = 977;
        var at = (int)((uint)roll % (uint)Turns.Length);
        for (var n = 0; n < Turns.Length; n++, at = (at + step) % Turns.Length)
        {
            var there = id;
            foreach (var (dial, clicks) in Turns[at]) there = there.Turn(dial, clicks);
            yield return there;
        }
    }

    /// <summary>Every way there is to turn two or three clicks altogether, on one dial or more, and end up that far off.</summary>
    private static readonly (Dial Dial, int Clicks)[][] Turns = [.. TurnsFrom(0, 3).Where(t => t.Sum(c => Math.Abs(c.Clicks)) >= 2)];

    private static IEnumerable<(Dial Dial, int Clicks)[]> TurnsFrom(int first, int most)
    {
        yield return [];
        for (var d = first; d < DimensionId.Dials; d++)
            for (var clicks = -most; clicks <= most; clicks++)
                if (clicks != 0) foreach (var more in TurnsFrom(d + 1, most - Math.Abs(clicks))) yield return [((Dial)d, clicks), .. more];
    }

    /// <summary>Somewhere of a kind that is a few clicks away, for a map to lead to. Null if none turns up.</summary>
    public Site? Somewhere(DimensionId from, int nearest, int furthest, Func<Site, bool> isWanted, int what)
    {
        var dice = new Dice(land.Seed, from, 9000 + what);
        for (var n = 0; n < 160; n++)
        {
            var id = from;
            for (var clicks = dice.Between(nearest, furthest); clicks > 0; clicks--) id = id.Turn((Dial)dice.Next(DimensionId.Dials), dice.Chance(0.5f) ? 1 : -1);
            if (In(id).FirstOrDefault(isWanted) is { } found) return found;
        }
        return null;
    }

    private IEnumerable<Site> Find(DimensionId id)
    {
        if (land.IsWild) yield break;
        var taken = new HashSet<int>();
        if (!IsRazed(id))
        {
            var (far, hold) = (id.ClicksTo(Town.Dimension), HoldLotOf(id));
            Survey? survey = null;
            for (var lot = 0; lot < Lots; lot++)
            {
                var dice = new Dice(land.Seed, id, lot);
                if (lot != hold && !dice.Chance(Ruined)) continue;
                var kind = lot == hold ? SiteKind.Hold : Which(dice.Next(100), far);
                if (Settle(survey ??= land.Survey(id), kind, lot, dice) is { } site)
                {
                    taken.Add(LotOf(site));
                    yield return site;
                }
            }
        }
        foreach (var site in FindDeep(id, taken)) yield return site;
    }

    private static int LotOf(Site site) => Land.Around(site.First) / Lot;

    /// <summary>
    /// The keeps under the bottom fold. Each has a lot of its own, with nothing above it, and the kingdom and its throne are
    /// only in the dimension the heart of the darkness is in.
    /// </summary>
    private IEnumerable<Site> FindDeep(DimensionId id, HashSet<int> claimed)
    {
        var survey = land.Survey(id);
        if (id == DimensionId.Bottom)
        {
            var dice = new Dice(land.Seed, id, 3 * Lots);
            var start = dice.Next(Lots);
            foreach (var kind in BottomKinds)
            {
                if (SettleDeep(survey, kind, start, claimed, Lots) is { } site)
                {
                    claimed.Add(LotOf(site));
                    yield return site;
                }
            }
        }
        for (var lot = 0; lot < Lots; lot++)
        {
            if (claimed.Contains(lot)) continue;
            var dice = new Dice(land.Seed, id, 4 * Lots + lot);
            if (!dice.Chance(id == DimensionId.Bottom ? Fortressed * 1.5f : Fortressed)) continue;
            if (SettleDeep(survey, SiteKind.DemonFortress, lot, claimed, 1) is { } site)
            {
                claimed.Add(lot);
                yield return site;
            }
        }
    }

    /// <summary>
    /// Looks for a long enough stretch of island in the bottom fold, level enough to build on. The kingdom and the throne try
    /// every lot from the one chosen for them, and so there is always one; a demon fortress has only its own.
    /// </summary>
    private Site? SettleDeep(Survey survey, SiteKind kind, int fromLot, HashSet<int> taken, int lotsToTry)
    {
        var wide = Blueprints.WideOf(kind);
        (int Steep, int First, int Level, int Lot)? best = null;
        for (var n = 0; n < lotsToTry; n++)
        {
            var lot = (fromLot + n) % Lots;
            if (taken.Contains(lot)) continue;
            var place = new Dice(land.Seed, survey.Id, 5 * Lots + (int)kind * Lots + lot);
            for (var t = 0; t < Tries; t++)
            {
                var first = lot * Lot + 4 + place.Next(Lot - wide - 8);
                List<int> tops = [];
                for (var c = 0; c < wide; c += 4)
                {
                    if (land.IslandTop(survey, first + Math.Min(c, wide - 1)) is not { } top) { tops.Clear(); break; }
                    tops.Add(top);
                }
                if (tops.Count == 0) continue;
                tops.Sort();
                var steep = tops[^1] - tops[0];
                var westEdge = land.IslandTop(survey, first - 1) ?? tops[tops.Count / 2];
                var eastEdge = land.IslandTop(survey, first + wide) ?? tops[tops.Count / 2];
                var level = (int)MathF.Round((westEdge + eastEdge) / 2f);
                // The ground at each end meets the island in a slope that has to be climbed to get in.
                if (steep > 60 || ApronStep(westEdge, eastEdge, level) > 3 || steep >= (best?.Steep ?? int.MaxValue)) continue;
                best = (steep, first, level, lot);
                if (steep <= 6) break;
            }
            if (best is { Steep: <= 6 }) break;
        }
        if (best is not var (_, west, ground, at)) return null;
        Drawing Draw() => Blueprints.Of(kind, new Dice(land.Seed, survey.Id, 7 * Lots + (int)kind * Lots + at));
        var dead = new Dice(land.Seed, survey.Id, 9 * Lots + (int)kind * Lots + at);
        return new Site(kind, survey.Id, west, ground, Tile.Crystal, Draw, dead, x => land.IslandTop(survey, x) ?? ground);

        // The biggest rise or fall between two columns at either end of the levelled yard.
        static int ApronStep(int west, int east, int level)
        {
            var (most, previous) = (0, west);
            for (var n = 0; n < Blueprints.Apron; n++)
            {
                var at = (int)MathF.Round(west + (level - west) * ((n + 1) / (Blueprints.Apron + 1f)));
                (most, previous) = (Math.Max(most, Math.Abs(at - previous)), at);
            }
            most = Math.Max(most, Math.Abs(level - previous));
            previous = east;
            for (var n = 0; n < Blueprints.Apron; n++)
            {
                var at = (int)MathF.Round(east + (level - east) * ((n + 1) / (Blueprints.Apron + 1f)));
                (most, previous) = (Math.Max(most, Math.Abs(at - previous)), at);
            }
            return Math.Max(most, Math.Abs(level - previous));
        }
    }

    /// <summary>The darkness leaves nothing standing where it lives.</summary>
    private static bool IsRazed(DimensionId id) => id.ClicksTo(DimensionId.Bottom) <= 1;

    /// <summary>The lot that bandits would build in, if there are any in a dimension.</summary>
    private int? HoldLotOf(DimensionId id)
    {
        if (IsRazed(id)) return null;
        var dice = new Dice(land.Seed, id, -1);
        return dice.Chance(id.ClicksTo(Town.Dimension) < Peaceful ? 0 : IsLawless(id) ? Many : Few) ? dice.Next(Lots) : null;
    }

    private static SiteKind Which(int roll, int far)
    {
        foreach (var (kind, share, from) in Ruins)
            if ((roll -= share) < 0) return far >= from ? kind : SiteKind.Fountain;
        return SiteKind.Fountain;
    }

    /// <summary>Whether a part of shadow belongs to bandits. Each is four notches of every dial, so that there are some on all sides of whoever is in the middle of one.</summary>
    private bool IsLawless(DimensionId id)
    {
        var part = 0;
        for (var d = 0; d < DimensionId.Dials; d++) part = part * 4 + (id[(Dial)d] + 2) % DimensionId.Notches / 4;
        return Noise.Unit(land.Seed, part, 0, 802) < Lawless;
    }

    /// <summary>Looks for level, dry ground in a lot. If there is none, nobody ever built there.</summary>
    private Site? Settle(Survey survey, SiteKind kind, int lot, Dice dice)
    {
        var (wide, dry) = (Blueprints.WideOf(kind), (int)survey.SeaRow - 3);
        // Everything about how it is built is drawn from chance of its own, so that it can wait until somebody is near.
        Drawing Draw() => Blueprints.Of(kind, new Dice(land.Seed, survey.Id, Lots + lot));
        var drawing = kind == SiteKind.Mine ? Draw() : null;
        var (yard, most) = (drawing?.Yard ?? (0, wide), kind switch { SiteKind.Fountain => 7, SiteKind.Shrine or SiteKind.Watchtower or SiteKind.Mine => 11, _ => 26 });
        (int Steep, int First, int Level)? best = null;
        for (var n = 0; n < Tries; n++)
        {
            var first = lot * Lot + 4 + dice.Next(Lot - wide - 8);
            if (survey.Id.ClicksTo(Town.Dimension) <= Echoes && land.Town.IsNear(first + wide / 2, wide / 2 + 60)) continue;
            var rows = new int[yard.Wide / 4 + 1];
            for (var c = 0; c < rows.Length; c++) rows[c] = land.SurfaceRow(survey, first + yard.First + Math.Min(c * 4, yard.Wide - 1));
            Array.Sort(rows);
            var (steep, level) = (rows[^1] - rows[0], rows[rows.Length / 2]);
            if (steep > most || rows[^1] >= dry || steep >= (best?.Steep ?? int.MaxValue) || (drawing is not null && !IsUnder(drawing, first, level))) continue;
            best = (steep, first, level);
        }
        if (best is not var (_, west, ground)) return null;
        var vein = (dice.Next(10) + survey.Id.ClicksTo(Town.Dimension) / 8) switch { < 4 => Tile.Silver, < 9 => Tile.Gold, _ => Tile.Crystal };
        return new Site(kind, survey.Id, west, ground, vein, () => drawing ?? Draw(), new Dice(land.Seed, survey.Id, 2 * Lots + lot), x => land.SurfaceRow(survey, x));

        // A tunnel has to have the land over it, or it would come out in a valley.
        bool IsUnder(Drawing mine, int first, int level)
        {
            var sketch = mine.Sketch;
            for (var c = 0; c < wide; c += 6)
            {
                if (c >= mine.Yard.First - 10 && c < mine.Yard.First + mine.Yard.Wide + 10) continue;
                var top = sketch.Top;
                while (top < sketch.Bottom && sketch[c, top] is null) top++;
                if (top < sketch.Bottom && land.SurfaceRow(survey, first + c) > level + top - 2) return false;
            }
            return true;
        }
    }
}
