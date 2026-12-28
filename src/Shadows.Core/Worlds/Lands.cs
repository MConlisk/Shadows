using Shadows.Core.Dimensions;
using Shadows.Core.Generation;

namespace Shadows.Core.Worlds;

/// <summary>Every dimension as it stands now: made on demand, with what people have done to it put back.</summary>
public sealed class Lands(Land land, EditBook edits)
{
    private const int Roomy = 6000;
    private readonly Dictionary<(DimensionId, int), Entry> _columns = [];
    private readonly Dictionary<DimensionId, Survey> _surveys = [];
    private long _clock;

    private sealed class Entry(Column column)
    {
        public Column Column { get; } = column;
        public long LastSeen { get; set; }
    }

    public Column At(DimensionId id, int x)
    {
        x = Land.Around(x);
        if (!_columns.TryGetValue((id, x), out var entry))
        {
            if (_columns.Count >= Roomy) Forget();
            if (!_surveys.TryGetValue(id, out var survey)) _surveys[id] = survey = land.Survey(id);
            var column = land.Raise(survey, x);
            edits.Restore(column);
            _columns[(id, x)] = entry = new Entry(column);
        }
        entry.LastSeen = ++_clock;
        return entry.Column;
    }

    public void Change(DimensionId id, int x, int row, Tile tile)
    {
        edits.Record(id, x, row, tile);
        At(id, x).Set(row, tile);
    }

    /// <summary>Drops the half that hasn't been looked at for longest. It can all be made again.</summary>
    private void Forget()
    {
        foreach (var key in _columns.OrderBy(c => c.Value.LastSeen).Take(_columns.Count / 2).Select(c => c.Key).ToList()) _columns.Remove(key);
        var living = _columns.Keys.Select(k => k.Item1).ToHashSet();
        foreach (var id in _surveys.Keys.Where(id => !living.Contains(id)).ToList()) _surveys.Remove(id);
    }
}
