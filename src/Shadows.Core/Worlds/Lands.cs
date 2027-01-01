using Shadows.Core.Dimensions;
using Shadows.Core.Generation;

namespace Shadows.Core.Worlds;

/// <summary>
/// Every dimension as it stands now: land made on demand, bare if it has been laid waste, with whatever ruins there are on it, its ore turned if the corruption has that, then the echoes of what is
/// built nearby in shadow, then what is left of anything here that has worn down, then what people have really done here, and then whatever machines are at rest on it. Each layer covers the one before.
/// </summary>
public sealed class Lands
{
    /// <summary>How many clicks away something built can still be told from the land.</summary>
    public const int EchoReach = Sight.Reach;

    /// <summary>Columns kept ready. Enough for one player with room to spare; a server wants more.</summary>
    public const int Roomy = 6000;

    private readonly Land _land;
    private readonly EditBook _edits;
    private readonly ClaimBook _claims;
    private readonly int _roomy;
    private readonly Dictionary<(DimensionId Id, int X), Entry> _columns = [];
    private readonly Dictionary<DimensionId, Survey> _surveys = [];
    private readonly Dictionary<DimensionId, IReadOnlyList<Building>> _buildings = [];
    private readonly Dictionary<DimensionId, Layout> _layouts = [];
    private long _clock;

    private sealed class Entry(Column natural)
    {
        /// <summary>As the generator made it. Slow to make, so it is kept when only the layers above change.</summary>
        public Column Natural { get; } = natural;
        public Column? Now { get; set; }
        public long LastSeen { get; set; }
        /// <summary>Whether the corruption has the ore in it, whether it is laid waste, and as of when.</summary>
        public (bool IsTurned, bool IsBare) Blight { get; set; }
        public int BlightAsOf { get; set; } = -1;
    }

    public Lands(Land land, EditBook edits, ClaimBook claims, int roomy = Roomy)
    {
        (_land, _edits, _claims, _roomy) = (land, edits, claims, roomy);
        claims.Reserve(land.Town.Plot);
        claims.Sites = Sites = new SiteBook(land);
        Blight = new Blight(land);
        // Claimed land shuts echoes out, so what is there changes when it is claimed and when it is let go.
        claims.Changed += (_, land) => Refresh(land.First, land.Wide, id => id == land.Dimension);
    }

    /// <summary>Raised with every square anyone changes.</summary>
    public event Action<DimensionId, int, int, Tile>? Changed;

    /// <summary>Raised with every change to what is on a wall.</summary>
    public event Action<DimensionId, int, int, Fitting>? Fitted;

    /// <summary>Raised when a machine is built, or has a block more or less. Not when it moves.</summary>
    internal event Action<Machine>? Built;

    /// <summary>Raised when the last of a machine is taken down.</summary>
    internal event Action<Machine>? Dismantled;

    /// <summary>Raised when so much of a dimension has changed at once that whoever knows of it has to be told all of it again.</summary>
    internal event Action<DimensionId>? Overhauled;

    public Town Town => _land.Town;

    /// <summary>The ruins, and the strongholds of bandits.</summary>
    public SiteBook Sites { get; }

    /// <summary>What the land is made from, and everything else that is left to chance.</summary>
    public ulong Seed => _land.Seed;

    /// <summary>The corruption, and which land it is on.</summary>
    public Blight Blight { get; }

    public MachineBook Machines { get; } = new();

    /// <summary>Whether the corruption has a ruin, or a hold: whether it does any harm to be in the middle of it. If so then all of it is black, and so is whoever is in there.</summary>
    public bool HasGone(Site site) => Blight.HarmAt(site.Dimension, site.Middle) > 0;

    public Column At(DimensionId id, int x)
    {
        x = Land.Around(x);
        if (!_columns.TryGetValue((id, x), out var entry))
        {
            if (_columns.Count >= _roomy) Forget();
            _columns[(id, x)] = entry = new Entry(_land.Raise(SurveyOf(id), x));
        }
        entry.LastSeen = ++_clock;
        if (entry.BlightAsOf != Blight.Changes || entry.Now is null)
        {
            var blight = (Blight.Has(id, Dial.Ore, x), Blight.IsBare(x));
            if (blight != entry.Blight) entry.Now = null;
            (entry.Blight, entry.BlightAsOf) = (blight, Blight.Changes);
        }
        return entry.Now ??= Compose(entry.Natural, entry.Blight.IsTurned, entry.Blight.IsBare);
    }

