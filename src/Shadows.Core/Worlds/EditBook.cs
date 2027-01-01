using System.Buffers.Binary;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;

namespace Shadows.Core.Worlds;

/// <summary>
/// Every square anyone has changed. Land itself is never saved, because it can always be made again; only the
/// differences are. An untouched dimension costs nothing, which is the only way to have 281 trillion of them.
/// </summary>
public sealed class EditBook
{
    /// <summary>Columns to a stretch, for finding which dimensions have been touched near a place.</summary>
    private const int Stretch = 64;

    /// <summary>What has been changed in one dimension, by column and then by row.</summary>
    private sealed class Page
    {
        public Dictionary<int, Dictionary<int, Tile>> Tiles { get; } = [];
        public Dictionary<int, Dictionary<int, Fitting>> Fittings { get; } = [];
        /// <summary>Every building there whose decay has begun.</summary>
        public List<BuildingState> States { get; } = [];
        /// <summary>Pieces of buildings with no record yet that somebody has come to since the last cycle began.</summary>
        public HashSet<Spot> Visits { get; } = [];
    }

    private readonly Dictionary<DimensionId, Page> _pages = [];
    private readonly Dictionary<int, HashSet<DimensionId>> _byStretch = [];

    public IReadOnlyCollection<DimensionId> Touched => _pages.Keys;

    /// <summary>Goes up whenever anything here does.</summary>
    internal int Changes { get; private set; }

    public int CountIn(DimensionId id) => _pages.TryGetValue(id, out var page) ? page.Tiles.Values.Sum(c => c.Count) : 0;

    public void Record(DimensionId id, int x, int row, Tile tile)
    {
        CheckRow(row);
        x = Land.Around(x);
        var page = Open(id, x);
        if (!page.Tiles.TryGetValue(x, out var column)) page.Tiles[x] = column = [];
        column[row] = tile;
    }

    /// <summary>Lets a square be as the land made it.</summary>
    internal void Clear(DimensionId id, Spot at)
    {
        var x = Land.Around(at.X);
        if (!_pages.TryGetValue(id, out var page) || !page.Tiles.TryGetValue(x, out var column) || !column.Remove(at.Row)) return;
        Changes++;
        if (column.Count == 0) page.Tiles.Remove(x);
    }

    /// <summary>Every building here whose decay has begun.</summary>
    internal IReadOnlyList<BuildingState> StatesIn(DimensionId id) => _pages.TryGetValue(id, out var page) ? page.States : [];

    internal void AddState(DimensionId id, BuildingState state)
    {
        // Both ends of it may be on stretches where nothing else is.
        foreach (var x in state.Shape.Squares.Select(s => s.At.X / Stretch).Distinct()) Open(id, x * Stretch);
        _pages[id].States.Add(state);
    }

    internal void RemoveState(DimensionId id, BuildingState state)
    {
        Changes++;
        if (_pages.TryGetValue(id, out var page)) page.States.Remove(state);
    }

    internal bool IsVisited(DimensionId id, Spot at) => _pages.TryGetValue(id, out var page) && page.Visits.Contains(at);

    internal void MarkVisited(DimensionId id, IEnumerable<Spot> spots)
    {
        var changed = false;
        foreach (var at in spots)
        {
            var x = Land.Around(at.X);
            if (!_pages.TryGetValue(id, out var page)) Open(id, x);
            else if (!_byStretch.TryGetValue(x / Stretch, out var ids) || !ids.Contains(id)) Open(id, x);
            if (_pages[id].Visits.Add(new Spot(x, at.Row))) changed = true;
        }
        if (changed) Changes++;
    }

    internal IReadOnlyList<Spot> VisitsIn(DimensionId id) =>
        _pages.TryGetValue(id, out var page) ? [.. page.Visits.OrderBy(v => (v.X, v.Row))] : [];

    internal void ClearVisits()
    {
        var changed = false;
        foreach (var page in _pages.Values)
            if (page.Visits.Count > 0)
            {
                page.Visits.Clear();
                changed = true;
            }
        if (changed) Changes++;
    }

    /// <summary>Puts something on the wall of a square, or takes the last of it away.</summary>
    public void Fit(DimensionId id, int x, int row, Fitting fitting)
    {
        CheckRow(row);
        x = Land.Around(x);
        if (FittingAt(id, x, row) == fitting) return;
        if (fitting.IsNothing)
        {
            if (!_pages.TryGetValue(id, out var page) || !page.Fittings.TryGetValue(x, out var column) || !column.Remove(row)) return;
            Changes++;
            if (column.Count == 0) page.Fittings.Remove(x);
            return;
        }
        Open(id, x);
        var fittings = _pages[id].Fittings;
        if (!fittings.TryGetValue(x, out var here)) fittings[x] = here = [];
        here[row] = fitting;
    }

