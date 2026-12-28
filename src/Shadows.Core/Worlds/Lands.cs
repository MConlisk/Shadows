using Shadows.Core.Dimensions;
using Shadows.Core.Generation;

namespace Shadows.Core.Worlds;

/// <summary>
/// Every dimension as it stands now: land made on demand, then the echoes of what is built nearby in shadow, then what
/// people have really done here. Each layer covers the one before.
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
    private long _clock;

    private sealed class Entry(Column natural)
    {
        /// <summary>As the generator made it. Slow to make, so it is kept when only the layers above change.</summary>
        public Column Natural { get; } = natural;
        public Column? Now { get; set; }
        public long LastSeen { get; set; }
    }

    public Lands(Land land, EditBook edits, ClaimBook claims, int roomy = Roomy)
    {
        (_land, _edits, _claims, _roomy) = (land, edits, claims, roomy);
        claims.Reserve(land.Town.Plot);
        // A claim shuts echoes out, so starting or ending one changes the land in it.
        claims.Changed += c => Refresh(c.X - ClaimBook.LastReach, 2 * ClaimBook.LastReach + 1, id => id == c.Dimension);
    }

    /// <summary>Raised with every square anyone changes.</summary>
    public event Action<DimensionId, int, int, Tile>? Changed;

    public Town Town => _land.Town;

    public Column At(DimensionId id, int x)
    {
        x = Land.Around(x);
        if (!_columns.TryGetValue((id, x), out var entry))
        {
            if (_columns.Count >= _roomy) Forget();
            _columns[(id, x)] = entry = new Entry(_land.Raise(SurveyOf(id), x));
        }
        entry.LastSeen = ++_clock;
        return entry.Now ??= Compose(entry.Natural);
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
        _edits.Drop(id);
        Rework(id);
    }

    private void Rework(DimensionId id)
    {
        _buildings.Remove(id);
        Refresh(0, Land.Width, d => d.ClicksTo(id) <= EchoReach);
    }

    private Column Compose(Column natural)
    {
        var column = natural.Copy();
        var (id, x) = (column.Dimension, column.X);
        if (Town.Covers(id, x)) Town.Lay(column);
        if (_claims.At(id, x) is null)
        {
            // The furthest first, so that where two echoes meet the nearer one covers the other.
            var built = _edits.TouchedNear(x, Building.Skirt);
            if (Town.IsNear(x, Building.Skirt)) built = built.Append(Town.Dimension);
            var sources = built.Distinct()
                .Select(from => (From: from, Clicks: from.ClicksTo(id))).Where(s => s.Clicks is > 0 and <= EchoReach)
                .OrderByDescending(s => s.Clicks).ThenBy(s => s.From.Code);
            foreach (var (from, clicks) in sources)
                foreach (var building in BuildingsIn(from)) building.Echo(column, clicks, SurfaceRow);
        }
        // Someone may have dug here before the town was thought of.
        if (!Town.Covers(id, x)) _edits.Restore(column);
        foreach (var building in BuildingsIn(id)) building.Shelter(column);
        return column;
    }

    private IReadOnlyList<Building> BuildingsIn(DimensionId id)
    {
        if (!_buildings.TryGetValue(id, out var found)) _buildings[id] = found = Building.FindAll(id == Town.Dimension ? _edits.In(id).Concat(Town.Squares) : _edits.In(id), id, SurfaceRow);
        return found;
    }

    private int SurfaceRow(DimensionId id, int x) => Town.Covers(id, x) ? Town.GroundAt(x) : _land.SurfaceRow(SurveyOf(id), Land.Around(x));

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
    }
}