    public void Change(DimensionId id, int x, int row, Tile tile)
    {
        var before = BuildingsIn(id).Where(b => b.Reaches(x)).ToArray();
        _edits.Record(id, x, row, tile);
        _buildings.Remove(id);
        Refresh(x, 1, d => d == id);
        foreach (var (west, wide) in before.Concat(BuildingsIn(id).Where(b => b.Reaches(x))).Select(b => b.Span).Distinct())
            Refresh(west, wide, d => d.ClicksTo(id) <= EchoReach);
        Changed?.Invoke(id, Land.Around(x), row, tile);
    }

    /// <summary>How the parts in one dimension hang together.</summary>
    public Layout LayoutOf(DimensionId id)
    {
        if (!_layouts.TryGetValue(id, out var layout)) _layouts[id] = layout = new Layout(_edits, id);
        return layout;
    }

    /// <summary>Changes what is on the wall of a square. None of that is any part of the land, so nothing has to be made again.</summary>
    public void Fit(DimensionId id, int x, int row, Fitting fitting)
    {
        x = Land.Around(x);
        var before = _edits.FittingAt(id, x, row);
        _edits.Fit(id, x, row, fitting);
        // A button that is pressed changes nothing about what it is wired to.
        if (before.Switch(false) != fitting.Switch(false)) _layouts.Remove(id);
        if (_columns.TryGetValue((id, x), out var entry)) entry.Now?.Fit(row, fitting);
        Fitted?.Invoke(id, x, row, fitting);
    }

    /// <summary>Sets a whole machine down at once, at rest, on the track or the rotator it is to run on.</summary>
    public Machine Build(MachineKind kind, DimensionId id, Spot at, IReadOnlyCollection<((int Dx, int Dy) Off, Tile Tile)> pieces, bool isUpright = false)
    {
        var layout = LayoutOf(id);
        var machine = Machine.From(Machines.NextNumber, kind, id, isUpright, new Motion(Track.Folded(at)), pieces);
        if (machine is null || layout.PartAt(at.X, at.Row) != Machine.PartFor(kind)) throw new ArgumentException("Nothing like that would hang together there.", nameof(pieces));
        foreach (var square in machine.Pieces.Keys.Select(p => machine.SquareOf(p, layout)))
            if (square.Row is < 1 or >= Column.Height || !At(id, square.X)[square.Row].IsOpen()) throw new ArgumentException($"There is something at {square} already.", nameof(at));
        Put(machine);
        Built?.Invoke(machine);
        return machine;
    }

    /// <summary>Puts a block on a machine, or builds a machine with this for its first block.</summary>
    internal Machine Join(DimensionId id, Joint joint, Tile tile)
    {
        var machine = joint.To;
        if (machine is null) Machines.Add(machine = new Machine(Machines.NextNumber, joint.Kind, id, joint.IsUpright, new Motion(Track.Folded(joint.At)), [(joint.Off, tile)]));
        else machine.Add(joint.Off, tile);
        Refresh(machine);
        Built?.Invoke(machine);
        return machine;
    }

    /// <summary>Takes a block off a machine. Returns that and everything else that came away with it.</summary>
    internal IReadOnlyList<((int Dx, int Dy) Off, Tile Tile)> Detach(Machine machine, (int Dx, int Dy) off)
    {
        // What it covers has to be seen again, so this is asked before there is less of it.
        Refresh(machine);
        var gone = machine.Take(off);
        if (machine.Pieces.Count > 0) Built?.Invoke(machine);
        else
        {
            Machines.Remove(machine.Number);
            Dismantled?.Invoke(machine);
        }
        return gone;
    }

    /// <summary>Has a machine be somewhere else, or going some other way.</summary>
    internal void Move(Machine machine, Motion to)
    {
        var wasShown = machine.IsShown;
        if (wasShown && !(to.IsSettled && to.At == machine.Motion.At && to.IsTurned == machine.Motion.IsTurned && to.Way == machine.Motion.Way)) Refresh(machine);
        machine.Motion = to;
        machine.Changes++;
        if (machine.IsShown) Refresh(machine);
    }

    /// <summary>Takes a host's or a save's word for a machine, in place of any that goes by the same number.</summary>
    internal void Put(Machine machine)
    {
        Remove(machine.Number);
        Machines.Add(machine);
        Refresh(machine);
    }