    /// <summary>Forgets one dimension. A visitor does this with dimensions they have left far behind.</summary>
    internal void Drop(DimensionId id)
    {
        if (!_pages.Remove(id)) return;
        Changes++;
        foreach (var (stretch, here) in _byStretch.ToArray())
            if (here.Remove(id) && here.Count == 0) _byStretch.Remove(stretch);
    }

    /// <summary>What somebody last left at a square, or null if nobody has touched it.</summary>
    internal Tile? At(DimensionId id, int x, int row) =>
        _pages.TryGetValue(id, out var page) && page.Tiles.TryGetValue(Land.Around(x), out var column) && column.TryGetValue(row, out var tile) ? tile : null;

    internal Fitting FittingAt(DimensionId id, int x, int row) =>
        _pages.TryGetValue(id, out var page) && page.Fittings.TryGetValue(Land.Around(x), out var column) ? column.GetValueOrDefault(row) : default;

    internal IEnumerable<(int X, int Row, Tile Tile)> In(DimensionId id) =>
        _pages.TryGetValue(id, out var page) ? page.Tiles.SelectMany(c => c.Value.Select(e => (c.Key, e.Key, e.Value))) : [];

    internal IEnumerable<(int X, int Row, Fitting Fitting)> FittingsIn(DimensionId id) =>
        _pages.TryGetValue(id, out var page) ? page.Fittings.SelectMany(c => c.Value.Select(e => (c.Key, e.Key, e.Value))) : [];

    /// <summary>Every dimension changed anywhere within some distance of a column, and perhaps a few a little beyond.</summary>
    internal IEnumerable<DimensionId> TouchedNear(int x, int within)
    {
        var (from, to) = (Land.Around(x - within) / Stretch, Land.Around(x + within) / Stretch);
        for (var s = from; ; s = (s + 1) % (Land.Width / Stretch))
        {
            if (_byStretch.TryGetValue(s, out var here)) foreach (var id in here) yield return id;
            if (s == to) yield break;
        }
    }

    /// <summary>Puts back everything that was changed in one freshly made column.</summary>
    internal void Restore(Column column)
    {
        if (!_pages.TryGetValue(column.Dimension, out var page)) return;
        if (page.Tiles.TryGetValue(column.X, out var changes)) foreach (var (row, tile) in changes) column.SetPlaced(row, tile);
        if (page.Fittings.TryGetValue(column.X, out var fittings)) foreach (var (row, fitting) in fittings) column.Fit(row, fitting);
    }

    private Page Open(DimensionId id, int x)
    {
        // Whoever asks for a page is about to write on it.
        Changes++;
        if (!_pages.TryGetValue(id, out var page)) _pages[id] = page = new Page();
        if (!_byStretch.TryGetValue(x / Stretch, out var here)) _byStretch[x / Stretch] = here = [];
        here.Add(id);
        return page;
    }

    private static void CheckRow(int row)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, Column.Height);
    }

    private const int HeaderSize = 8;
    private const int EntrySize = 5;
    private const uint Mark = 0x57444853; // "SHDW"

    /// <summary>
    /// One dimension's changes as bytes, for a file or a network message: every square first, then what is on the walls,
    /// then every building whose decay has begun, and then the pieces of new buildings that have been visited since the
    /// last cycle began. Machines that ran on any of that are left out.
    /// </summary>
    public byte[] Pack(DimensionId id)
    {
        var changes = In(id).OrderBy(e => (e.X, e.Row)).Select(e => (e.X, e.Row, (byte)e.Tile)).ToArray();
        var fittings = FittingsIn(id).OrderBy(e => (e.X, e.Row)).Select(e => (e.X, e.Row, e.Fitting.Code)).ToArray();
        var states = StatesIn(id);
        var visits = VisitsIn(id).Select(v => (v.X, v.Row, (byte)0)).ToArray();
        var bytes = new byte[HeaderSize + 16 + (changes.Length + fittings.Length + visits.Length) * EntrySize
            + states.Sum(s => 11 + (s.Shape.Squares.Count + s.Shape.Fittings.Count) * EntrySize)];
        var span = bytes.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(span, Mark);
        BinaryPrimitives.WriteInt32LittleEndian(span[4..], Land.Version);
        span = WriteEntries(WriteEntries(span[8..], changes), fittings);
        BinaryPrimitives.WriteInt32LittleEndian(span, states.Count);
        span = span[4..];
        foreach (var state in states)
        {
            span[0] = (byte)state.Decay;
            span[1] = (byte)state.Stale;
            span[2] = (byte)(state.Visited ? 1 : 0);
            span = span[3..];
            span = WriteEntries(span, [.. state.Shape.Squares.Select(s => (s.At.X, s.At.Row, (byte)s.Tile))]);
            span = WriteEntries(span, [.. state.Shape.Fittings.Select(f => (f.At.X, f.At.Row, (byte)f.Fitting.Code))]);
        }
        WriteEntries(span, visits);
        return bytes;
    }

    /// <summary>Reads what <see cref="Pack"/> wrote into a dimension nobody has touched. Returns false, and changes nothing, if the bytes aren't sound.</summary>
    public bool TryUnpack(DimensionId id, ReadOnlySpan<byte> bytes)
    {
        if (_pages.ContainsKey(id)) return false;
        if (bytes.Length < HeaderSize || BinaryPrimitives.ReadUInt32LittleEndian(bytes) != Mark) return false;
        if (BinaryPrimitives.ReadInt32LittleEndian(bytes[4..]) != Land.Version) return false;
        bytes = bytes[8..];
        if (!TryReadEntries(ref bytes, IsTile, out var changes) || !TryReadEntries(ref bytes, IsFitting, out var fittings)) return false;
        if (bytes.Length < 4 || BinaryPrimitives.ReadInt32LittleEndian(bytes) is var count && (count < 0 || count > bytes.Length)) return false;
        var states = new List<BuildingState>();
        for (bytes = bytes[4..]; states.Count < count;)
        {
            if (bytes.Length < 3) return false;
            var (decay, stale, visited) = ((int)bytes[0], (int)bytes[1], (int)bytes[2]);
            bytes = bytes[3..];
            if (!TryReadEntries(ref bytes, IsTile, out var squares) || !TryReadEntries(ref bytes, IsFitting, out var walls)) return false;
            if (decay is < BuildingState.First or > BuildingState.Last || stale < 0 || stale > decay || visited > 1) return false;
            var state = new BuildingState(new BuildingShape([.. squares.Select(s => (new Spot(s.X, s.Row), (Tile)s.Code))], [.. walls.Select(f => (new Spot(f.X, f.Row), new Fitting(f.Code)))]), decay, stale) { Visited = visited == 1 };
            if (!state.IsSound) return false;
            states.Add(state);
        }
        if (!TryReadEntries(ref bytes, IsVisit, out var visits) || bytes.Length > 0) return false;

        foreach (var (x, row, code) in changes) Record(id, x, row, (Tile)code);
        foreach (var (x, row, code) in fittings) Fit(id, x, row, new Fitting(code));
        foreach (var state in states) AddState(id, state);
        if (visits.Count > 0) MarkVisited(id, visits.Select(v => new Spot(v.X, v.Row)));
        return true;

        static bool IsTile(byte code) => Enum.IsDefined((Tile)code);
        static bool IsFitting(byte code) => new Fitting(code).IsSound;
        static bool IsVisit(byte code) => code == 0;
    }

    /// <summary>How many there are, and then each.</summary>
    private static Span<byte> WriteEntries(Span<byte> to, IReadOnlyCollection<(int X, int Row, byte Code)> entries)
    {
        BinaryPrimitives.WriteInt32LittleEndian(to, entries.Count);
        to = to[4..];
        foreach (var (x, row, code) in entries)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(to, (ushort)x);
            BinaryPrimitives.WriteUInt16LittleEndian(to[2..], (ushort)row);
            to[4] = code;
            to = to[EntrySize..];
        }
        return to;
    }

    private static bool TryReadEntries(ref ReadOnlySpan<byte> from, Func<byte, bool> isSound, out List<(int X, int Row, byte Code)> entries)
    {
        entries = [];
        if (from.Length < 4 || BinaryPrimitives.ReadInt32LittleEndian(from) is var count && (count < 0 || (from.Length - 4) / EntrySize < count)) return false;
        entries.Capacity = count;
        for (from = from[4..]; entries.Count < count; from = from[EntrySize..])
        {
            var (x, row) = (BinaryPrimitives.ReadUInt16LittleEndian(from), BinaryPrimitives.ReadUInt16LittleEndian(from[2..]));
            if (x >= Land.Width || row >= Column.Height || !isSound(from[4])) return false;
            entries.Add((x, row, from[4]));
        }
        return true;
    }
}