    internal void Remove(int number)
    {
        if (Machines[number] is not { } machine) return;
        Refresh(machine);
        Machines.Remove(number);
    }

    /// <summary>The block of a machine at rest in a square, if that is what fills it.</summary>
    internal (Machine Machine, (int Dx, int Dy) Off)? CarriedAt(DimensionId id, Spot at)
    {
        at = Track.Folded(at);
        var layout = LayoutOf(id);
        foreach (var machine in Machines.In(id))
            if (machine.IsShown)
                foreach (var off in machine.Pieces.Keys)
                    if (Track.Folded(machine.SquareOf(off, layout)) == at) return (machine, off);
        return null;
    }

    /// <summary>Takes in everything changed in one dimension at once, as bytes from a server. False if they aren't sound.</summary>
    public bool TryLoad(DimensionId id, ReadOnlySpan<byte> changes)
    {
        if (!_edits.TryUnpack(id, changes)) return false;
        Rework(id);
        return true;
    }

    /// <summary>Lets go of a dimension too far away to matter.</summary>
    public void Unload(DimensionId id)
    {
        foreach (var machine in Machines.In(id).ToArray()) Machines.Remove(machine.Number);
        _edits.Drop(id);
        Rework(id);
    }

    /// <summary>Makes a dimension again after a great deal of it has been changed at once.</summary>
    internal void Overhaul(DimensionId id)
    {
        Rework(id);
        Overhauled?.Invoke(id);
    }

    internal void Rework(DimensionId id)
    {
        _layouts.Remove(id);
        _buildings.Remove(id);
        Refresh(0, Land.Width, d => d.ClicksTo(id) <= EchoReach);
    }

    /// <param name="isTurned">Whatever ore was there from the first is umbrite now. What somebody put there is still what it was.</param>
    /// <param name="isBare">It has been laid waste, and hasn't grown back.</param>
    private Column Compose(Column natural, bool isTurned, bool isBare)
    {
        var column = natural.Copy();
        if (isBare) LayWaste(column);
        var (id, x) = (column.Dimension, column.X);
        var site = Sites.At(id, x);
        var inTown = Town.Covers(id, x);
        if (inTown) Town.Lay(column);
        else site?.Lay(column);
        var surfaceSite = site is { IsUnder: false } ? site : null;
        if (isTurned) foreach (ref var tile in column.Raw) if (tile.IsOre()) tile = Tile.Umbrite;
        if (surfaceSite is null && _claims.At(id, x) is null)
        {
            // The furthest first, so that where two echoes meet the nearer one covers the other.
            var sources = new Dictionary<DimensionId, int>();
            if (Town.IsNear(x, Building.Skirt) && Town.Dimension.ClicksTo(id) is > 0 and <= EchoReach and var townClicks)
                sources[Town.Dimension] = townClicks;
            foreach (var from in _edits.TouchedNear(x, Building.Skirt))
                if (!sources.ContainsKey(from) && from.ClicksTo(id) is > 0 and <= EchoReach and var clicks) sources[from] = clicks;
            foreach (var (from, clicks) in sources.OrderByDescending(s => s.Value).ThenBy(s => s.Key.Code))
                foreach (var building in BuildingsIn(from)) building.Show(column, clicks, GroundAt);
        }
        IReadOnlyList<Building> own = inTown ? Array.Empty<Building>() : BuildingsIn(id);
        // What has fallen is where it always was, whoever's land that is. Home is distance 0, so it shows at its decay.
        if (surfaceSite is null && !inTown) foreach (var building in own) if (building.IsFallen) building.Show(column, 0, GroundAt);
        // Someone may have dug here before the town was thought of.
        if (!inTown) _edits.Restore(column);
        // A building that still stands stays real. Its wear and shelter are shown over what was placed.
        if (!inTown)
            foreach (var building in own)
                if (!building.IsFallen)
                {
                    building.Show(column, 0, GroundAt);
                    building.Shelter(column);
                }
        foreach (var machine in Machines.In(id)) if (machine.IsShown) Lay(machine, column);
        return column;
    }

    /// <summary>Leaves a stump of a tree, and earth where there was grass.</summary>
    private static void LayWaste(Column column)
    {
        const int stump = 2;
        for (var row = column.Surface - 1; column[row] == Tile.Trunk; row--) if (column.Surface - row > stump) column.Set(row, Tile.Air);
        foreach (ref var tile in column.Raw) if (tile == Tile.Turf) tile = Tile.Dirt;
    }

    private void Lay(Machine machine, Column column)
    {
        var layout = LayoutOf(machine.Dimension);
        foreach (var (off, tile) in machine.Pieces)
            if (machine.SquareOf(off, layout) is var at && Land.Around(at.X) == column.X) column.SetCarried(at.Row, tile);
    }

    private void Refresh(Machine machine)
    {
        if (!machine.IsShown) return;
        var layout = LayoutOf(machine.Dimension);
        foreach (var x in machine.Pieces.Keys.Select(off => Land.Around(machine.SquareOf(off, layout).X)).Distinct())
            if (_columns.TryGetValue((machine.Dimension, x), out var entry)) entry.Now = null;
    }

    /// <summary>Everything anybody has built in a dimension, and what is left of what has worn down there.</summary>
    internal IReadOnlyList<Building> BuildingsIn(DimensionId id)
    {
        if (_buildings.TryGetValue(id, out var known)) return known;
        var standing = Building.FindAll(id == Town.Dimension ? _edits.In(id).Concat(Town.Squares) : _edits.In(id), id, GroundAt);
        var states = _edits.StatesIn(id);
        var loose = states.Where(s => s.Decay == BuildingState.First).ToList();
        foreach (var building in standing)
        {
            if (loose.Count == 0) break;
            // An edit can change its tiles and move its corner, but each piece still belongs to one building.
            var state = loose
                .Select(s => (State: s, Shared: s.Shape.Squares.Count(p => building.HasPiece(p.At))))
                .Where(m => m.Shared > 0)
                .OrderByDescending(m => m.Shared)
                .Select(m => m.State)
                .FirstOrDefault();
            if (state is null) continue;
            loose.Remove(state);
            building.Attach(state);
        }
        // A state whose building has been dug away has nothing left to mend or to echo.
        foreach (var orphan in loose) _edits.RemoveState(id, orphan);
        return _buildings[id] = [.. standing, .. states.Where(s => s.Decay >= 2).Select(s => s.Geometry ??= Building.Of(s, id, GroundAt))];
    }

    /// <summary>What is in a square of a ruin, without the work of making the column it is in. No echo gets into one, so it is as it was built or as somebody left it.</summary>
    internal Tile? InSite(DimensionId id, Spot at)
    {
        if (Sites.At(id, at.X) is null) return null;
        if (_edits.At(id, at.X, at.Row) is { } put) return put;
        var built = Sites.TileAt(id, at);
        return built?.IsOre() == true && Blight.Has(id, Dial.Ore, at.X) ? Tile.Umbrite : built;
    }

    /// <summary>The row where the ground of a column starts, whatever has been built on it, without the work of making the rest of it.</summary>
    internal int GroundAt(DimensionId id, int x) => Town.Covers(id, x) ? Town.GroundAt(x) : Sites.At(id, x)?.GroundAt(x) ?? _land.SurfaceRow(SurveyOf(id), Land.Around(x));

    private Survey SurveyOf(DimensionId id)
    {
        if (!_surveys.TryGetValue(id, out var survey)) _surveys[id] = survey = _land.Survey(id);
        return survey;
    }

    private void Refresh(int west, int wide, Func<DimensionId, bool> where)
    {
        foreach (var ((id, x), entry) in _columns) if (entry.Now is not null && Land.Around(x - west) < wide && where(id)) entry.Now = null;
    }

    /// <summary>Drops the half that hasn't been looked at for longest. It can all be made again.</summary>
    private void Forget()
    {
        foreach (var key in _columns.OrderBy(c => c.Value.LastSeen).Take(_columns.Count / 2).Select(c => c.Key).ToList()) _columns.Remove(key);
        var living = _columns.Keys.Select(k => k.Id).ToHashSet();
        foreach (var id in _surveys.Keys.Where(id => !living.Contains(id)).ToList()) _surveys.Remove(id);
        foreach (var id in _buildings.Keys.Where(id => !living.Contains(id)).ToList()) _buildings.Remove(id);
        foreach (var id in _layouts.Keys.Where(id => !living.Contains(id)).ToList()) _layouts.Remove(id);
    }
}
